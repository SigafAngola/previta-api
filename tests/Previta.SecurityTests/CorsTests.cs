using Previta.Api.Http;

namespace Previta.SecurityTests;

public sealed class CorsTests(SecureApiFactory factory) : IClassFixture<SecureApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Preflight_da_origem_configurada_e_aceite_com_os_headers_da_API()
    {
        var response = await PreflightAsync(SecureApiFactory.FrontendOrigin);

        Assert.Equal(SecureApiFactory.FrontendOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        var headers = response.Headers.GetValues("Access-Control-Allow-Headers").Single();
        Assert.Contains("Authorization", headers, StringComparison.Ordinal);
        Assert.Contains("X-Tenant-Id", headers, StringComparison.Ordinal);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task Preflight_de_outra_origem_nao_recebe_autorizacao()
    {
        var response = await PreflightAsync("https://malicioso.test");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Respostas_de_erro_tambem_levam_os_headers_CORS()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Add("Origin", SecureApiFactory.FrontendOrigin);

        var response = await factory.CreateClient().SendAsync(request, Ct);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(SecureApiFactory.FrontendOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains(CorrelationIdMiddleware.HeaderName, response.Headers.GetValues("Access-Control-Expose-Headers").Single(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://app.previta.ao/caminho")]
    [InlineData("ftp://app.previta.ao")]
    [InlineData("app.previta.ao")]
    public void Origem_mal_escrita_impede_o_arranque(string origin) =>
        Assert.Throws<InvalidOperationException>(() => CorsSetup.ParseOrigins(origin));

    [Fact]
    public void Lista_de_origens_aceita_virgulas_e_normaliza()
    {
        var origins = CorsSetup.ParseOrigins(" https://app.previta.ao/ , http://localhost:5173");

        Assert.Equal(["https://app.previta.ao", "http://localhost:5173"], origins);
    }

    private async Task<HttpResponseMessage> PreflightAsync(string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/companies");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,x-tenant-id");
        return await factory.CreateClient().SendAsync(request, Ct);
    }
}
