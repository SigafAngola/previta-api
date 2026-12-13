using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Previta.Infrastructure.Seeding;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class DemoDataTests(PostgresFixture postgres)
{
    private const string Password = "Demo-Previta-2026";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seed_cria_dados_utilizaveis_respeita_ambitos_e_e_idempotente()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        var seeder = factory.Services.GetRequiredService<DemoDataSeeder>();

        await seeder.SeedAsync(Password, Ct);
        await seeder.SeedAsync(Password, Ct);

        var admin = await factory.LoginAsync($"admin@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(4, await TotalAsync(admin, "/api/v1/companies"));
        Assert.Equal(3, await TotalAsync(admin, "/api/v1/support/tickets"));
        var companies = await admin.GetFromJsonAsync<JsonElement>("/api/v1/companies?sort=name", Ct);
        Assert.All(companies.GetProperty("items").EnumerateArray(), c => Assert.True(c.GetProperty("employeeLimit").GetInt32() > 0));

        var rh = await factory.LoginAsync($"rh@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(1, await TotalAsync(rh, "/api/v1/companies"));

        var support = await factory.LoginAsync($"suporte@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(4, await TotalAsync(support, "/api/v1/support/tickets"));

        // Utilizador com dois tenants tem de escolher com X-Tenant-Id.
        var multi = await factory.LoginAsync($"multi@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(HttpStatusCode.Forbidden, (await multi.GetAsync("/api/v1/companies", Ct)).StatusCode);
    }

    [Fact]
    public async Task Password_curta_e_recusada()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.Services.GetRequiredService<DemoDataSeeder>().SeedAsync("curta", Ct));
    }

    private static async Task<int> TotalAsync(HttpClient client, string url)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(url, Ct);
        return page.GetProperty("items").GetArrayLength();
    }
}
