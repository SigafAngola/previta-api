using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class PagingTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Listagem_pagina_ordena_e_pesquisa()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        for (var i = 1; i <= 25; i++)
        {
            await TwoTenants.CreateCompanyAsync(env.AdminA, $"Empresa {i:D2}", $"50000000{i:D2}");
        }

        var page1 = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?pageSize=10", Ct);
        Assert.Equal(25, page1.GetProperty("totalCount").GetInt64());
        Assert.Equal(3, page1.GetProperty("totalPages").GetInt32());
        Assert.True(page1.GetProperty("hasNextPage").GetBoolean());
        Assert.Equal(10, page1.GetProperty("items").GetArrayLength());
        Assert.Equal("Empresa 01", page1.GetProperty("items")[0].GetProperty("name").GetString());

        var page3 = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?pageSize=10&page=3", Ct);
        Assert.Equal(5, page3.GetProperty("items").GetArrayLength());
        Assert.False(page3.GetProperty("hasNextPage").GetBoolean());

        var desc = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?sort=-name&pageSize=1", Ct);
        Assert.Equal("Empresa 25", desc.GetProperty("items")[0].GetProperty("name").GetString());

        var search = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?q=empresa 1", Ct);
        Assert.Equal(10, search.GetProperty("totalCount").GetInt64());

        var byNif = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?q=5000000007", Ct);
        Assert.Equal(1, byNif.GetProperty("totalCount").GetInt64());

        var wildcard = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?q=%25", Ct);
        Assert.Equal(0, wildcard.GetProperty("totalCount").GetInt64());

        var active = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/companies?status=active&pageSize=1", Ct);
        Assert.Equal(25, active.GetProperty("totalCount").GetInt64());
    }

    [Theory]
    [InlineData("pageSize=101", "PAGING.INVALID_PAGE_SIZE")]
    [InlineData("page=0", "PAGING.INVALID_PAGE")]
    [InlineData("sort=password", "PAGING.INVALID_SORT")]
    [InlineData("status=apagada", "FILTER.INVALID")]
    public async Task Parametros_invalidos_devolvem_400(string query, string code)
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;

        var response = await env.AdminA.GetAsync($"/api/v1/companies?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, await AuthTests.CodeAsync(response));
    }

    [Fact]
    public async Task Listagem_de_membros_filtra_por_papel_e_pesquisa()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.AddMemberAsync(env.AdminA, "medica@a.test", ["EMPLOYEE"]);
        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [company]);

        var all = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/members?sort=email", Ct);
        Assert.Equal(3, all.GetProperty("totalCount").GetInt64());
        Assert.Equal("admin@a.test", all.GetProperty("items")[0].GetProperty("email").GetString());

        var users = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/members?role=employee", Ct);
        Assert.Equal(1, users.GetProperty("totalCount").GetInt64());

        var search = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/members?q=rh@", Ct);
        Assert.Equal(1, search.GetProperty("totalCount").GetInt64());

        var otherTenant = await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/members", Ct);
        Assert.Equal(1, otherTenant.GetProperty("totalCount").GetInt64());
    }
}
