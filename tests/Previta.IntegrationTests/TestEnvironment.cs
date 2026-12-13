using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

/// <summary>
/// Cenário comum: plataforma com dois tenants (A e B), cada um com o seu TENANT_ADMIN.
/// </summary>
public sealed class TwoTenants
{
    public required ApiFactory Factory { get; init; }

    public required HttpClient PlatformAdmin { get; init; }

    public required Guid TenantA { get; init; }

    public required Guid TenantB { get; init; }

    public required HttpClient AdminA { get; init; }

    public required HttpClient AdminB { get; init; }

    public static async Task<TwoTenants> CreateAsync(PostgresFixture postgres)
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        var platform = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var a = await factory.CreateTenantWithAdminAsync(platform, "tenant-a", "admin@a.test");
        var b = await factory.CreateTenantWithAdminAsync(platform, "tenant-b", "admin@b.test");
        return new TwoTenants
        {
            Factory = factory,
            PlatformAdmin = platform,
            TenantA = a,
            TenantB = b,
            AdminA = await factory.LoginAsync("admin@a.test", ApiFactory.MemberPassword),
            AdminB = await factory.LoginAsync("admin@b.test", ApiFactory.MemberPassword),
        };
    }

    public static async Task<Guid> CreateCompanyAsync(HttpClient client, string name, string taxNumber)
    {
        var response = await client.PostAsJsonAsync("/api/v1/companies", new { name, taxNumber });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    public static async Task AddMemberAsync(HttpClient tenantAdmin, string email, string[] roles, Guid[]? companyScope = null)
    {
        var response = await tenantAdmin.PostAsJsonAsync("/api/v1/members", new
        {
            email,
            displayName = email,
            initialPassword = ApiFactory.MemberPassword,
            roles,
            companyScope = companyScope ?? [],
        });
        response.EnsureSuccessStatusCode();
    }
}
