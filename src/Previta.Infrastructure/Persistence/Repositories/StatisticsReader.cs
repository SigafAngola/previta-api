using Microsoft.EntityFrameworkCore;
using Previta.Application.Statistics;
using Previta.Application.Statistics.Ports;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;
using Previta.Infrastructure.Support;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Agregações em SQL (GROUP BY), sujeitas ao filtro global de tenant e às políticas RLS de cada tabela.
/// </summary>
internal sealed class StatisticsReader(PrevitaDbContext db) : IStatisticsReader
{
    private static readonly string[] RoleOrder = Roles.Ordered.ToArray();

    public async Task<OperationsSnapshot> ReadOperationsAsync(IReadOnlyList<Guid> restrictTo, DateTimeOffset admissionsFrom, int top, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(restrictTo);

        var companies = db.Companies.AsNoTracking();
        var workers = db.Workers.AsNoTracking();
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            companies = companies.Where(c => scope.Contains(c.Id));
            workers = workers.Where(w => scope.Contains(w.CompanyId));
        }

        var companyRow = await companies
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Active = g.Count(c => c.Status == CompanyStatus.Active),
                WithLimit = g.Count(c => c.Status == CompanyStatus.Active && c.MaxWorkers != null),
                AtLimit = g.Count(c => c.Status == CompanyStatus.Active && c.MaxWorkers != null && c.ActiveWorkers >= c.MaxWorkers),
                LimitedCapacity = g.Sum(c => c.Status == CompanyStatus.Active && c.MaxWorkers != null ? c.MaxWorkers!.Value : 0),
                LimitedActive = g.Sum(c => c.Status == CompanyStatus.Active && c.MaxWorkers != null ? c.ActiveWorkers : 0),
            })
            .FirstOrDefaultAsync(cancellationToken);

        var workerRow = await workers
            .GroupBy(_ => 1)
            .Select(g => new { Total = g.Count(), Active = g.Count(w => w.Status == WorkerStatus.Active) })
            .FirstOrDefaultAsync(cancellationToken);

        var admissions = await workers
            .Where(w => w.CreatedAt >= admissionsFrom)
            .GroupBy(w => new { w.CreatedAt.Year, w.CreatedAt.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var capacity = await companies
            .Where(c => c.Status == CompanyStatus.Active)
            .OrderByDescending(c => c.ActiveWorkers)
            .ThenBy(c => c.Name)
            .Take(top)
            .Select(c => new CompanyLoad(c.Id, c.Name, c.ActiveWorkers, c.MaxWorkers))
            .ToListAsync(cancellationToken);

        var titles = await workers
            .Where(w => w.Status == WorkerStatus.Active)
            .GroupBy(w => w.JobTitle)
            .Select(g => new { Title = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var named = titles
            .Where(t => t.Title != null)
            .OrderByDescending(t => t.Count)
            .ThenBy(t => t.Title, StringComparer.Ordinal)
            .Select(t => new NamedCount(t.Title!, t.Count))
            .ToList();

        var companyTotal = companyRow?.Total ?? 0;
        var companyActive = companyRow?.Active ?? 0;
        var workerTotal = workerRow?.Total ?? 0;
        var workerActive = workerRow?.Active ?? 0;

        return new OperationsSnapshot(
            new CompanyTotals(companyTotal, companyActive, companyTotal - companyActive, companyRow?.WithLimit ?? 0, companyRow?.AtLimit ?? 0),
            new WorkerTotals(workerTotal, workerActive, workerTotal - workerActive, companyRow?.LimitedCapacity ?? 0, companyRow?.LimitedActive ?? 0),
            admissions.Select(a => new MonthlyCount(new DateOnly(a.Year, a.Month, 1), a.Count)).ToList(),
            capacity,
            new RankedCounts(
                named.Take(top).ToList(),
                named.Skip(top).Sum(t => t.Count),
                titles.Where(t => t.Title == null).Sum(t => t.Count)));
    }

    public async Task<MemberTotals> ReadMembersAsync(IReadOnlyList<Guid> withinScope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(withinScope);

        var members = db.Memberships.AsNoTracking();
        if (withinScope.Count > 0)
        {
            // A mesma regra da listagem de membros: âmbito não vazio e contido no de quem consulta.
            var allowed = withinScope.ToList();
            members = members.Where(m => EF.Property<Guid[]>(m, "_companyScope").Length > 0
                && EF.Property<Guid[]>(m, "_companyScope").All(c => allowed.Contains(c)));
        }

        var active = members.Where(m => m.Status == MembershipStatus.Active);
        var byRole = new List<NamedCount>(RoleOrder.Length);
        foreach (var role in RoleOrder)
        {
            byRole.Add(new NamedCount(role, await active.CountAsync(m => EF.Property<string[]>(m, "_roles").Contains(role), cancellationToken)));
        }

        var activeCount = await active.CountAsync(cancellationToken);
        var revoked = await members.CountAsync(m => m.Status == MembershipStatus.Revoked, cancellationToken);
        return new MemberTotals(activeCount, revoked, byRole);
    }

    public async Task<ClinicalSnapshot> ReadClinicalAsync(IReadOnlyList<Guid> restrictTo, DateTimeOffset now, DateTimeOffset completedFrom, int top, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(restrictTo);

        var exams = db.OccupationalExams.AsNoTracking();
        var workers = db.Workers.AsNoTracking().Where(w => w.Status == WorkerStatus.Active);
        var companies = db.Companies.AsNoTracking();
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            exams = exams.Where(e => scope.Contains(e.CompanyId));
            workers = workers.Where(w => scope.Contains(w.CompanyId));
            companies = companies.Where(c => scope.Contains(c.Id));
        }

        // Marcados com data passada (antes de hoje) estão no histórico: contam à parte, não como marcados actuais.
        var startOfToday = ExamArchive.StartOf(DateOnly.FromDateTime(now.UtcDateTime));
        var byStatus = await exams
            .Where(e => !(e.Status == ExamStatus.Scheduled && e.ScheduledFor < startOfToday))
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, cancellationToken);

        var nextWeek = now.AddDays(7);
        var scheduledNextWeek = await exams.CountAsync(e => e.Status == ExamStatus.Scheduled && e.ScheduledFor >= now && e.ScheduledFor < nextWeek, cancellationToken);
        var scheduledOverdue = await exams.CountAsync(e => e.Status == ExamStatus.Scheduled && e.ScheduledFor < startOfToday, cancellationToken);
        var withDocument = await exams.CountAsync(e => e.Status == ExamStatus.Completed && db.ExamDocuments.Any(d => d.ExamId == e.Id), cancellationToken);

        var monthly = await exams
            .Where(e => e.Status == ExamStatus.Completed && e.CompletedAt >= completedFrom)
            .GroupBy(e => new { e.CompletedAt!.Value.Year, e.CompletedAt.Value.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var kinds = await exams
            .Where(e => e.Status == ExamStatus.Completed && e.CompletedAt >= completedFrom)
            .GroupBy(e => e.Kind)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Último exame concluído de cada trabalhador activo (a mesma regra do filtro "expira até" da listagem).
        var latest = exams.Where(e => e.Status == ExamStatus.Completed
            && !db.OccupationalExams.Any(o => o.WorkerId == e.WorkerId && o.Status == ExamStatus.Completed && o.CompletedAt > e.CompletedAt));
        var surveillanceRows = await (
            from w in workers
            join l in latest on w.Id equals l.WorkerId into last
            from l in last.DefaultIfEmpty()
            select new { WorkerId = w.Id, w.CompanyId, Examined = l != null, Aptitude = l == null ? null : l.Aptitude, ValidUntil = l == null ? null : l.ValidUntil })
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var states = surveillanceRows
            .DistinctBy(r => r.WorkerId)
            .Select(r => new WorkerState(r.CompanyId, r.Aptitude, Surveillance.StatusOf(r.Examined, r.ValidUntil, today)))
            .ToList();

        var pending = await exams
            .Where(e => e.Status == ExamStatus.Requested || (e.Status == ExamStatus.Scheduled && e.ScheduledFor >= startOfToday))
            .GroupBy(e => e.CompanyId)
            .Select(g => new { CompanyId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Count, cancellationToken);

        var names = await companies.Select(c => new { c.Id, c.Name }).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var byCompany = states
            .GroupBy(s => s.CompanyId)
            .Select(g => Tally(g.Key, names.GetValueOrDefault(g.Key) ?? string.Empty, [.. g], pending.GetValueOrDefault(g.Key)))
            .Concat(pending.Keys
                .Where(id => states.All(s => s.CompanyId != id))
                .Select(id => Tally(id, names.GetValueOrDefault(id) ?? string.Empty, [], pending[id])))
            .OrderBy(c => c.CompliancePercent)
            .ThenByDescending(c => c.Expired + c.NeverExamined)
            .ThenByDescending(c => c.Expiring)
            .ThenBy(c => c.Name, StringComparer.CurrentCulture)
            .Take(top)
            .ToList();

        var total = Tally(Guid.Empty, string.Empty, states, 0);

        return new ClinicalSnapshot(
            new ExamStatusTotals(
                byStatus.GetValueOrDefault(ExamStatus.Requested),
                byStatus.GetValueOrDefault(ExamStatus.Scheduled),
                scheduledNextWeek,
                scheduledOverdue,
                byStatus.GetValueOrDefault(ExamStatus.Completed),
                withDocument,
                byStatus.GetValueOrDefault(ExamStatus.Cancelled)),
            new SurveillanceTotals(total.ActiveWorkers, total.UpToDate, total.Expiring, total.Expired, total.NeverExamined, total.Approved, total.Failed, total.CompliancePercent),
            new AptitudeTotals(
                states.Count(s => s.Aptitude == Aptitude.Fit),
                states.Count(s => s.Aptitude == Aptitude.FitWithRestrictions),
                states.Count(s => s.Aptitude == Aptitude.TemporarilyUnfit),
                states.Count(s => s.Aptitude == Aptitude.Unfit)),
            monthly.Select(m => new MonthlyCount(new DateOnly(m.Year, m.Month, 1), m.Count)).ToList(),
            kinds.OrderByDescending(k => k.Count).ThenBy(k => k.Kind).Select(k => new NamedCount(k.Kind.ToString(), k.Count)).ToList(),
            byCompany);
    }

    private static CompanySurveillance Tally(Guid id, string name, IReadOnlyList<WorkerState> states, int pending)
    {
        var expired = states.Count(s => s.Status == SurveillanceStatus.Expired);
        var never = states.Count(s => s.Status == SurveillanceStatus.NeverExamined);
        return new CompanySurveillance(
            id,
            name,
            states.Count,
            states.Count(s => s.Status == SurveillanceStatus.Valid),
            states.Count(s => s.Status == SurveillanceStatus.Expiring),
            expired,
            never,
            states.Count(s => Surveillance.OutcomeOf(s.Aptitude) == ExamOutcome.Approved),
            states.Count(s => Surveillance.OutcomeOf(s.Aptitude) == ExamOutcome.Failed),
            pending,
            Surveillance.CompliancePercent(states.Count, expired, never));
    }

    private sealed record WorkerState(Guid CompanyId, Aptitude? Aptitude, SurveillanceStatus Status);

    public async Task<ErrorsSnapshot> ReadErrorsAsync(Guid tenantId, DateTimeOffset from, int top, CancellationToken cancellationToken)
    {
        var errors = ErrorReportVisibility.For(db, tenantId).Where(e => e.OccurredAt >= from);

        var daily = await errors
            .GroupBy(e => new { e.OccurredAt.Year, e.OccurredAt.Month, e.OccurredAt.Day })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                g.Key.Day,
                Client = g.Count(e => e.Status < 500),
                Server = g.Count(e => e.Status >= 500),
            })
            .ToListAsync(cancellationToken);

        var codes = await errors
            .GroupBy(e => e.Code)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .OrderByDescending(c => c.Count)
            .ThenBy(c => c.Code)
            .Take(top)
            .ToListAsync(cancellationToken);

        return new ErrorsSnapshot(
            daily.Select(d => new DailyErrors(new DateOnly(d.Year, d.Month, d.Day), d.Client, d.Server)).ToList(),
            codes.Select(c => new NamedCount(c.Code, c.Count)).ToList());
    }
}
