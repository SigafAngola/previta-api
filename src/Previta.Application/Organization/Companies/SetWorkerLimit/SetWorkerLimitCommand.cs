using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.SetWorkerLimit;

/// <summary>Definir o máximo de trabalhadores activos de uma empresa (nulo = sem limite). Só administradores.</summary>
public sealed record SetWorkerLimitCommand(Guid CompanyId, int? MaxWorkers, long? ExpectedVersion) : ICommand<CompanyDto>, IAuditedRequest
{
    public const string AuditAction = "org.company_worker_limit";

    string IAuditedRequest.AuditAction => AuditAction;
}
