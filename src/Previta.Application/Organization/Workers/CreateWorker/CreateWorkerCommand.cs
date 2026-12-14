using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Workers.CreateWorker;

/// <summary>Admitir um trabalhador numa empresa do tenant activo, dentro do limite de trabalhadores dela.</summary>
public sealed record CreateWorkerCommand(Guid CompanyId, string? FullName, string? DocumentNumber, string? JobTitle)
    : ICommand<WorkerDto>, IAuditedRequest
{
    public const string AuditAction = "org.worker_create";

    string IAuditedRequest.AuditAction => AuditAction;
}
