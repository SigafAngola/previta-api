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
        Assert.Equal(5, await TotalCountAsync(admin, "/api/v1/companies"));
        Assert.Equal(6, await TotalCountAsync(admin, "/api/v1/support/tickets"));
        Assert.Equal(150, await TotalCountAsync(admin, "/api/v1/workers"));
        Assert.True(await TotalCountAsync(admin, "/api/v1/clinical/exams") > 100);
        Assert.Equal(17, await TotalCountAsync(admin, "/api/v1/clinical/exam-types"));
        // Corpo clínico: médico, enfermeiro e técnico de laboratório, todos com cédula.
        Assert.Equal(3, await TotalCountAsync(admin, "/api/v1/clinical/staff?registered=true"));
        Assert.Equal(0, await TotalCountAsync(admin, "/api/v1/clinical/staff?registered=false"));
        var clinical = (await admin.GetFromJsonAsync<JsonElement>("/api/v1/statistics/overview", Ct)).GetProperty("clinical").GetProperty("exams");
        var withDocument = clinical.GetProperty("completedWithDocument").GetInt32();
        Assert.InRange(withDocument, 1, clinical.GetProperty("completed").GetInt32() - 1);
        var completed = await admin.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams?status=Completed&pageSize=8", Ct);
        Guid? withProof = null;
        foreach (var item in completed.GetProperty("items").EnumerateArray())
        {
            var id = item.GetProperty("id").GetGuid();
            var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams/{id}", Ct);
            if (detail.GetProperty("document").ValueKind == JsonValueKind.Object)
            {
                withProof = id;
                break;
            }
        }

        Assert.NotNull(withProof);
        var proof = await admin.GetByteArrayAsync($"/api/v1/clinical/exams/{withProof}/document", Ct);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(proof[..5]), StringComparison.Ordinal);
        var companies = await admin.GetFromJsonAsync<JsonElement>("/api/v1/companies?sort=name", Ct);
        Assert.All(companies.GetProperty("items").EnumerateArray(), c => Assert.True(c.GetProperty("employeeLimit").GetInt32() > 0));
        Assert.Single(companies.GetProperty("items").EnumerateArray(), c => c.GetProperty("status").GetString() == "Inactive");

        var rh = await factory.LoginAsync($"rh@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(1, await TotalCountAsync(rh, "/api/v1/companies"));
        var gestor = await factory.LoginAsync($"gestor@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(2, await TotalCountAsync(gestor, "/api/v1/companies"));

        var support = await factory.LoginAsync($"suporte@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(8, await TotalCountAsync(support, "/api/v1/support/tickets"));
        var platform = await factory.LoginAsync($"plataforma@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(HttpStatusCode.OK, (await platform.GetAsync("/api/v1/platform/billing/prices", Ct)).StatusCode);

        // A organização nova está suspensa até ter licença.
        var newcomer = await factory.LoginAsync($"admin-c@{DemoDataSeeder.EmailDomain}", Password);
        Assert.Equal(HttpStatusCode.Forbidden, (await newcomer.GetAsync("/api/v1/companies", Ct)).StatusCode);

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

    private static async Task<int> TotalCountAsync(HttpClient client, string url)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(url, Ct);
        return page.GetProperty("totalCount").GetInt32();
    }
}
