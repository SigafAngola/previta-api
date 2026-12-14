using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Surveillance.Ports;

/// <summary>
/// Vigilância dos trabalhadores activos pelo último exame concluído de cada um. Limitada ao tenant activo
/// (filtro global e RLS) e ao âmbito de empresas.
/// </summary>
public interface ISurveillanceReader
{
    /// <param name="restrictTo">Âmbito de empresas (ABAC); vazio = todas as do tenant.</param>
    /// <param name="today">Referência para "vencido" e "a vencer".</param>
    Task<PagedResult<SurveillanceRow>> ListAsync(IReadOnlyList<Guid> restrictTo, SurveillanceFilter filter, PageRequest page, DateOnly today, CancellationToken cancellationToken);
}

/// <param name="Statuses">Situações pedidas; vazio = todas.</param>
public sealed record SurveillanceFilter(IReadOnlyList<SurveillanceStatus> Statuses, ExamOutcome? Outcome, Guid? CompanyId);

public sealed record SurveillanceRow(
    Guid WorkerId,
    string WorkerName,
    string? DocumentNumber,
    string? JobTitle,
    Guid CompanyId,
    string CompanyName,
    Guid? LastExamId,
    ExamKind? LastKind,
    DateTimeOffset? LastCompletedAt,
    Aptitude? Aptitude,
    string? Restrictions,
    DateOnly? ValidUntil,
    bool HasDocument,
    Guid? NextExamId,
    DateTimeOffset? NextScheduledFor,
    bool HasPendingRequest);

public static class SurveillanceSorting
{
    /// <summary>Mais urgente primeiro: sem exame, vencidos há mais tempo, a vencer mais cedo, válidos.</summary>
    public const string Urgency = "urgency";
    public const string ValidUntil = "validUntil";
    public const string WorkerName = "workerName";
    public const string CompanyName = "companyName";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { Urgency, ValidUntil, WorkerName, CompanyName }, Urgency);
}
