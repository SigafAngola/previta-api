using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.SecurityTests;

public sealed class ErrorDisclosureTests : IClassFixture<SecureApiFactory>
{
    private readonly SecureApiFactory _factory;

    public ErrorDisclosureTests(SecureApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Erro_500_nao_expoe_mensagem_nem_stack_trace()
    {
        var response = await _factory.CreateClient().GetAsync("/__test/throw", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain(SecureApiFactory.SecretInException, body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.DoesNotContain(" at ", body, StringComparison.Ordinal);

        var problem = JsonSerializer.Deserialize<JsonElement>(body);
        Assert.Equal("SERVER.UNEXPECTED", problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Rota_desconhecida_devolve_problem_details_404()
    {
        var response = await _factory.CreateClient().GetAsync("/api/v1/nao-existe", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Endpoints_de_gestao_exigem_autenticacao()
    {
        // O registo de empresas é multipart (logótipo): um pedido bem formado sem token recebe 401, não detalhes.
        using var form = new MultipartFormDataContent
        {
            { new StringContent("X"), "name" },
            { new StringContent("5000000001"), "taxNumber" },
        };
        var response = await _factory.CreateClient().PostAsync("/api/v1/companies", form, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Health_ready_nao_expoe_detalhes_internos()
    {
        var response = await _factory.CreateClient().GetAsync("/health/ready", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", body);
    }
}
