using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace Previta.IntegrationTests;

/// <summary>
/// Referência de erro para suporte: o ADMIN encontra pela referência (traceId) os erros da sua organização, os
/// logins falhados dos seus membros e os erros anónimos (ex.: email sem conta), e nunca os de outra organização.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class SupportTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_encontra_o_erro_da_organizacao_pela_referencia()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;

        var failed = await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("", "x"), Ct);
        var reference = await ReferenceAsync(failed);

        var found = await env.AdminA.GetAsync($"/api/v1/support/errors/{reference.ToUpperInvariant()}", Ct);
        var fromOtherTenant = await env.AdminB.GetAsync($"/api/v1/support/errors/{reference}", Ct);

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var report = await found.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(reference, report.GetProperty("reference").GetString());
        Assert.Equal(400, report.GetProperty("status").GetInt32());
        Assert.Equal("VALIDATION.FAILED", report.GetProperty("code").GetString());
        Assert.Contains("Name", report.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Equal(("POST", "/api/v1/companies"), (report.GetProperty("method").GetString(), report.GetProperty("path").GetString()));
        Assert.Equal("admin@a.test", report.GetProperty("userEmail").GetString());
        Assert.Equal(HttpStatusCode.NotFound, fromOtherTenant.StatusCode);
        Assert.Equal("SUPPORT.ERROR_REPORT.NOT_FOUND", await AuthTests.CodeAsync(fromOtherTenant));
    }

    [Fact]
    public async Task Login_falhado_aparece_ao_admin_da_organizacao_e_o_anonimo_a_todos()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        await TwoTenants.AddMemberAsync(env.AdminA, "user@a.test", ["OCCUPATIONAL_TECHNICIAN"]);
        var anonymous = env.Factory.CreateClient();

        var wrongPassword = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email = "user@a.test", password = "errada-errada-1" }, Ct);
        var unknownEmail = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email = "ninguem@a.test", password = "errada-errada-1" }, Ct);
        var reference = await ReferenceAsync(wrongPassword);

        var found = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/support/errors/{reference}", Ct);
        var fromOtherTenant = await env.AdminB.GetAsync($"/api/v1/support/errors/{reference}", Ct);
        var unknownReference = await ReferenceAsync(unknownEmail);
        var unknownForA = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/support/errors/{unknownReference}", Ct);
        var unknownForB = await env.AdminB.GetAsync($"/api/v1/support/errors/{unknownReference}", Ct);

        Assert.Equal(401, found.GetProperty("status").GetInt32());
        Assert.Equal("user@a.test", found.GetProperty("userEmail").GetString());
        Assert.Equal("password errada", found.GetProperty("note").GetString());
        Assert.Equal("/api/v1/auth/login", found.GetProperty("path").GetString());
        Assert.Equal(HttpStatusCode.NotFound, fromOtherTenant.StatusCode);

        // Sem conta não há organização nem utilizador: o erro é anónimo e qualquer administrador o encontra.
        Assert.Equal("AUTH.INVALID_CREDENTIALS", unknownForA.GetProperty("code").GetString());
        Assert.Equal("email sem conta", unknownForA.GetProperty("note").GetString());
        Assert.Equal(JsonValueKind.Null, unknownForA.GetProperty("userId").ValueKind);
        Assert.Equal(JsonValueKind.Null, unknownForA.GetProperty("userEmail").ValueKind);
        Assert.Equal(HttpStatusCode.OK, unknownForB.StatusCode);
    }

    [Fact]
    public async Task Listagem_mostra_os_erros_recentes_e_pesquisa()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var missing = await env.AdminA.GetAsync($"/api/v1/companies/{Guid.CreateVersion7()}", Ct);
        await env.AdminA.PostAsync("/api/v1/companies", Companies.Form("", "x"), Ct);
        await env.AdminB.GetAsync($"/api/v1/companies/{Guid.CreateVersion7()}", Ct);
        var reference = await ReferenceAsync(missing);

        var all = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/support/errors", Ct);
        var notFound = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/support/errors?status=404", Ct);
        var search = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/support/errors?q={reference[..12]}", Ct);
        var invalidStatus = await env.AdminA.GetAsync("/api/v1/support/errors?status=200", Ct);

        Assert.Equal(2, all.GetProperty("totalCount").GetInt64());
        Assert.Equal("VALIDATION.FAILED", all.GetProperty("items")[0].GetProperty("code").GetString());
        Assert.Equal(reference, Assert.Single(notFound.GetProperty("items").EnumerateArray()).GetProperty("reference").GetString());
        Assert.Equal(reference, Assert.Single(search.GetProperty("items").EnumerateArray()).GetProperty("reference").GetString());
        Assert.Equal("FILTER.INVALID", await AuthTests.CodeAsync(invalidStatus));
    }

    [Fact]
    public async Task So_o_admin_consulta_o_suporte()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [company]);
        await TwoTenants.AddMemberAsync(env.AdminA, "user@a.test", ["OCCUPATIONAL_TECHNICIAN"]);

        foreach (var email in new[] { "gestor@a.test", "user@a.test" })
        {
            var client = await env.Factory.LoginAsync(email, ApiFactory.MemberPassword);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/support/errors", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/support/errors/abc", Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await env.Factory.CreateClient().GetAsync("/api/v1/support/errors", Ct)).StatusCode);
    }

    [Fact]
    public async Task RLS_isola_os_erros_por_organizacao()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        await env.AdminA.GetAsync($"/api/v1/companies/{Guid.CreateVersion7()}", Ct);
        await env.AdminB.GetAsync($"/api/v1/companies/{Guid.CreateVersion7()}", Ct);

        await using var connection = new NpgsqlConnection(env.Factory.Database.AppConnectionString);
        await connection.OpenAsync(Ct);

        await env.Factory.CreateClient().GetAsync("/api/v1/companies", Ct);

        // Sem organização activa nada é visível, nem os anónimos; com ela, os seus e os anónimos.
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM ops.error_reports"));
        await ScalarAsync(connection, $"SELECT set_config('app.tenant_id', '{env.TenantA}', false)");
        Assert.Equal(2L, await ScalarAsync(connection, "SELECT count(*) FROM ops.error_reports"));
        Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM ops.error_reports WHERE tenant_id IS NULL AND user_id IS NULL"));

        var forged = $"""
            INSERT INTO ops.error_reports (id, reference, occurred_at, tenant_id, status, code, message, method, path)
            VALUES (gen_random_uuid(), 'x', now(), '{env.TenantB}', 500, 'X', 'X', 'GET', '/')
            """;
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ScalarAsync(connection, forged));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    private static async Task<string> ReferenceAsync(HttpResponseMessage response)
    {
        Assert.False(response.IsSuccessStatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("traceId").GetString()!;
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        return await command.ExecuteScalarAsync(Ct);
    }
}
