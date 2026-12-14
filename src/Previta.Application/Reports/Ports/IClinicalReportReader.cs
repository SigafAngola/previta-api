using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Reports.Ports;

/// <summary>
/// Linhas dos relatórios clínicos, sujeitas ao filtro global de tenant e às políticas RLS. Só leva o que a entidade
/// empregadora pode ver: aptidão, restrições e validade, nunca resultados nem notas clínicas.
/// </summary>
public interface IClinicalReportReader
{
    /// <param name="restrictTo">Âmbito de empresas (ABAC); vazio = todas as do tenant.</param>
    /// <param name="limit">Máximo de linhas lidas; o handler pede uma a mais para saber se o filtro é largo demais.</param>
    Task<IReadOnlyList<ExamReportRow>> ReadExamsAsync(IReadOnlyList<Guid> restrictTo, ExamReportFilter filter, int limit, CancellationToken cancellationToken);

    /// <summary>Um registo por trabalhador activo, com o último exame concluído e o próximo marcado.</summary>
    Task<IReadOnlyList<AptitudeMapRow>> ReadAptitudeMapAsync(IReadOnlyList<Guid> restrictTo, Guid? companyId, DateTimeOffset now, int limit, CancellationToken cancellationToken);
}

/// <param name="From">Data de referência do exame (conclusão, marcação ou pedido) a partir de.</param>
/// <param name="To">Data de referência até (inclusive).</param>
public sealed record ExamReportFilter(Guid? CompanyId, DateTimeOffset? From, DateTimeOffset? To, ExamStatus? Status);

public sealed record ExamReportRow(
    string CompanyName,
    string CompanyTaxNumber,
    string WorkerName,
    string? WorkerDocument,
    string? JobTitle,
    ExamKind Kind,
    ExamStatus Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? ScheduledFor,
    DateTimeOffset? CompletedAt,
    Aptitude? Aptitude,
    string? Restrictions,
    DateOnly? ValidUntil,
    string? ExaminedBy,
    bool HasDocument,
    string? CancellationReason);

public sealed record AptitudeMapRow(
    string CompanyName,
    string CompanyTaxNumber,
    string WorkerName,
    string? WorkerDocument,
    string? JobTitle,
    ExamKind? LastKind,
    DateTimeOffset? LastCompletedAt,
    Aptitude? Aptitude,
    string? Restrictions,
    DateOnly? ValidUntil,
    string? ExaminedBy,
    bool HasDocument,
    DateTimeOffset? NextScheduledFor);
