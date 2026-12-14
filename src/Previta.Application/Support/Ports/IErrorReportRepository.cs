using Previta.Application.Common;

namespace Previta.Application.Support.Ports;

/// <summary>
/// Erros visíveis à organização activa: os pedidos feitos nela e os pedidos sem organização (ex.: login) de
/// utilizadores que são seus membros. A mesma regra está nas políticas RLS de <c>ops.error_reports</c>.
/// </summary>
public interface IErrorReportRepository
{
    /// <summary>O erro mais recente com a referência dada.</summary>
    Task<ErrorReportDto?> GetAsync(Guid tenantId, string reference, CancellationToken cancellationToken);

    Task<PagedResult<ErrorReportDto>> ListAsync(Guid tenantId, ErrorReportListQuery query, CancellationToken cancellationToken);
}

/// <summary>Filtros da listagem; q pesquisa referência, código, caminho e email.</summary>
public sealed record ErrorReportListQuery(PageRequest Page, int? Status);

public static class ErrorReportSorting
{
    public const string OccurredAt = "occurredAt";
    public const string Status = "status";
    public const string Code = "code";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { OccurredAt, Status, Code }, "-" + OccurredAt);
}
