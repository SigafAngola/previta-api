using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.Exams;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Exames de medicina do trabalho: filtro global de tenant e RLS em <c>clinical.exams</c> e <c>clinical.exam_items</c>.
/// A listagem não lê dados clínicos (só contagens de exames complementares).
/// </summary>
internal sealed class OccupationalExamRepository(PrevitaDbContext db) : IOccupationalExamRepository
{
    public Task<OccupationalExam?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.OccupationalExams.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<PagedResult<ExamSummaryDto>> ListAsync(ExamListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(restrictTo);

        var exams = db.OccupationalExams.AsNoTracking();
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            exams = exams.Where(e => scope.Contains(e.CompanyId));
        }

        if (query.CompanyId is { } companyId)
        {
            exams = exams.Where(e => e.CompanyId == companyId);
        }

        if (query.WorkerId is { } workerId)
        {
            exams = exams.Where(e => e.WorkerId == workerId);
        }

        if (query.Status is { } status)
        {
            exams = exams.Where(e => e.Status == status);
        }

        if (query.Kind is { } kind)
        {
            exams = exams.Where(e => e.Kind == kind);
        }

        if (query.Aptitude is { } aptitude)
        {
            exams = exams.Where(e => e.Aptitude == aptitude);
        }

        if (query.ExpiringBefore is { } limit)
        {
            // Só o último exame concluído de cada trabalhador conta para a vigilância periódica.
            exams = exams.Where(e => e.Status == ExamStatus.Completed
                && e.ValidUntil != null
                && e.ValidUntil <= limit
                && !db.OccupationalExams.Any(o => o.WorkerId == e.WorkerId && o.Status == ExamStatus.Completed && o.CompletedAt > e.CompletedAt));
        }

        // Fora da data = aptidão vencida ou data marcada já passada (mesma regra de OccupationalExam.IsExpired).
        var today = query.Today;
        var startOfToday = ExamArchive.StartOf(today);
        if (query.Validity == ExamValidity.Expired)
        {
            exams = exams.Where(ExamArchive.Expired(today));
        }
        else if (query.Validity == ExamValidity.Current)
        {
            exams = exams.Where(ExamArchive.Current(today));
        }

        var rows =
            from e in exams
            join w in db.Workers.AsNoTracking() on e.WorkerId equals w.Id
            join c in db.Companies.AsNoTracking() on e.CompanyId equals c.Id
            select new ExamRow { Exam = e, WorkerName = w.FullName, WorkerDocument = w.DocumentNumber, CompanyName = c.Name };

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            rows = rows.Where(r => EF.Functions.ILike(r.WorkerName, pattern) || (r.WorkerDocument != null && EF.Functions.ILike(r.WorkerDocument, pattern)));
        }

        var descending = query.Page.Sort.Descending;
        var sorted = query.Page.Sort.Field switch
        {
            ExamSorting.ScheduledFor => descending ? rows.OrderByDescending(r => r.Exam.ScheduledFor) : rows.OrderBy(r => r.Exam.ScheduledFor),
            ExamSorting.ValidUntil => descending ? rows.OrderByDescending(r => r.Exam.ValidUntil) : rows.OrderBy(r => r.Exam.ValidUntil),
            ExamSorting.WorkerName => descending ? rows.OrderByDescending(r => r.WorkerName) : rows.OrderBy(r => r.WorkerName),
            _ => descending ? rows.OrderByDescending(r => r.Exam.CreatedAt) : rows.OrderBy(r => r.Exam.CreatedAt),
        };

        return sorted
            .ThenBy(r => r.Exam.Id)
            .Select(r => new ExamSummaryDto(
                r.Exam.Id,
                r.Exam.WorkerId,
                r.WorkerName,
                r.Exam.CompanyId,
                r.CompanyName,
                r.Exam.Kind.ToString(),
                r.Exam.Status.ToString(),
                r.Exam.ScheduledFor,
                r.Exam.Aptitude == null ? null : r.Exam.Aptitude.ToString(),
                r.Exam.ValidUntil,
                r.Exam.CompletedAt,
                r.Exam.CreatedAt,
                r.Exam.Items.Count,
                r.Exam.Items.Count(i => i.Outcome == ExamItemOutcome.Pending),
                (r.Exam.Status == ExamStatus.Completed && r.Exam.ValidUntil != null && r.Exam.ValidUntil < today)
                    || (r.Exam.Status == ExamStatus.Scheduled && r.Exam.ScheduledFor != null && r.Exam.ScheduledFor < startOfToday)))
            .ToPagedAsync(query.Page, cancellationToken);
    }

    public void Add(OccupationalExam exam) => db.OccupationalExams.Add(exam);

    private sealed class ExamRow
    {
        public required OccupationalExam Exam { get; init; }

        public required string WorkerName { get; init; }

        public string? WorkerDocument { get; init; }

        public required string CompanyName { get; init; }
    }
}
