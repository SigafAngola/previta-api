using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class AuthTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_devolve_tokens_e_me_mostra_o_administrador_de_plataforma_sem_organizacao()
    {
        await using var factory = await CreateFactoryAsync();
        var tokens = await factory.LoginForTokensAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.False(string.IsNullOrEmpty(tokens.GetProperty("refreshToken").GetString()));
        var expires = tokens.GetProperty("accessTokenExpiresAt").GetDateTimeOffset();
        Assert.InRange(expires - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(11));

        var me = await factory.ClientWithToken(tokens.GetProperty("accessToken").GetString()!).GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);
        Assert.False(me.TryGetProperty("platformRole", out _));
        // O seeder de produção não cria organizações: o administrador só tem as permissões da plataforma.
        Assert.Empty(me.GetProperty("memberships").EnumerateArray());
        var permissions = me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ToList();
        Assert.Contains("platform.tenants.manage", permissions);
        Assert.DoesNotContain("org.organization.manage", permissions);
    }

    [Fact]
    public async Task Password_errada_e_utilizador_inexistente_dao_a_mesma_resposta()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = "errada-errada-errada" }, Ct);
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "ninguem@previta.test", password = "errada-errada-errada" }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var unknownCode = await CodeAsync(unknown);
        Assert.Equal(await CodeAsync(wrong), unknownCode);
        Assert.Equal("AUTH.INVALID_CREDENTIALS", unknownCode);
    }

    [Fact]
    public async Task Conta_bloqueia_apos_5_falhas_mesmo_com_password_certa()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = "errada-errada-errada" }, Ct);
        }

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("AUTH.INVALID_CREDENTIALS", await CodeAsync(response));
    }

    [Fact]
    public async Task Refresh_roda_o_token_e_reutilizacao_revoga_a_sessao()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();
        var first = await factory.LoginForTokensAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var firstRefresh = first.GetProperty("refreshToken").GetString();

        var rotated = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefresh }, Ct);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var second = await rotated.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.NotEqual(firstRefresh, second.GetProperty("refreshToken").GetString());
        Assert.Equal(first.GetProperty("sessionId").GetGuid(), second.GetProperty("sessionId").GetGuid());

        // Reutilização do token antigo: recusada e a sessão inteira é revogada.
        var reuse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefresh }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        var newer = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = second.GetProperty("refreshToken").GetString() }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, newer.StatusCode);

        var access = await factory.ClientWithToken(second.GetProperty("accessToken").GetString()!).GetAsync("/api/v1/auth/me", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, access.StatusCode);
        Assert.Equal("AUTH.SESSION_REVOKED", await CodeAsync(access));

        await using var db = factory.CreateAdminDbContext();
        Assert.Contains(db.Database.SqlQuery<string>($"SELECT action AS \"Value\" FROM audit.events").ToList(), a => a == "auth.refresh_token_reuse");
    }

    [Fact]
    public async Task Logout_invalida_o_access_token_da_sessao()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/logout", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Logout_all_termina_todas_as_sessoes()
    {
        await using var factory = await CreateFactoryAsync();
        var one = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var two = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var sessions = await one.GetFromJsonAsync<JsonElement>("/api/v1/auth/sessions", Ct);
        Assert.Equal(2, sessions.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, sessions.GetProperty("items").GetArrayLength());
        var firstSessionPage = await one.GetFromJsonAsync<JsonElement>("/api/v1/auth/sessions?pageSize=1", Ct);
        Assert.Equal(2, firstSessionPage.GetProperty("totalCount").GetInt64());
        Assert.Single(firstSessionPage.GetProperty("items").EnumerateArray());
        Assert.True(firstSessionPage.GetProperty("hasNextPage").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await one.PostAsync("/api/v1/auth/logout-all", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await one.GetAsync("/api/v1/auth/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await two.GetAsync("/api/v1/auth/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Nao_e_possivel_revogar_a_sessao_de_outro_utilizador()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var sessionsOfA = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/auth/sessions", Ct);
        var sessionOfA = sessionsOfA.GetProperty("items")[0].GetProperty("id").GetGuid();

        var response = await env.AdminB.DeleteAsync($"/api/v1/auth/sessions/{sessionOfA}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await env.AdminA.GetAsync("/api/v1/auth/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Login_tem_limite_de_pedidos_por_minuto()
    {
        var database = await postgres.CreateEmptyDatabaseAsync();
        await using var factory = new ApiFactory(database, authPermitPerMinute: 2);
        await factory.MigrateAsync();
        var client = factory.CreateClient();

        HttpResponseMessage? last = null;
        for (var i = 0; i < 3; i++)
        {
            last = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "x@previta.test", password = "errada-errada-errada" }, Ct);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.Equal("REQUEST.RATE_LIMITED", await CodeAsync(last));
    }

    [Fact]
    public async Task Pedido_sem_token_devolve_401_problem_details()
    {
        await using var factory = await CreateFactoryAsync();

        var response = await factory.CreateClient().GetAsync("/api/v1/companies", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        return factory;
    }

    internal static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
}
