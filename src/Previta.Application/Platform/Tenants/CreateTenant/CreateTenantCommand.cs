using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Platform.Tenants.CreateTenant;

/// <summary>Registar um novo tenant (organização contratante). Só equipa PREVITA.</summary>
public sealed record CreateTenantCommand(string? Name, string? Code) : ICommand<TenantDto>, IAuditedRequest
{
    public const string AuditAction = "platform.tenant_create";

    string IAuditedRequest.AuditAction => AuditAction;
}
