using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Platform.Tenants.GetTenant;

/// <summary>Obter um tenant pelo identificador. Só equipa PREVITA.</summary>
public sealed record GetTenantQuery(Guid TenantId) : IQuery<TenantDto>;

internal sealed class GetTenantQueryAuthorizer(Security.AccessControl access) : Security.IAuthorizer<GetTenantQuery>
{
    public Task<Security.AccessDecision> AuthorizeAsync(GetTenantQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(access.CanOnPlatform(Domain.Identity.Permissions.PlatformTenantsManage));
}

internal sealed class GetTenantQueryHandler(Ports.ITenantRepository tenants) : IQueryHandler<GetTenantQuery, TenantDto>
{
    public async Task<Common.UseCaseResult<TenantDto>> HandleAsync(GetTenantQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenant = await tenants.GetByIdAsync(request.TenantId, cancellationToken);
        return tenant is null
            ? Domain.Platform.Tenants.TenantErrors.NotFound
            : Common.UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
