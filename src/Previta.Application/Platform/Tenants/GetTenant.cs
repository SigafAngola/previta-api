using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants;

/// <summary>
/// Caso de uso: obter um tenant pelo identificador.
/// </summary>
public sealed class GetTenantHandler(ITenantContext context, AccessControl access, ITenantRepository tenants)
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var decision = access.CanOnPlatform(Permissions.PlatformTenantsManage);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var tenant = await tenants.GetByIdAsync(id, cancellationToken);
        return tenant is null
            ? TenantErrors.NotFound
            : UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
