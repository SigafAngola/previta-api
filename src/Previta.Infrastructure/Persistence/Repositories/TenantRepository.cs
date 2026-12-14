using Microsoft.EntityFrameworkCore;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Repositories;

internal sealed class TenantRepository(PrevitaDbContext db) : ITenantRepository
{
    public Task<Tenant?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Tenants.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Tenant>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return [];
        }

        var distinct = ids.Distinct().ToList();
        return await db.Tenants.AsNoTracking().Where(t => distinct.Contains(t.Id)).ToListAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(TenantCode code, CancellationToken cancellationToken) =>
        db.Tenants.AnyAsync(t => t.Code == code, cancellationToken);

    public void Add(Tenant tenant) => db.Tenants.Add(tenant);
}
