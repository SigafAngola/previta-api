using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.GetWorker;

internal sealed class GetWorkerQueryHandler(AccessControl access, ITenantContext context, IWorkerRepository workers) : IQueryHandler<GetWorkerQuery, WorkerDto>
{
    public async Task<UseCaseResult<WorkerDto>> HandleAsync(GetWorkerQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // ABAC sobre o recurso: outro tenant ou empresa fora do âmbito responde 404 (anti-IDOR).
        var worker = await workers.GetViewAsync(request.WorkerId, cancellationToken);
        if (worker is null || context.TenantId is not { } tenantId || !access.CanAccessCompany(Permissions.WorkersRead, tenantId, worker.CompanyId).Allowed)
        {
            return WorkerErrors.NotFound;
        }

        return UseCaseResult<WorkerDto>.Success(worker);
    }
}
