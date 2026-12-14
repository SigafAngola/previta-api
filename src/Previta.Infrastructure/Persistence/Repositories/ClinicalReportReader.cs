using Microsoft.EntityFrameworkCore;
using Previta.Application.Reports.Ports;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Organization.Workers;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Linhas dos relatórios clínicos, sujeitas ao filtro global de tenant e às políticas RLS. Só projecta os campos que a
/// entidade empregadora pode ver (nunca resultados nem notas clínicas).
/// </summary>
internal sealed class ClinicalReportReader(PrevitaDbContext db) : IClinicalReportReader
{
    public async Task<IReadOnlyList<ExamReportRow>> ReadExamsAsync(IReadOnlyList<Guid> restrictTo, ExamReportFilter filter, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(restrictTo);
        ArgumentNullException.ThrowIfNull(filter);

        var exams = Scoped(db.OccupationalExams.AsNoTracking(), restrictTo);
        if (filter.CompanyId is { } companyId)
        {
            exams = exams.Where(e => e.CompanyId == companyId);
        }

        if (filter.Status is { } status)
        {
            exams = exams.Where(e => e.Status == status);
        }

        if (filter.From is { } from)
        {
            exams = exams.Where(e => (e.CompletedAt ?? e.ScheduledFor ?? e.CreatedAt) >= from);
        }

        if (filter.To is { } to)
        {
            exams = exams.Where(e => (e.CompletedAt ?? e.ScheduledFor ?? e.CreatedAt) <= to);
        }

        var rows = await (
            from e in exams
            join w in db.Workers.AsNoTracking() on e.WorkerId equals w.Id
            join c in db.Companies.AsNoTracking() on e.CompanyId equals c.Id
            join u in db.Users.AsNoTracking() on e.ExaminedBy equals (Guid?)u.Id into doctors
            from u in doctors.DefaultIfEmpty()
            orderby c.Name, w.FullName, e.CreatedAt
            select new
            {
                CompanyName = c.Name,
                c.TaxNumber,
                w.FullName,
                w.DocumentNumber,
                w.JobTitle,
                e.Kind,
                e.Status,
                e.CreatedAt,
                e.ScheduledFor,
                e.CompletedAt,
                e.Aptitude,
                e.Restrictions,
                e.ValidUntil,
                Doctor = u == null ? null : u.DisplayName,
                HasDocument = db.ExamDocuments.Any(d => d.ExamId == e.Id),
                e.CancellationReason,
            })
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new ExamReportRow(
                r.CompanyName, r.TaxNumber.Value, r.FullName, r.DocumentNumber, r.JobTitle, r.Kind, r.Status, r.CreatedAt, r.ScheduledFor,
                r.CompletedAt, r.Aptitude, r.Restrictions, r.ValidUntil, r.Doctor, r.HasDocument, r.CancellationReason))
            .ToList();
    }

    public async Task<IReadOnlyList<AptitudeMapRow>> ReadAptitudeMapAsync(IReadOnlyList<Guid> restrictTo, Guid? companyId, DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(restrictTo);

        var workers = db.Workers.AsNoTracking().Where(w => w.Status == WorkerStatus.Active);
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            workers = workers.Where(w => scope.Contains(w.CompanyId));
        }

        if (companyId is { } id)
        {
            workers = workers.Where(w => w.CompanyId == id);
        }

        var latest = db.OccupationalExams.AsNoTracking().Where(e => e.Status == ExamStatus.Completed
            && !db.OccupationalExams.Any(o => o.WorkerId == e.WorkerId && o.Status == ExamStatus.Completed && o.CompletedAt > e.CompletedAt));

        var rows = await (
            from w in workers
            join c in db.Companies.AsNoTracking() on w.CompanyId equals c.Id
            join l in latest on w.Id equals l.WorkerId into last
            from l in last.DefaultIfEmpty()
            join u in db.Users.AsNoTracking() on l.ExaminedBy equals (Guid?)u.Id into doctors
            from u in doctors.DefaultIfEmpty()
            orderby c.Name, w.FullName, w.Id
            select new
            {
                WorkerId = w.Id,
                CompanyName = c.Name,
                c.TaxNumber,
                w.FullName,
                w.DocumentNumber,
                w.JobTitle,
                Kind = l == null ? (ExamKind?)null : l.Kind,
                CompletedAt = l == null ? null : l.CompletedAt,
                Aptitude = l == null ? null : l.Aptitude,
                Restrictions = l == null ? null : l.Restrictions,
                ValidUntil = l == null ? null : l.ValidUntil,
                Doctor = u == null ? null : u.DisplayName,
                HasDocument = l != null && db.ExamDocuments.Any(d => d.ExamId == l.Id),
                NextScheduledFor = db.OccupationalExams
                    .Where(o => o.WorkerId == w.Id && o.Status == ExamStatus.Scheduled && o.ScheduledFor >= now)
                    .Min(o => o.ScheduledFor),
            })
            .Take(limit)
            .ToListAsync(cancellationToken);

        // Dois exames concluídos no mesmo instante dariam duas linhas: fica uma por trabalhador.
        return rows
            .DistinctBy(r => r.WorkerId)
            .Select(r => new AptitudeMapRow(
                r.CompanyName, r.TaxNumber.Value, r.FullName, r.DocumentNumber, r.JobTitle, r.Kind, r.CompletedAt, r.Aptitude, r.Restrictions,
                r.ValidUntil, r.Doctor, r.HasDocument, r.NextScheduledFor))
            .ToList();
    }

    private static IQueryable<OccupationalExam> Scoped(IQueryable<OccupationalExam> exams, IReadOnlyList<Guid> restrictTo)
    {
        if (restrictTo.Count == 0)
        {
            return exams;
        }

        var scope = restrictTo.ToList();
        return exams.Where(e => scope.Contains(e.CompanyId));
    }
}
