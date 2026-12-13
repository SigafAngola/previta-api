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
        await Companies.SetPricingAsync(platform);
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

    public static async Task<Guid> CreateCompanyAsync(HttpClient client, string name, string taxNumber, int employeeLimit = 50)
    {
        var response = await client.PostAsync("/api/v1/companies", Companies.Form(name, taxNumber, employeeLimit));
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

/// <summary>Formulários multipart de registo de empresa e tabela de preços para os testes.</summary>
public static class Companies
{
    /// <summary>PNG mínimo válido (1×1).</summary>
    public static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public const decimal AdhesionFee = 200_000m;
    public const decimal PricePerEmployee = 1_500m;

    public static async Task SetPricingAsync(HttpClient platformAdmin, decimal adhesion = AdhesionFee, decimal perEmployee = PricePerEmployee)
    {
        var response = await platformAdmin.PostAsJsonAsync("/api/v1/platform/billing/prices", new { annualAdhesionFee = adhesion, pricePerEmployee = perEmployee });
        response.EnsureSuccessStatusCode();
    }

    public static MultipartFormDataContent Form(
        string name,
        string taxNumber,
        int? employeeLimit = 50,
        byte[]? logo = null,
        bool withLogo = true,
        string email = "rh@empresa.test",
        IDictionary<string, string>? extra = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(name), "name" },
            { new StringContent(taxNumber), "taxNumber" },
            { new StringContent(email), "email" },
            { new StringContent("+244 923 000 000"), "phone" },
            { new StringContent("Rua Rainha Ginga, Luanda"), "address" },
            { new StringContent("Ana Responsável"), "contactName" },
        };

        if (employeeLimit is { } limit)
        {
            form.Add(new StringContent(limit.ToString(System.Globalization.CultureInfo.InvariantCulture)), "employeeLimit");
        }

        if (withLogo)
        {
            var file = new ByteArrayContent(logo ?? Png);
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            form.Add(file, "logo", "logo.png");
        }

        foreach (var (key, value) in extra ?? new Dictionary<string, string>())
        {
            form.Add(new StringContent(value), key);
        }

        return form;
    }
}
