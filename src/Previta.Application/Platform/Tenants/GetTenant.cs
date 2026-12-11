using Previta.Application.Common;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants;

/// <summary>
/// Caso de uso: obter um tenant pelo identificador.
/// </summary>
public sealed class GetTenantHandler(ITenantRepository tenants)
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenant = await tenants.GetByIdAsync(id, cancellationToken);
        return tenant is null
            ? TenantErrors.NotFound
            : UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
