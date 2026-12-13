using System.Net;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class HealthTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Ready_responde_200_com_base_de_dados_acessivel()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        var client = factory.CreateClient();

        var live = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
        var ready = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal("Healthy", await ready.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ready_responde_503_quando_a_base_de_dados_nao_responde()
    {
        var unreachable = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2";
        await using var factory = new ApiFactory(new TestDatabase(unreachable, unreachable));
        var client = factory.CreateClient();

        var live = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
        var ready = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
