using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Workers.Ports;
using Previta.Domain.Common;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.UpdateWorker;

internal sealed class UpdateWorkerCommandHandler(WorkerAdministration administration, IWorkerRepository workers)
    : ICommandHandler<UpdateWorkerCommand, WorkerDto>
{
    public Task<UseCaseResult<WorkerDto>> HandleAsync(UpdateWorkerCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.WorkerId,
            request.ExpectedVersion,
            UpdateWorkerCommand.AuditAction,
            async (worker, _) =>
            {
                var updated = worker.Update(request.FullName, request.DocumentNumber, request.JobTitle);
                if (updated.IsFailure)
                {
                    return updated;
                }

                return worker.DocumentNumber is { } document && await workers.DocumentNumberExistsAsync(document, worker.Id, cancellationToken)
                    ? Result.Failure(WorkerErrors.DocumentNumberTaken)
                    : Result.Success();
            },
            cancellationToken);
    }
}
