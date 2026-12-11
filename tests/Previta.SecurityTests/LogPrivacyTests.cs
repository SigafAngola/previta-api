namespace Previta.SecurityTests;

public sealed class LogPrivacyTests : IClassFixture<SecureApiFactory>
{
    private readonly SecureApiFactory _factory;

    public LogPrivacyTests(SecureApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Log_de_pedido_nao_inclui_query_string_nem_corpo()
    {
        const string pii = "923456789";
        using var content = new StringContent($$"""{"telefone":"{{pii}}"}""", System.Text.Encoding.UTF8, "application/json");

        await _factory.CreateClient().PostAsync($"/api/v1/nao-existe?bi={pii}", content, TestContext.Current.CancellationToken);

        // O log do pedido é escrito depois de a resposta ser enviada: espera até ele aparecer.
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!_factory.Logs.Messages.Any(m => m.Contains("/api/v1/nao-existe", StringComparison.Ordinal)) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        Assert.Contains(_factory.Logs.Messages, m => m.Contains("/api/v1/nao-existe", StringComparison.Ordinal));
        Assert.DoesNotContain(_factory.Logs.Messages, m => m.Contains(pii, StringComparison.Ordinal));
    }
}
