using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Platform.Tenants;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Organization.Profile.GetOrganization;

internal sealed class GetOrganizationQueryHandler(ITenantContext context, ITenantRepository tenants) : IQueryHandler<GetOrganizationQuery, TenantDto>
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(GetOrganizationQuery request, CancellationToken cancellationToken)
    {
        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var tenant = await tenants.GetByIdAsync(tenantId, cancellationToken);
        return tenant is null ? TenantErrors.NotFound : UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
