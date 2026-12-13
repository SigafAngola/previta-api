using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class PasswordResetTests(PostgresFixture postgres)
{
    private const string NewPassword = "Nova-Password-Segura-9";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fluxo_completo_troca_a_password_e_termina_as_sessoes()
    {
        await using var factory = await CreateFactoryAsync();
        var tokens = await factory.LoginForTokensAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var client = factory.CreateClient();

        var forgot = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        var body = await forgot.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(6, body.GetProperty("codeLength").GetInt32());
        Assert.Equal(600, body.GetProperty("codeExpiresInSeconds").GetInt32());

        var email = Assert.Single(factory.Emails.Codes);
        Assert.Equal(ApiFactory.AdminEmail, email.To);

        var verify = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = ApiFactory.AdminEmail, code = email.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var resetToken = (await verify.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("resetToken").GetString();

        var reset = await client.PostAsJsonAsync("/api/v1/auth/password/reset", new { resetToken, newPassword = NewPassword }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Single(factory.Emails.Changed);

        // A sessão anterior terminou: nem o access token nem o refresh token servem.
        var me = await factory.ClientWithToken(tokens.GetProperty("accessToken").GetString()!).GetAsync("/api/v1/auth/me", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = tokens.GetProperty("refreshToken").GetString() }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var oldLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        await factory.LoginForTokensAsync(ApiFactory.AdminEmail, NewPassword);

        // O token de redefinição é de uso único.
        var again = await client.PostAsJsonAsync("/api/v1/auth/password/reset", new { resetToken, newPassword = "Outra-Password-Segura-1" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("AUTH.PASSWORD_RESET.INVALID_TOKEN", await AuthTests.CodeAsync(again));
    }

    [Fact]
    public async Task Email_sem_conta_tem_a_mesma_resposta_e_nao_envia_nada()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();

        var known = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = "ninguem@previta.test" }, Ct);

        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(Ct), await unknown.Content.ReadAsStringAsync(Ct));
        Assert.Single(factory.Emails.Codes);

        var verify = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = "ninguem@previta.test", code = "123456" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
        Assert.Equal("AUTH.PASSWORD_RESET.INVALID_CODE", await AuthTests.CodeAsync(verify));
    }

    [Fact]
    public async Task Cinco_codigos_errados_invalidam_o_pedido()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        var code = Assert.Single(factory.Emails.Codes).Code;
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < 5; i++)
        {
            var attempt = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = ApiFactory.AdminEmail, code = wrong }, Ct);
            Assert.Equal("AUTH.PASSWORD_RESET.INVALID_CODE", await AuthTests.CodeAsync(attempt));
        }

        var right = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = ApiFactory.AdminEmail, code }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, right.StatusCode);
    }

    [Fact]
    public async Task Novo_pedido_anula_o_codigo_anterior()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        Assert.Equal(2, factory.Emails.Codes.Count);
        var (first, second) = (factory.Emails.Codes[0].Code, factory.Emails.Codes[1].Code);

        if (first != second)
        {
            var old = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = ApiFactory.AdminEmail, code = first }, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        }

        var current = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = ApiFactory.AdminEmail, code = second }, Ct);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
    }

    [Fact]
    public async Task Pedido_repetido_dentro_do_intervalo_nao_envia_outro_email()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync(), resendCooldown: "00:01:00");
        await using (factory)
        {
            await factory.MigrateAsync();
            var client = factory.CreateClient();

            var first = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
            var second = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);

            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            Assert.Equal(await first.Content.ReadAsStringAsync(Ct), await second.Content.ReadAsStringAsync(Ct));
            Assert.Single(factory.Emails.Codes);
        }
    }

    [Fact]
    public async Task Password_nova_curta_e_recusada_e_o_token_continua_valido()
    {
        await using var factory = await CreateFactoryAsync();
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        var verify = await client.PostAsJsonAsync("/api/v1/auth/password/verify-code", new { email = ApiFactory.AdminEmail, code = factory.Emails.Codes[0].Code }, Ct);
        var resetToken = (await verify.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("resetToken").GetString();

        var weak = await client.PostAsJsonAsync("/api/v1/auth/password/reset", new { resetToken, newPassword = "curta" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        var ok = await client.PostAsJsonAsync("/api/v1/auth/password/reset", new { resetToken, newPassword = NewPassword }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
    }

    [Fact]
    public async Task Base_de_dados_guarda_so_hashes()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = ApiFactory.AdminEmail }, Ct);
        var code = factory.Emails.Codes[0].Code;

        await using var db = factory.CreateAdminDbContext();
        var challenge = await db.PasswordResetChallenges.SingleAsync(Ct);
        Assert.Equal(32, challenge.CodeHash.Length);
        Assert.NotEqual(System.Text.Encoding.UTF8.GetBytes(code), challenge.CodeHash);
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        return factory;
    }
}
