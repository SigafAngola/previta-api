using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace Previta.IntegrationTests;

/// <summary>
/// Testes de fuga entre tenants: IDs forjados, header forjado, mass assignment, âmbito ABAC e RLS em SQL directo.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class TenantIsolationTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tenant_B_nao_le_empresa_do_tenant_A_por_id_nem_em_listagem()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var companyA = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa A", "5000000001");

        var byId = await env.AdminB.GetAsync($"/api/v1/companies/{companyA}", Ct);
        var list = await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/companies", Ct);
        var search = await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/companies?q=Empresa", Ct);

        Assert.Equal(HttpStatusCode.NotFound, byId.StatusCode);
        Assert.Equal(0, list.GetProperty("totalCount").GetInt64());
        Assert.Equal(0, search.GetProperty("totalCount").GetInt64());
        Assert.Equal(HttpStatusCode.OK, (await env.AdminA.GetAsync($"/api/v1/companies/{companyA}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Header_de_tenant_forjado_devolve_403()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var tokens = await env.Factory.LoginForTokensAsync("admin@b.test", ApiFactory.MemberPassword);
        var forged = env.Factory.ClientWithToken(tokens.GetProperty("accessToken").GetString()!, env.TenantA);

        var response = await forged.GetAsync("/api/v1/companies", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("TENANT.NOT_MEMBER", await AuthTests.CodeAsync(response));
    }

    [Fact]
    public async Task TenantId_no_corpo_e_ignorado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;

        var response = await env.AdminB.PostAsync("/api/v1/companies", Companies.Form("Intrusa", "5000000009", extra: new Dictionary<string, string> { ["tenantId"] = env.TenantA.ToString() }), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var inA = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies", Ct);
        var inB = await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/companies", Ct);
        Assert.Equal(0, inA.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, inB.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task Mesmo_NIF_pode_existir_em_dois_tenants()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;

        await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.CreateCompanyAsync(env.AdminB, "Empresa", "5000000001");
        var duplicate = await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("Outra", "5000000001"), Ct);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("ORG.COMPANY.TAX_NUMBER_TAKEN", await AuthTests.CodeAsync(duplicate));
    }

    [Fact]
    public async Task Utilizador_com_duas_memberships_escolhe_o_tenant_e_sem_escolha_recebe_403()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa A", "5000000001");
        await TwoTenants.AddMemberAsync(env.AdminA, "dupla@previta.test", ["TENANT_ADMIN"]);
        await TwoTenants.AddMemberAsync(env.AdminB, "dupla@previta.test", ["OCCUPATIONAL_TECHNICIAN"]);

        var tokens = await env.Factory.LoginForTokensAsync("dupla@previta.test", ApiFactory.MemberPassword);
        var token = tokens.GetProperty("accessToken").GetString()!;

        var noTenant = await env.Factory.ClientWithToken(token).GetAsync("/api/v1/companies", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, noTenant.StatusCode);
        Assert.Equal("TENANT.REQUIRED", await AuthTests.CodeAsync(noTenant));

        var inA = await env.Factory.ClientWithToken(token, env.TenantA).GetFromJsonAsync<JsonElement>("/api/v1/companies", Ct);
        Assert.Equal(1, inA.GetProperty("totalCount").GetInt64());

        // Em B é HR_MANAGER: lê, mas não cria empresas.
        var createInB = await env.Factory.ClientWithToken(token, env.TenantB).PostAsync("/api/v1/companies", Companies.Form("X", "5000000002"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, createInB.StatusCode);
    }

    [Fact]
    public async Task Membership_com_ambito_so_ve_as_suas_empresas()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Minha", "5000000001");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra", "5000000002");
        await TwoTenants.AddMemberAsync(env.AdminA, "rh@cliente.test", ["COMPANY_ADMIN"], [mine]);
        var hr = await env.Factory.LoginAsync("rh@cliente.test", ApiFactory.MemberPassword);

        var list = await hr.GetFromJsonAsync<JsonElement>("/api/v1/companies", Ct);
        Assert.Equal(1, list.GetProperty("totalCount").GetInt64());
        Assert.Equal(mine, list.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await hr.GetAsync($"/api/v1/companies/{mine}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await hr.GetAsync($"/api/v1/companies/{other}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Ambito_com_empresa_de_outro_tenant_e_rejeitado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var companyB = await TwoTenants.CreateCompanyAsync(env.AdminB, "Empresa B", "5000000001");

        var response = await env.AdminA.PostAsJsonAsync("/api/v1/members", new
        {
            email = "rh@a.test",
            displayName = "RH",
            initialPassword = ApiFactory.MemberPassword,
            roles = new[] { "COMPANY_ADMIN" },
            companyScope = new[] { companyB },
        }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Escalada_de_privilegios_e_bloqueada()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.AddMemberAsync(env.AdminA, "user@a.test", ["OCCUPATIONAL_TECHNICIAN"]);
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [company]);
        var user = await env.Factory.LoginAsync("user@a.test", ApiFactory.MemberPassword);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);

        // USER não gere membros.
        var byUser = await user.PostAsJsonAsync("/api/v1/members", NewMember("x@a.test", "OCCUPATIONAL_TECHNICIAN"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, byUser.StatusCode);

        // MANAGER não cria administradores nem membros com acesso a todas as empresas.
        var adminByManager = await manager.PostAsJsonAsync("/api/v1/members", NewMember("y@a.test", "TENANT_ADMIN"), Ct);
        var unscopedByManager = await manager.PostAsJsonAsync("/api/v1/members", NewMember("z@a.test", "OCCUPATIONAL_TECHNICIAN"), Ct);
        Assert.Equal("IDENTITY.MEMBERSHIP.SCOPE_OUTSIDE_OWN", await AuthTests.CodeAsync(adminByManager));
        Assert.Equal("IDENTITY.MEMBERSHIP.SCOPE_OUTSIDE_OWN", await AuthTests.CodeAsync(unscopedByManager));

        // Papéis de plataforma não se atribuem dentro de uma organização, e as rotas de plataforma exigem um papel de plataforma.
        var platformRole = await env.AdminA.PostAsJsonAsync("/api/v1/members", NewMember("w@a.test", "PLATFORM_SUPER_ADMIN"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, platformRole.StatusCode);
        Assert.Equal("IDENTITY.MEMBERSHIP.UNKNOWN_ROLE", await AuthTests.CodeAsync(platformRole));
        var platform = await env.AdminA.PostAsJsonAsync("/api/v1/platform/tenants", new { name = "X", code = "xyz" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, platform.StatusCode);
    }

    private static object NewMember(string email, string role) => new
    {
        email,
        displayName = email,
        initialPassword = ApiFactory.MemberPassword,
        roles = new[] { role },
    };

    [Fact]
    public async Task Membro_existente_nao_tem_a_password_alterada_por_outro_tenant()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;

        var response = await env.AdminB.PostAsJsonAsync("/api/v1/members", new
        {
            email = "admin@a.test",
            displayName = "Takeover",
            initialPassword = "Nova-Password-123!",
            roles = new[] { "OCCUPATIONAL_TECHNICIAN" },
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var withNew = await env.Factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@a.test", password = "Nova-Password-123!" }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, withNew.StatusCode);
        await env.Factory.LoginAsync("admin@a.test", ApiFactory.MemberPassword);
    }

    [Fact]
    public async Task RLS_bloqueia_sql_directo_sem_tenant_e_com_tenant_errado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var companyA = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa A", "5000000001");
        var companyB = await TwoTenants.CreateCompanyAsync(env.AdminB, "Empresa B", "5000000002");
        await TwoTenants.CreateWorkerAsync(env.AdminA, companyA, "Trabalhador A");
        await TwoTenants.CreateWorkerAsync(env.AdminB, companyB, "Trabalhador B");

        await using var connection = new NpgsqlConnection(env.Factory.Database.AppConnectionString);
        await connection.OpenAsync(Ct);

        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM org.companies"));
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM org.workers"));

        await ExecAsync(connection, $"SELECT set_config('app.tenant_id', '{env.TenantA}', false)");
        Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM org.companies"));
        Assert.Equal("5000000001", await ScalarAsync(connection, "SELECT tax_number FROM org.companies"));
        Assert.Equal("Trabalhador A", await ScalarAsync(connection, "SELECT full_name FROM org.workers"));

        var insertIntoB = $"""
            INSERT INTO org.companies (id, tenant_id, name, tax_number, status, created_at, updated_at, version)
            VALUES (gen_random_uuid(), '{env.TenantB}', 'Forjada', '5000000003', 'Active', now(), now(), 1)
            """;
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(connection, insertIntoB));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);

        // A aplicação só insere na auditoria.
        var readAudit = await Assert.ThrowsAsync<PostgresException>(() => ScalarAsync(connection, "SELECT count(*) FROM audit.events"));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, readAudit.SqlState);
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        return await command.ExecuteScalarAsync(Ct);
    }

    private static async Task ExecAsync(NpgsqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(Ct);
    }
}
