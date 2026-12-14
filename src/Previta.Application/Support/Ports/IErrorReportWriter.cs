namespace Previta.Application.Support.Ports;

/// <summary>Regista uma resposta de erro para suporte. Nunca falha o pedido: quem chama trata as excepções.</summary>
public interface IErrorReportWriter
{
    Task WriteAsync(ErrorReportEntry entry, CancellationToken cancellationToken);
}

/// <param name="Reference">O traceId devolvido ao cliente no ProblemDetails.</param>
/// <param name="TenantId">Organização do pedido; nulo fora de uma organização (ex.: login).</param>
/// <param name="UserId">Quem pediu, ou a quem o pedido diz respeito (ex.: login falhado de um email existente).</param>
public sealed record ErrorReportEntry(
    string Reference,
    Guid? TenantId,
    Guid? UserId,
    int Status,
    string Code,
    string Message,
    string? Note,
    string Method,
    string Path);
