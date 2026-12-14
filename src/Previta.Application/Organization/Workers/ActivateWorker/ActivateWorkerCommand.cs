using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Workers.ActivateWorker;

/// <summary>Reactivar um trabalhador: volta a ocupar uma vaga, por isso respeita o limite da empresa.</summary>
public sealed record ActivateWorkerCommand(Guid WorkerId, long? ExpectedVersion) : ICommand<WorkerDto>, IAuditedRequest
{
    public const string AuditAction = "org.worker_activate";

    string IAuditedRequest.AuditAction => AuditAction;
}
