using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class TenantEndpointsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Criar_e_obter_tenant()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var created = await client.PostAsJsonAsync("/api/v1/platform/tenants", new { name = "Clínica Luanda", code = "clinica-luanda" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal(7, id.Version);
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal($"/api/v1/platform/tenants/{id}", created.Headers.Location!.OriginalString);

        var fetched = await client.GetAsync(created.Headers.Location, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal("\"1\"", fetched.Headers.ETag!.Tag);
        var fetchedBody = await fetched.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("clinica-luanda", fetchedBody.GetProperty("code").GetString());
        Assert.Equal(DateTimeKind.Utc, fetchedBody.GetProperty("createdAt").GetDateTimeOffset().UtcDateTime.Kind);
    }

    [Fact]
    public async Task Codigo_duplicado_devolve_409_com_codigo_estavel()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        await client.PostAsJsonAsync("/api/v1/platform/tenants", new { name = "A", code = "clinica" }, TestContext.Current.CancellationToken);

        var response = await client.PostAsJsonAsync("/api/v1/platform/tenants", new { name = "B", code = "CLINICA" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("PLATFORM.TENANT.CODE_TAKEN", problem.GetProperty("code").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Pedido_invalido_devolve_400_com_erros_por_campo()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var response = await client.PostAsJsonAsync("/api/v1/platform/tenants", new { name = "", code = "x" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("VALIDATION.FAILED", problem.GetProperty("code").GetString());
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Name", out _));
        Assert.True(errors.TryGetProperty("Code", out _));
    }

    [Fact]
    public async Task Tenant_inexistente_devolve_404()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var response = await client.GetAsync($"/api/v1/platform/tenants/{Guid.CreateVersion7()}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("PLATFORM.TENANT.NOT_FOUND", problem.GetProperty("code").GetString());
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        return factory;
    }
}
