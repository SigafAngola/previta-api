using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Platform.Tenants;

namespace Previta.Application.Organization.Profile.RenameOrganization;

/// <summary>Mudar o nome da organização activa. <see cref="ExpectedVersion"/> vem do If-Match (opcional).</summary>
public sealed record RenameOrganizationCommand(string? Name, long? ExpectedVersion) : ICommand<TenantDto>, IAuditedRequest
{
    public const string AuditAction = "org.organization_rename";

    string IAuditedRequest.AuditAction => AuditAction;
}
