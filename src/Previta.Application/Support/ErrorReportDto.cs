namespace Previta.Application.Support;

/// <summary>
/// Erro devolvido a um utilizador da organização, encontrado pela referência que lhe foi mostrada (traceId).
/// <paramref name="Note"/> é a razão interna da auditoria (ex.: password errada, conta bloqueada), nunca dados sensíveis.
/// </summary>
public sealed record ErrorReportDto(
    Guid Id,
    string Reference,
    DateTimeOffset OccurredAt,
    int Status,
    string Code,
    string Message,
    string? Note,
    string Method,
    string Path,
    Guid? UserId,
    string? UserEmail,
    string? UserDisplayName);
