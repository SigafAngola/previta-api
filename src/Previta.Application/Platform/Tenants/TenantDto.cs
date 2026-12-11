using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants;

public sealed record TenantDto(
    Guid Id,
    string Name,
    string Code,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version)
{
    public static TenantDto From(Tenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        return new(tenant.Id, tenant.Name, tenant.Code.Value, tenant.Status.ToString(), tenant.CreatedAt, tenant.UpdatedAt, tenant.Version);
    }
}
