namespace Previta.Application.Clinical.Exams;

/// <summary>
/// Exame visto por quem tem <c>clinical.exams.read</c>. <see cref="ClinicalAccess"/> diz se quem pede vê dados
/// de saúde: sem <c>clinical.records.read</c>, as notas clínicas e os resultados vêm a null (a entidade empregadora
/// vê a agenda, a aptidão, as restrições e a validade). <see cref="Expired"/>: concluído e fora da validade, passou ao
/// histórico (inactivo, só de consulta).
/// </summary>
public sealed record ExamDto(
    Guid Id,
    Guid WorkerId,
    string WorkerName,
    string? WorkerDocumentNumber,
    string? WorkerJobTitle,
    Guid CompanyId,
    string CompanyName,
    string Kind,
    string Status,
    DateTimeOffset? ScheduledFor,
    string? RequestedByName,
    IReadOnlyList<ExamItemDto> Items,
    bool ClinicalAccess,
    string? ClinicalNotes,
    string? Aptitude,
    string? Restrictions,
    string? Recommendations,
    DateOnly? ValidUntil,
    string? ExaminedByName,
    DateTimeOffset? CompletedAt,
    string? CancellationReason,
    DateTimeOffset CreatedAt,
    long Version,
    ExamDocumentDto? Document = null,
    bool Expired = false);

/// <summary>Exame complementar. Sem acesso clínico só se sabe se já tem resultado.</summary>
public sealed record ExamItemDto(Guid Id, Guid ExamTypeId, string Name, bool HasResult, string? Outcome, string? Result, DateTimeOffset? PerformedAt);

/// <summary>Linha da listagem de exames: sem dados clínicos.</summary>
public sealed record ExamSummaryDto(
    Guid Id,
    Guid WorkerId,
    string WorkerName,
    Guid CompanyId,
    string CompanyName,
    string Kind,
    string Status,
    DateTimeOffset? ScheduledFor,
    string? Aptitude,
    DateOnly? ValidUntil,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt,
    int ItemCount,
    int PendingItemCount,
    bool Expired);
