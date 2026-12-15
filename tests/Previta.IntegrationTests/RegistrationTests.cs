using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Abstractions.Messaging;
using Previta.Domain.Platform.Tenants;

namespace Previta.IntegrationTests;

/// <summary>Registo público: cada registo cria uma organização e o seu primeiro ADMIN.</summary>
[Collection(PostgresTestGroup.Name)]
public sealed class RegistrationTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Registo_cria_organizacao_com_o_registante_como_admin()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.EnsurePricingAsync();

        var response = await RegisterAsync(factory, "Clínica Luanda", "dono@luanda.test");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/v1/auth/me", response.Headers.Location!.OriginalString);
        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var client = factory.ClientWithToken(tokens.GetProperty("accessToken").GetString()!);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);
        var membership = Assert.Single(me.GetProperty("memberships").EnumerateArray());
        Assert.Equal(["TENANT_ADMIN"], membership.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Empty(membership.GetProperty("companyScope").EnumerateArray());
        Assert.Equal("Clínica Luanda", membership.GetProperty("tenantName").GetString());
        Assert.StartsWith("clinica-luanda-", membership.GetProperty("tenantCode").GetString(), StringComparison.Ordinal);
        Assert.Equal(7, membership.GetProperty("tenantId").GetGuid().Version);
        Assert.Contains("org.companies.limits.manage", me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));

        // Sem licença, a organização está suspensa e as operações empresariais ficam bloqueadas.
        var company = await client.PostAsync("/api/v1/companies", Companies.Form("Empresa", "5417000000"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, company.StatusCode);

        await TwoTenants.LicenseTestSupport.ActivateAsync(client, "/api/v1/billing/organization/licenses");
        company = await client.PostAsync("/api/v1/companies", Companies.Form("Empresa", "5417000000"), Ct);
        Assert.Equal(HttpStatusCode.Created, company.StatusCode);
        Assert.Equal("Inactive", (await company.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Sem_registo_publico_ligado_ninguem_sem_sessao_cria_organizacao()
    {
        await using var factory = await CreateFactoryAsync();
        factory.Settings["Auth:PublicRegistrationEnabled"] = "false";
        await using var db = factory.CreateAdminDbContext();
        var users = await db.Users.CountAsync(Ct);
        var tenants = await db.Tenants.CountAsync(Ct);

        var response = await RegisterAsync(factory, "Intrusa", "intruso@x.test");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(users, await db.Users.CountAsync(Ct));
        Assert.Equal(tenants, await db.Tenants.CountAsync(Ct));
    }

    [Fact]
    public async Task Duas_organizacoes_com_o_mesmo_nome_recebem_codigos_diferentes()
    {
        await using var factory = await CreateFactoryAsync();

        var a = await factory.RegisterOrganizationAsync("Clínica", "a@clinica.test");
        var b = await factory.RegisterOrganizationAsync("Clínica", "b@clinica.test");

        Assert.NotEqual(a, b);
    }

    [Fact]
    public async Task Email_ja_registado_devolve_409_com_codigo_estavel()
    {
        await using var factory = await CreateFactoryAsync();
        await RegisterAsync(factory, "Clínica A", "dono@clinica.test");

        var duplicate = await RegisterAsync(factory, "Clínica B", "DONO@clinica.test");
        var bootstrapEmail = await RegisterAsync(factory, "Clínica C", ApiFactory.AdminEmail);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("application/problem+json", duplicate.Content.Headers.ContentType!.MediaType);
        var problem = await duplicate.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("IDENTITY.USER.EMAIL_TAKEN", problem.GetProperty("code").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
        Assert.Equal(HttpStatusCode.Conflict, bootstrapEmail.StatusCode);
    }

    [Fact]
    public async Task Pedido_invalido_devolve_400_com_erros_por_campo()
    {
        await using var factory = await CreateFactoryAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new { organizationName = "", displayName = "Eu", email = "eu@x.test", password = "curta" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("VALIDATION.FAILED", problem.GetProperty("code").GetString());
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("OrganizationName", out _));
        Assert.True(errors.TryGetProperty("Password", out _));
    }

    [Fact]
    public async Task Administrador_do_bootstrap_so_administra_a_plataforma_sem_organizacao_inicial()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.MigrateAsync();

        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);

        Assert.Empty(me.GetProperty("memberships").EnumerateArray());
        Assert.Contains("platform.tenants.manage", me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));
        await using var db = factory.CreateAdminDbContext();
        Assert.Equal(0, await db.Tenants.CountAsync(Ct));
    }

    [Fact]
    public async Task Evento_de_dominio_e_publicado_na_mesma_unidade_de_trabalho()
    {
        var consumer = new TenantRegisteredRecorder();
        await using var factory = await CreateFactoryAsync();
        factory.ConfigureTestServices = services => services.AddSingleton<IDomainEventConsumer<TenantRegistered>>(consumer);

        var tenantId = await factory.RegisterOrganizationAsync("Clínica Benguela", "dono@benguela.test");
        var duplicate = await RegisterAsync(factory, "Outra", "dono@benguela.test");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var received = Assert.Single(consumer.Received);
        Assert.Equal(tenantId, received.TenantId);
        Assert.StartsWith("clinica-benguela-", received.Code, StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> RegisterAsync(ApiFactory factory, string organizationName, string email) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new
        {
            organizationName,
            displayName = "Dono",
            email,
            password = ApiFactory.MemberPassword,
        }, Ct);

    private sealed class TenantRegisteredRecorder : IDomainEventConsumer<TenantRegistered>
    {
        public List<TenantRegistered> Received { get; } = [];

        public Task HandleAsync(TenantRegistered domainEvent, CancellationToken cancellationToken)
        {
            lock (Received)
            {
                Received.Add(domainEvent);
            }

            return Task.CompletedTask;
        }
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        return factory;
    }
}
