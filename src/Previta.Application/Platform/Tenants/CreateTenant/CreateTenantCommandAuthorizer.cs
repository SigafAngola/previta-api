using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Platform.Tenants.CreateTenant;

internal sealed class CreateTenantCommandAuthorizer(AccessControl access) : IAuthorizer<CreateTenantCommand>
{
    public Task<AccessDecision> AuthorizeAsync(CreateTenantCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(access.CanOnPlatform(Permissions.PlatformTenantsManage));
}
