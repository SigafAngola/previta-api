using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>Leituras do resumo semanal, no tenant activo (filtro global e RLS).</summary>
internal sealed class SurveillanceDigestStore(PrevitaDbContext db) : ISurveillanceDigestStore
{
    private static readonly string[] RecipientRoles = [Roles.HrManager, Roles.CompanyAdmin];

    public async Task<IReadOnlyList<DigestRecipient>> ListRecipientsAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from m in db.Memberships.AsNoTracking()
            join u in db.Users.AsNoTracking() on m.UserId equals u.Id
            where m.Status == MembershipStatus.Active
                && u.Status == UserStatus.Active
                && EF.Property<string[]>(m, "_roles").Any(r => RecipientRoles.Contains(r))
            orderby m.UserId
            select new { m.UserId, u.Email, u.DisplayName, Scope = EF.Property<Guid[]>(m, "_companyScope") })
            .ToListAsync(cancellationToken);

        return rows
            .DistinctBy(r => r.UserId)
            .Select(r => new DigestRecipient(r.UserId, r.Email.Value, r.DisplayName, r.Scope))
            .ToList();
    }

    public async Task<IReadOnlyList<DigestWorker>> ReadWorkersAsync(IReadOnlyList<Guid> companyIds, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(companyIds);
        var startOfToday = ExamArchive.StartOf(today);

        var workers = db.Workers.AsNoTracking().Where(w => w.Status == WorkerStatus.Active);
        if (companyIds.Count > 0)
        {
            var scope = companyIds.ToList();
            workers = workers.Where(w => scope.Contains(w.CompanyId));
        }

        var latest = db.OccupationalExams.AsNoTracking().Where(e => e.Status == ExamStatus.Completed
            && !db.OccupationalExams.Any(o => o.WorkerId == e.WorkerId && o.Status == ExamStatus.Completed && o.CompletedAt > e.CompletedAt));

        var rows = await (
            from w in workers
            join c in db.Companies.AsNoTracking() on w.CompanyId equals c.Id
            where c.Status == CompanyStatus.Active
            join l in latest on w.Id equals l.WorkerId into last
            from l in last.DefaultIfEmpty()
            select new
            {
                w.Id,
                CompanyId = c.Id,
                c.Name,
                w.FullName,
                w.DocumentNumber,
                w.JobTitle,
                Examined = l != null,
                ValidUntil = l == null ? null : l.ValidUntil,
                // Os marcados com data passada estão no histórico: não são o próximo exame.
                Next = db.OccupationalExams.Where(o => o.WorkerId == w.Id && o.Status == ExamStatus.Scheduled && o.ScheduledFor >= startOfToday).Min(o => o.ScheduledFor),
                Requested = db.OccupationalExams.Any(o => o.WorkerId == w.Id && o.Status == ExamStatus.Requested),
            })
            .ToListAsync(cancellationToken);

        return rows
            .DistinctBy(r => r.Id)
            .Select(r => new DigestWorker(r.CompanyId, r.Name, r.FullName, r.DocumentNumber, r.JobTitle, r.Examined, r.ValidUntil, r.Next, r.Requested))
            .ToList();
    }

    public Task<bool> WasSentAsync(Guid userId, DateOnly weekStart, CancellationToken cancellationToken) =>
        db.SurveillanceDigests.AnyAsync(d => d.UserId == userId && d.WeekStart == weekStart, cancellationToken);

    public void Add(SurveillanceDigest digest) => db.SurveillanceDigests.Add(digest);
}
