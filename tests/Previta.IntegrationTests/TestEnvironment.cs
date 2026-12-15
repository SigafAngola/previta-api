using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Previta.Domain.Billing;

namespace Previta.IntegrationTests;

/// <summary>
/// Cenário comum: duas organizações (A e B) registadas pelo endpoint público, cada uma com o seu ADMIN.
/// </summary>
public sealed class TwoTenants
{
    public required ApiFactory Factory { get; init; }

    public required Guid TenantA { get; init; }

    public required Guid TenantB { get; init; }

    public required HttpClient AdminA { get; init; }

    public required HttpClient AdminB { get; init; }

    /// <summary>Administrador inicial: PLATFORM_SUPER_ADMIN (e TENANT_ADMIN da organização inicial).</summary>
    public required HttpClient PlatformAdmin { get; init; }

    public static async Task<TwoTenants> CreateAsync(PostgresFixture postgres)
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        var a = await factory.RegisterOrganizationAsync("Tenant A", "admin@a.test");
        var b = await factory.RegisterOrganizationAsync("Tenant B", "admin@b.test");

        // O administrador inicial é PLATFORM_SUPER_ADMIN (a tabela de preços já foi definida no registo).
        var platform = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return new TwoTenants
        {
            Factory = factory,
            TenantA = a,
            TenantB = b,
            AdminA = await factory.LoginAsync("admin@a.test", ApiFactory.MemberPassword),
            AdminB = await factory.LoginAsync("admin@b.test", ApiFactory.MemberPassword),
            PlatformAdmin = platform,
        };
    }

    public static async Task<Guid> CreateCompanyAsync(HttpClient client, string name, string taxNumber, int employeeLimit = 50)
    {
        var response = await client.PostAsync("/api/v1/companies", Companies.Form(name, taxNumber, employeeLimit));
        response.EnsureSuccessStatusCode();
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await LicenseTestSupport.ActivateAsync(client, $"/api/v1/billing/companies/{id}/licenses");
        return id;
    }

    internal static class LicenseTestSupport
    {
        public static async Task ActivateAsync(HttpClient client, string collectionPath)
        {
            var proofBytes = Encoding.UTF8.GetBytes("%PDF-1.7\nintegration proof");
            using var form = new MultipartFormDataContent();
            using var proof = new ByteArrayContent(proofBytes);
            form.Add(proof, "proof", "payment.pdf");

            var submitted = await client.PostAsync(collectionPath, form, TestContext.Current.CancellationToken);
            submitted.EnsureSuccessStatusCode();
            var submittedBody = await submitted.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            var licenseId = submittedBody.GetProperty("id").GetGuid();
            var licensePath = $"{collectionPath}/{licenseId}";
            var fetched = await client.GetAsync(licensePath, TestContext.Current.CancellationToken);
            fetched.EnsureSuccessStatusCode();

            using var approve = new HttpRequestMessage(HttpMethod.Post, $"{licensePath}/approve")
            {
                Content = JsonContent.Create(new
                {
                    validFrom = LicenseCalendar.Today(DateTimeOffset.UtcNow),
                    validUntil = LicenseCalendar.Today(DateTimeOffset.UtcNow).AddYears(1),
                }),
            };
            approve.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(fetched.Headers.ETag!.Tag!));
            var activated = await client.SendAsync(approve, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        }
    }

    public static async Task<Guid> AddMemberAsync(HttpClient admin, string email, string[] roles, Guid[]? companyScope = null)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/members", new
        {
            email,
            displayName = email,
            initialPassword = ApiFactory.MemberPassword,
            roles,
            companyScope = companyScope ?? [],
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
    }

    /// <summary>Pedido de admissão com os dados obrigatórios (BI único quando não é indicado).</summary>
    public static object WorkerBody(Guid companyId, string fullName, string? documentNumber = null) => new
    {
        companyId,
        fullName,
        documentNumber = documentNumber ?? $"BI{Guid.NewGuid():N}"[..14],
        jobTitle = "Operário",
        gender = "Female",
        birthDate = "1990-05-17",
        address = "Rua Rainha Ginga, Ingombota, Luanda",
    };

    /// <summary>Pedido de alteração com os dados obrigatórios.</summary>
    public static object WorkerUpdateBody(string fullName, string documentNumber, string? jobTitle) => new
    {
        fullName,
        documentNumber,
        jobTitle,
        gender = "Female",
        birthDate = "1990-05-17",
        address = "Rua Rainha Ginga, Ingombota, Luanda",
    };

    public static async Task<Guid> CreateWorkerAsync(HttpClient client, Guid companyId, string fullName, string? documentNumber = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/workers", WorkerBody(companyId, fullName, documentNumber));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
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
