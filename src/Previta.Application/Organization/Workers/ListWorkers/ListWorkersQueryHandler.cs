using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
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

        // ABAC: com âmbito, só os trabalhadores das empresas da membership (uma empresa fora dele dá lista vazia).
        var result = await workers.ListAsync(new WorkerListQuery(page.Value, status.Value, request.CompanyId), context.CompanyScope, cancellationToken);
        return UseCaseResult<PagedResult<WorkerDto>>.Success(result);
    }
}
