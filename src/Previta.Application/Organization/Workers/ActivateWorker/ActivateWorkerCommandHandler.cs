using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Common;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.ActivateWorker;

internal sealed class ActivateWorkerCommandHandler(WorkerAdministration administration) : ICommandHandler<ActivateWorkerCommand, WorkerDto>
{
    public Task<UseCaseResult<WorkerDto>> HandleAsync(ActivateWorkerCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.WorkerId,
            request.ExpectedVersion,
            ActivateWorkerCommand.AuditAction,
            (worker, company) =>
            {
                if (worker.Status == WorkerStatus.Active)
                {
                    return Task.FromResult(Result.Failure(WorkerErrors.AlreadyActive));
                }

                var admitted = company.AdmitWorker();
                return Task.FromResult(admitted.IsFailure ? admitted : worker.Activate());
            },
            cancellationToken);
    }
}
