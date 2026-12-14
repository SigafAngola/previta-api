using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Workers.DeactivateWorker;

/// <summary>O trabalhador deixa de estar activo e liberta a sua vaga no limite da empresa.</summary>
public sealed record DeactivateWorkerCommand(Guid WorkerId, long? ExpectedVersion) : ICommand<WorkerDto>, IAuditedRequest
{
    public const string AuditAction = "org.worker_deactivate";

    string IAuditedRequest.AuditAction => AuditAction;
}
