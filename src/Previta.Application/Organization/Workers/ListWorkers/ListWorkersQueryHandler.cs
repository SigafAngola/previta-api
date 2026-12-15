using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
using Previta.Domain.Common;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.ListWorkers;

internal sealed class ListWorkersQueryHandler(ITenantContext context, IWorkerRepository workers)
    : IQueryHandler<ListWorkersQuery, PagedResult<WorkerDto>>
{
    public async Task<UseCaseResult<PagedResult<WorkerDto>>> HandleAsync(ListWorkersQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, WorkerSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var status = FilterParsing.ParseEnum<WorkerStatus>(request.Status, "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        if (new[] { request.FullName, request.DocumentNumber, request.EmployeeNumber, request.JobTitle }
            .Any(value => value is { } filter && filter.Trim().Length > PageRequest.MaxSearchLength))
        {
            return Error.Validation("FILTER.TEXT_TOO_LONG", $"Os filtros de texto têm no máximo {PageRequest.MaxSearchLength} caracteres.");
        }

        // ABAC: com âmbito, só os trabalhadores das empresas da membership (uma empresa fora dele dá lista vazia).
        var result = await workers.ListAsync(new WorkerListQuery(
            page.Value,
            status.Value,
            request.CompanyId,
            request.FullName?.Trim(),
            request.DocumentNumber?.Trim(),
            request.EmployeeNumber?.Trim(),
            request.JobTitle?.Trim(),
            request.CreatedDate), context.CompanyScope, cancellationToken);
        return UseCaseResult<PagedResult<WorkerDto>>.Success(result);
    }
}
