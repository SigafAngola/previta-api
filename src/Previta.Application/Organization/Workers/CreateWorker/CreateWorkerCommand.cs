using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Workers.CreateWorker;

/// <summary>Admitir um trabalhador numa empresa do tenant activo, dentro do limite de trabalhadores dela.</summary>
public sealed record CreateWorkerCommand(
    Guid CompanyId,
    string? FullName,
    string? DocumentNumber,
    string? JobTitle,
    string? Gender = null,
    DateOnly? BirthDate = null,
    string? Address = null,
    string? Phone = null,
    string? Email = null,
    string? EmployeeNumber = null) : ICommand<WorkerDto>, IWorkerProfileInput, IAuditedRequest
{
    public const string AuditAction = "org.worker_create";

    string IAuditedRequest.AuditAction => AuditAction;
}
