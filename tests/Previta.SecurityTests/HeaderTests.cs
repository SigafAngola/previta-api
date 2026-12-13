using Previta.Api.Http;

namespace Previta.SecurityTests;

public sealed class HeaderTests : IClassFixture<SecureApiFactory>
{
    private readonly SecureApiFactory _factory;

    public HeaderTests(SecureApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Respostas_tem_headers_de_seguranca_e_nao_revelam_servidor()
    {
        var response = await _factory.CreateClient().GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.False(response.Headers.Contains("Server"));
    }

    [Fact]
    public async Task Correlation_id_seguro_do_cliente_e_devolvido()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "abc-123");

        var response = await _factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("abc-123", response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
    }

    [Theory]
    [InlineData("linha\rinjectada")]
    [InlineData("<script>")]
    [InlineData("valor com espaços")]
    public async Task Correlation_id_inseguro_e_substituido(string unsafeValue)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, unsafeValue);

        var response = await _factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
        var returned = response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();

        Assert.NotEqual(unsafeValue, returned);
        Assert.True(CorrelationIdMiddleware.IsSafe(returned));
    }

    [Fact]
    public void Correlation_id_com_mais_de_64_caracteres_e_inseguro()
    {
        Assert.False(CorrelationIdMiddleware.IsSafe(new string('a', 65)));
    }
}
