using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Workers.UpdateWorker;

/// <summary>Alterar os dados de um trabalhador. <see cref="ExpectedVersion"/> vem do If-Match (opcional).</summary>
public sealed record UpdateWorkerCommand(
    Guid WorkerId,
    string? FullName,
    string? DocumentNumber,
    string? JobTitle,
    long? ExpectedVersion,
    string? Gender = null,
    DateOnly? BirthDate = null,
    string? Address = null,
    string? Phone = null,
    string? Email = null,
    string? EmployeeNumber = null) : ICommand<WorkerDto>, IWorkerProfileInput, IAuditedRequest
{
    public const string AuditAction = "org.worker_update";

    string IAuditedRequest.AuditAction => AuditAction;
}
