using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.Ports;

/// <summary>Exames de medicina do trabalho do tenant activo (filtro global e RLS em <c>clinical.*</c>).</summary>
public interface IOccupationalExamRepository
{
    /// <summary>Carrega o agregado com os exames complementares, para alterar.</summary>
    Task<OccupationalExam?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <param name="restrictTo">Âmbito de empresas da membership (ABAC); vazio = todas as do tenant.</param>
    Task<PagedResult<ExamSummaryDto>> ListAsync(ExamListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken);

    void Add(OccupationalExam exam);
}

/// <summary>
/// Filtros da listagem. <see cref="ExpiringBefore"/> devolve, por trabalhador, só o último exame concluído cuja
/// validade acaba até essa data (quem precisa de exame periódico).
/// </summary>
public sealed record ExamListQuery(
    PageRequest Page,
    ExamStatus? Status,
    ExamKind? Kind,
    Aptitude? Aptitude,
    Guid? CompanyId,
    Guid? WorkerId,
    DateOnly? ExpiringBefore);

public static class ExamSorting
{
    public const string CreatedAt = "createdAt";
    public const string ScheduledFor = "scheduledFor";
    public const string ValidUntil = "validUntil";
    public const string WorkerName = "workerName";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { CreatedAt, ScheduledFor, ValidUntil, WorkerName }, CreatedAt);
}
