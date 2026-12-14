using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants.Ports;

/// <summary>
/// Porta de persistência do agregado Tenant, a organização (implementada em Infrastructure).
/// </summary>
public interface ITenantRepository
{
    Task<Tenant?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(TenantCode code, CancellationToken cancellationToken);

    /// <summary>Tenants pelos identificadores (ex.: os das memberships do utilizador), sem tracking.</summary>
    Task<IReadOnlyList<Tenant>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    void Add(Tenant tenant);
}
