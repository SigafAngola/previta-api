using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Organization.Workers.DeactivateWorker;

internal sealed class DeactivateWorkerCommandHandler(WorkerAdministration administration) : ICommandHandler<DeactivateWorkerCommand, WorkerDto>
{
    public Task<UseCaseResult<WorkerDto>> HandleAsync(DeactivateWorkerCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.WorkerId,
            request.ExpectedVersion,
            DeactivateWorkerCommand.AuditAction,
            (worker, company) =>
            {
                var deactivated = worker.Deactivate();
                if (deactivated.IsSuccess)
                {
                    company.ReleaseWorker();
                }

                return Task.FromResult(deactivated);
            },
            cancellationToken);
    }
}
