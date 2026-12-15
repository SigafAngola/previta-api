using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Organization.Workers;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Trabalhadores activos com o último exame concluído (LEFT JOIN), filtrados e ordenados em SQL. As fronteiras
/// de "vencido" e "a vencer" são as de <see cref="Surveillance"/>.
/// </summary>
internal sealed class SurveillanceReader(PrevitaDbContext db) : ISurveillanceReader
{
    private static readonly DateOnly Earliest = new(1, 1, 1);
    private static readonly DateOnly Latest = new(9999, 12, 31);

    public async Task<PagedResult<SurveillanceRow>> ListAsync(IReadOnlyList<Guid> restrictTo, SurveillanceFilter filter, PageRequest page, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(restrictTo);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var workers = db.Workers.AsNoTracking().Where(w => w.Status == WorkerStatus.Active);
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            workers = workers.Where(w => scope.Contains(w.CompanyId));
        }

        if (filter.CompanyId is { } companyId)
        {
            workers = workers.Where(w => w.CompanyId == companyId);
        }

        if (page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            workers = workers.Where(w => EF.Functions.ILike(w.FullName, pattern) || (w.DocumentNumber != null && EF.Functions.ILike(w.DocumentNumber, pattern)));
        }

        var startOfToday = ExamArchive.StartOf(today);
        var latest = db.OccupationalExams.AsNoTracking().Where(e => e.Status == ExamStatus.Completed
            && !db.OccupationalExams.Any(o => o.WorkerId == e.WorkerId && o.Status == ExamStatus.Completed && o.CompletedAt > e.CompletedAt));

        var rows =
            from w in workers
            join c in db.Companies.AsNoTracking() on w.CompanyId equals c.Id
            join l in latest on w.Id equals l.WorkerId into last
            from l in last.DefaultIfEmpty()
            select new Row { Worker = w, CompanyName = c.Name, Last = l };

        var limit = today.AddDays(Surveillance.ExpiringDays);
        if (filter.Statuses.Count > 0)
        {
            var expired = filter.Statuses.Contains(SurveillanceStatus.Expired);
            var expiring = filter.Statuses.Contains(SurveillanceStatus.Expiring);
            var never = filter.Statuses.Contains(SurveillanceStatus.NeverExamined);
            var valid = filter.Statuses.Contains(SurveillanceStatus.Valid);
            rows = rows.Where(r =>
                (never && r.Last == null)
                || (expired && r.Last != null && r.Last.ValidUntil < today)
                || (expiring && r.Last != null && r.Last.ValidUntil >= today && r.Last.ValidUntil <= limit)
                || (valid && r.Last != null && (r.Last.ValidUntil == null || r.Last.ValidUntil > limit)));
        }

        if (filter.Outcome is ExamOutcome.Approved)
        {
            rows = rows.Where(r => r.Last != null && (r.Last.Aptitude == Aptitude.Fit || r.Last.Aptitude == Aptitude.FitWithRestrictions));
        }
        else if (filter.Outcome is ExamOutcome.Failed)
        {
            rows = rows.Where(r => r.Last != null && (r.Last.Aptitude == Aptitude.TemporarilyUnfit || r.Last.Aptitude == Aptitude.Unfit));
        }

        var descending = page.Sort.Descending;
        var sorted = page.Sort.Field switch
        {
            SurveillanceSorting.WorkerName => descending ? rows.OrderByDescending(r => r.Worker.FullName) : rows.OrderBy(r => r.Worker.FullName),
            SurveillanceSorting.CompanyName => descending
                ? rows.OrderByDescending(r => r.CompanyName).ThenBy(r => r.Worker.FullName)
                : rows.OrderBy(r => r.CompanyName).ThenBy(r => r.Worker.FullName),
            SurveillanceSorting.ValidUntil => descending ? rows.OrderByDescending(r => r.Last!.ValidUntil) : rows.OrderBy(r => r.Last!.ValidUntil),
            // Urgência: sem exame, depois a validade mais antiga (vencidos há mais tempo, a vencer mais cedo); sem validade no fim.
            _ => descending
                ? rows.OrderByDescending(r => r.Last == null ? Earliest : r.Last.ValidUntil ?? Latest)
                : rows.OrderBy(r => r.Last == null ? Earliest : r.Last.ValidUntil ?? Latest),
        };

        var paged = await sorted
            .ThenBy(r => r.Worker.FullName)
            .ThenBy(r => r.Worker.Id)
            .Select(r => new SurveillanceRow(
                r.Worker.Id,
                r.Worker.FullName,
                r.Worker.DocumentNumber,
                r.Worker.JobTitle,
                r.Worker.CompanyId,
                r.CompanyName,
                r.Last == null ? null : r.Last.Id,
                r.Last == null ? null : r.Last.Kind,
                r.Last == null ? null : r.Last.CompletedAt,
                r.Last == null ? null : r.Last.Aptitude,
                r.Last == null ? null : r.Last.Restrictions,
                r.Last == null ? null : r.Last.ValidUntil,
                r.Last != null && db.ExamDocuments.Any(d => d.ExamId == r.Last.Id),
                // Próximo exame marcado: os de data passada estão no histórico e não contam.
                db.OccupationalExams.Where(o => o.WorkerId == r.Worker.Id && o.Status == ExamStatus.Scheduled && o.ScheduledFor >= startOfToday).OrderBy(o => o.ScheduledFor).Select(o => (Guid?)o.Id).FirstOrDefault(),
                db.OccupationalExams.Where(o => o.WorkerId == r.Worker.Id && o.Status == ExamStatus.Scheduled && o.ScheduledFor >= startOfToday).OrderBy(o => o.ScheduledFor).Select(o => o.ScheduledFor).FirstOrDefault(),
                db.OccupationalExams.Any(o => o.WorkerId == r.Worker.Id && o.Status == ExamStatus.Requested)))
            .ToPagedAsync(page, cancellationToken);

        return paged;
    }

    private sealed class Row
    {
        public required Worker Worker { get; init; }

        public required string CompanyName { get; init; }

        public OccupationalExam? Last { get; init; }
    }
}
