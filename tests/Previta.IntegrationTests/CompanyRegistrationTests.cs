using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace Previta.IntegrationTests;

/// <summary>
/// Registo de empresa cliente com logotipo, limite de colaboradores e adesão anual (adesão + colaboradores × valor).
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class CompanyRegistrationTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Registo_completo_emite_adesao_guarda_logotipo_e_envia_boas_vindas()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;

        var response = await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("Sonangol Teste", "5417000001", employeeLimit: 120, email: "RH@Sonangol.test"), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var company = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = company.GetProperty("id").GetGuid();
        Assert.Equal("rh@sonangol.test", company.GetProperty("email").GetString());
        Assert.Equal(120, company.GetProperty("employeeLimit").GetInt32());
        Assert.Equal($"/api/v1/companies/{id}/logo", company.GetProperty("logoUrl").GetString());

        var logo = await env.AdminA.GetAsync($"/api/v1/companies/{id}/logo", Ct);
        Assert.Equal(HttpStatusCode.OK, logo.StatusCode);
        Assert.Equal("image/png", logo.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Companies.Png, await logo.Content.ReadAsByteArrayAsync(Ct));

        var subscription = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/companies/{id}/subscription", Ct);
        Assert.Equal(120, subscription.GetProperty("employeeLimit").GetInt32());
        Assert.Equal(200_000m, subscription.GetProperty("annualAdhesionFee").GetDecimal());
        Assert.Equal(200_000m + (120 * 1_500m), subscription.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(subscription.GetProperty("totalAmount").GetDecimal(), subscription.GetProperty("outstandingAmount").GetDecimal());
        Assert.Equal("AOA", subscription.GetProperty("currency").GetString());
        var start = DateOnly.Parse(subscription.GetProperty("periodStart").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(start.AddYears(1).AddDays(-1), DateOnly.Parse(subscription.GetProperty("periodEnd").GetString()!, System.Globalization.CultureInfo.InvariantCulture));
        var kinds = subscription.GetProperty("charges").EnumerateArray().Select(c => c.GetProperty("kind").GetString()).ToList();
        Assert.Equal(["Adhesion", "Employees"], kinds);

        var welcome = Assert.Single(env.Factory.Welcome.Companies);
        Assert.Equal("rh@sonangol.test", welcome.To);
        Assert.Equal(120, welcome.EmployeeLimit);
        Assert.Equal(380_000m, welcome.TotalAmount);
    }

    [Fact]
    public async Task Sem_logotipo_ou_sem_limite_devolve_400_por_campo()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;

        var response = await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("Sem logo", "5417000002", employeeLimit: null, withLogo: false), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Logo", out _));
        Assert.True(errors.TryGetProperty("EmployeeLimit", out _));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
    [InlineData("GIF89a....")]
    public async Task Logotipo_que_nao_e_PNG_JPEG_ou_WebP_e_recusado(string content)
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;

        var response = await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("Logo mau", "5417000003", logo: System.Text.Encoding.UTF8.GetBytes(content)), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("ORG.COMPANY.LOGO_INVALID", await AuthTests.CodeAsync(response));
    }

    [Fact]
    public async Task Logotipo_acima_de_1MB_e_recusado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;
        var big = new byte[(1024 * 1024) + 10];
        Companies.Png.CopyTo(big, 0);

        var response = await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("Logo grande", "5417000004", logo: big), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Logo", out _));
    }

    [Fact]
    public async Task Sem_tabela_de_precos_nao_regista_empresa()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await using var factoryScope = factory;
        await factory.MigrateAsync();
        var platform = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var tenant = await factory.CreateTenantWithAdminAsync(platform, "sem-precos", "admin@sp.test");
        var admin = await factory.LoginAsync("admin@sp.test", ApiFactory.MemberPassword, tenant);

        var response = await admin.PostAsync("/api/v1/companies", Companies.Form("Empresa", "5417000005"), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("PLATFORM.BILLING.PRICING_NOT_CONFIGURED", await AuthTests.CodeAsync(response));
        Assert.Empty(factory.Welcome.Companies);
    }

    [Fact]
    public async Task So_o_admin_da_plataforma_aumenta_o_limite_e_o_acrescimo_e_cobrado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;
        var id = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5417000006", employeeLimit: 10);

        var byTenantAdmin = await env.AdminA.PostAsJsonAsync($"/api/v1/platform/companies/{id}/employee-limit", new { newLimit = 100, reason = "quero mais" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, byTenantAdmin.StatusCode);

        var lower = await env.PlatformAdmin.PostAsJsonAsync($"/api/v1/platform/companies/{id}/employee-limit", new { newLimit = 5, reason = "erro" }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, lower.StatusCode);
        Assert.Equal("PLATFORM.BILLING.EMPLOYEE_LIMIT_NOT_INCREASED", await AuthTests.CodeAsync(lower));

        var noReason = await env.PlatformAdmin.PostAsJsonAsync($"/api/v1/platform/companies/{id}/employee-limit", new { newLimit = 30 }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var increased = await env.PlatformAdmin.PostAsJsonAsync($"/api/v1/platform/companies/{id}/employee-limit", new { newLimit = 30, reason = "Contrato aditado em Dezembro" }, Ct);
        Assert.Equal(HttpStatusCode.OK, increased.StatusCode);
        var subscription = await increased.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(30, subscription.GetProperty("employeeLimit").GetInt32());
        var extra = subscription.GetProperty("charges").EnumerateArray().Last();
        Assert.Equal("AdditionalEmployees", extra.GetProperty("kind").GetString());
        Assert.Equal(20, extra.GetProperty("quantity").GetInt32());
        Assert.Equal(20 * 1_500m, extra.GetProperty("amount").GetDecimal());
        Assert.Equal(200_000m + (30 * 1_500m), subscription.GetProperty("totalAmount").GetDecimal());

        var company = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/companies/{id}", Ct);
        Assert.Equal(30, company.GetProperty("employeeLimit").GetInt32());
        var list = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies", Ct);
        Assert.Equal(30, list.GetProperty("items")[0].GetProperty("employeeLimit").GetInt32());

        await using var connection = new NpgsqlConnection(env.Factory.Database.AdminConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM audit.events WHERE action = 'platform.employee_limit_increase' AND outcome = 'success'", connection);
        Assert.Equal(1L, await command.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task Nova_tabela_de_precos_nao_altera_adesoes_ja_emitidas()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;
        var old = await TwoTenants.CreateCompanyAsync(env.AdminA, "Antiga", "5417000007", employeeLimit: 10);

        await Companies.SetPricingAsync(env.PlatformAdmin, adhesion: 250_000m, perEmployee: 2_000m);
        var current = await env.PlatformAdmin.GetFromJsonAsync<JsonElement>("/api/v1/platform/billing/prices/current", Ct);
        Assert.Equal(250_000m, current.GetProperty("annualAdhesionFee").GetDecimal());

        var fresh = await TwoTenants.CreateCompanyAsync(env.AdminA, "Nova", "5417000008", employeeLimit: 10);

        var oldSub = await env.PlatformAdmin.GetFromJsonAsync<JsonElement>($"/api/v1/platform/companies/{old}/subscription", Ct);
        var newSub = await env.PlatformAdmin.GetFromJsonAsync<JsonElement>($"/api/v1/platform/companies/{fresh}/subscription", Ct);
        Assert.Equal(215_000m, oldSub.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(270_000m, newSub.GetProperty("totalAmount").GetDecimal());

        var all = await env.PlatformAdmin.GetFromJsonAsync<JsonElement>($"/api/v1/platform/billing/subscriptions?tenantId={env.TenantA}&hasOutstanding=true", Ct);
        Assert.Equal(2, all.GetProperty("totalCount").GetInt64());
        var history = await env.PlatformAdmin.GetFromJsonAsync<JsonElement>("/api/v1/platform/billing/prices", Ct);
        Assert.Equal(2, history.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task Precos_e_adesoes_de_plataforma_sao_recusados_a_utilizadores_de_tenant()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;

        var set = await env.AdminA.PostAsJsonAsync("/api/v1/platform/billing/prices", new { annualAdhesionFee = 1m, pricePerEmployee = 0m }, Ct);
        var list = await env.AdminA.GetAsync("/api/v1/platform/billing/subscriptions", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, set.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
    }

    [Fact]
    public async Task Logotipo_e_adesao_de_outro_tenant_devolvem_404()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;
        var companyA = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa A", "5417000009");

        Assert.Equal(HttpStatusCode.NotFound, (await env.AdminB.GetAsync($"/api/v1/companies/{companyA}/logo", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await env.AdminB.GetAsync($"/api/v1/companies/{companyA}/subscription", Ct)).StatusCode);
    }

    [Fact]
    public async Task Adicionar_membro_envia_boas_vindas_sem_password()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var factoryScope = env.Factory;

        await TwoTenants.AddMemberAsync(env.AdminA, "medico@a.test", ["OCCUPATIONAL_DOCTOR"]);

        var welcome = env.Factory.Welcome.Users.Single(u => u.To == "medico@a.test");
        Assert.True(welcome.IsNewAccount);
        Assert.Equal("Tenant tenant-a", welcome.TenantName);
        Assert.Equal(["OCCUPATIONAL_DOCTOR"], welcome.Roles);
    }
}
