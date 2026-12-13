using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants;

/// <summary>
/// Porta de persistência do agregado Tenant (implementada em Infrastructure).
/// </summary>
public interface ITenantRepository
{
    Task<Tenant?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(TenantCode code, CancellationToken cancellationToken);

    void Add(Tenant tenant);
}
