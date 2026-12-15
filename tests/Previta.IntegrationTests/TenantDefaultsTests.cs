using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Previta.Infrastructure.Seeding;

namespace Previta.IntegrationTests;

/// <summary>
/// Dados base de produção: cada organização nasce com o catálogo clínico base (registo público ou área da
/// plataforma); o migrator repõe-no nas organizações sem catálogo e nunca mexe num catálogo já criado.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class TenantDefaultsTests(PostgresFixture postgres)
{
    private const int DefaultExamTypes = 15;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Organizacao_registada_nasce_com_o_catalogo_clinico_base()
    {
        await using var factory = await CreateFactoryAsync();

        var tenantId = await factory.RegisterOrganizationAsync("Clínica Huambo", "dono@huambo.test");

        Assert.Equal(DefaultExamTypes, await CatalogSizeAsync(factory, "dono@huambo.test", tenantId));
    }

    [Fact]
    public async Task Organizacao_criada_pela_plataforma_nasce_com_o_catalogo_clinico_base()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.EnsurePricingAsync();
        using var platform = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var tenantId = await factory.CreateTenantWithAdminAsync(platform, "lubango", "admin@lubango.test");

        Assert.Equal(DefaultExamTypes, await CatalogSizeAsync(factory, "admin@lubango.test", tenantId));
    }

    [Fact]
    public async Task Migrator_repoe_o_catalogo_so_nas_organizacoes_sem_catalogo()
    {
        await using var factory = await CreateFactoryAsync();
        var empty = await factory.RegisterOrganizationAsync("Sem Catálogo", "dono@vazio.test");
        var custom = await factory.RegisterOrganizationAsync("Com Catálogo", "dono@proprio.test");
        using (var owner = await factory.LoginAsync("dono@proprio.test", ApiFactory.MemberPassword, custom))
        {
            (await owner.PostAsJsonAsync("/api/v1/clinical/exam-types", new { name = "Prova de esforço", category = "Functional" }, Ct)).EnsureSuccessStatusCode();
        }

        // Uma organização antiga, sem catálogo (a RLS exige o tenant na sessão para apagar).
        await using (var db = factory.CreateAdminDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT set_config('app.tenant_id', {empty.ToString()}, false); DELETE FROM clinical.exam_types WHERE tenant_id = {empty};", Ct);
        }

        Assert.Equal(0, await CatalogSizeAsync(factory, "dono@vazio.test", empty));

        var defaults = factory.Services.GetRequiredService<TenantDefaults>();
        var first = await defaults.EnsureAllAsync(Ct);
        var again = await defaults.EnsureAllAsync(Ct);

        Assert.Equal(1, first);
        Assert.Equal(0, again);
        Assert.Equal(DefaultExamTypes, await CatalogSizeAsync(factory, "dono@vazio.test", empty));
        Assert.Equal(DefaultExamTypes + 1, await CatalogSizeAsync(factory, "dono@proprio.test", custom));
    }

    private static async Task<int> CatalogSizeAsync(ApiFactory factory, string email, Guid tenantId)
    {
        using var client = await factory.LoginAsync(email, ApiFactory.MemberPassword, tenantId);
        var catalog = await client.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exam-types?pageSize=100", Ct);
        return catalog.GetProperty("totalCount").GetInt32();
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        return factory;
    }
}
