using Microsoft.EntityFrameworkCore;
using Previta.Application.Platform.Tenants;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Repositories;

internal sealed class TenantRepository(PrevitaDbContext db) : ITenantRepository
{
    public Task<Tenant?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Tenants.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(TenantCode code, CancellationToken cancellationToken) =>
        db.Tenants.AnyAsync(t => t.Code == code, cancellationToken);

    public void Add(Tenant tenant) => db.Tenants.Add(tenant);
}
