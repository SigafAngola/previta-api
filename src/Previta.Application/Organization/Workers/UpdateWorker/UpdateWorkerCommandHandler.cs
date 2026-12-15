using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Workers.Ports;
using Previta.Domain.Common;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.UpdateWorker;

internal sealed class UpdateWorkerCommandHandler(WorkerAdministration administration, IWorkerRepository workers, TimeProvider clock)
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
                var updated = worker.Update(request.ToProfile(), WorkerProfileInput.Today(clock));
                if (updated.IsFailure)
                {
                    return updated;
                }

                if (worker.DocumentNumber is { } document && await workers.DocumentNumberExistsAsync(document, worker.Id, cancellationToken))
                {
                    return Result.Failure(WorkerErrors.DocumentNumberTaken);
                }

                return worker.EmployeeNumber is { } number && await workers.EmployeeNumberExistsAsync(worker.CompanyId, number, worker.Id, cancellationToken)
                    ? Result.Failure(WorkerErrors.EmployeeNumberTaken)
                    : Result.Success();
            },
            cancellationToken);
    }
}
