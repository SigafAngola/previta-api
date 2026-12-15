using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Organization.Workers.ListWorkers;

/// <summary>Trabalhadores do tenant activo, paginados (ADR-016), limitados ao âmbito de empresas da membership.</summary>
public sealed record ListWorkersQuery(
    int? Page,
    int? PageSize,
    string? Sort,
    string? Search,
    string? Status,
    Guid? CompanyId,
    string? FullName,
    string? DocumentNumber,
    string? EmployeeNumber,
    string? JobTitle,
    DateOnly? CreatedDate)
    : IQuery<PagedResult<WorkerDto>>;
