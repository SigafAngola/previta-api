using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

/// <summary>
/// Trabalhadores e limites por empresa: o ADMIN define o máximo, o MANAGER admite trabalhadores dentro desse limite e
/// só nas empresas que gere.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class WorkerEndpointsTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Gestor_admite_trabalhadores_ate_ao_limite_definido_pelo_admin()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [company]);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);

        var limit = await PutLimitAsync(env.AdminA, company, 1);
        var first = await CreateAsync(manager, company, "Ana", "BI-1");
        var second = await CreateAsync(manager, company, "Bruno", "BI-2");
        var shrink = await PutLimitAsync(env.AdminA, company, 0);
        var afterAdmission = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/companies/{company}", Ct);

        Assert.Equal(1, (await limit.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("maxWorkers").GetInt32());
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal("ORG.COMPANY.WORKER_LIMIT_REACHED", await AuthTests.CodeAsync(second));
        Assert.Equal("ORG.COMPANY.WORKER_LIMIT_BELOW_ACTIVE", await AuthTests.CodeAsync(shrink));
        Assert.Equal(1, afterAdmission.GetProperty("activeWorkers").GetInt32());

        // Desactivar liberta a vaga; reactivar volta a contar para o limite.
        var firstId = (await first.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var deactivated = await manager.PostAsync($"/api/v1/workers/{firstId}/deactivate", null, Ct);
        var secondAgain = await CreateAsync(manager, company, "Bruno", "BI-2");
        var reactivate = await manager.PostAsync($"/api/v1/workers/{firstId}/activate", null, Ct);
        var raise = await PutLimitAsync(env.AdminA, company, null);
        var reactivated = await manager.PostAsync($"/api/v1/workers/{firstId}/activate", null, Ct);
        var final = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/companies/{company}", Ct);

        Assert.Equal("Inactive", (await deactivated.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Created, secondAgain.StatusCode);
        Assert.Equal("ORG.COMPANY.WORKER_LIMIT_REACHED", await AuthTests.CodeAsync(reactivate));
        Assert.Equal(JsonValueKind.Null, (await raise.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("maxWorkers").ValueKind);
        Assert.Equal(HttpStatusCode.OK, reactivated.StatusCode);
        Assert.Equal(2, final.GetProperty("activeWorkers").GetInt32());
    }

    [Fact]
    public async Task So_o_admin_define_o_limite()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [company]);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);

        var byManager = await PutLimitAsync(manager, company, 1000);
        var invalid = await PutLimitAsync(env.AdminA, company, -1);
        var otherTenant = await PutLimitAsync(env.AdminB, company, 10);

        Assert.Equal(HttpStatusCode.Forbidden, byManager.StatusCode);
        Assert.Equal("ORG.COMPANY.WORKER_LIMIT_INVALID", await AuthTests.CodeAsync(invalid));
        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
    }

    [Fact]
    public async Task Gestor_so_ve_e_gere_trabalhadores_das_suas_empresas()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Minha", "5000000001");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra", "5000000002");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [mine]);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);
        await TwoTenants.CreateWorkerAsync(env.AdminA, mine, "Ana");
        var outside = await TwoTenants.CreateWorkerAsync(env.AdminA, other, "Bruno");

        var list = await manager.GetFromJsonAsync<JsonElement>("/api/v1/workers", Ct);
        var read = await manager.GetAsync($"/api/v1/workers/{outside}", Ct);
        var deactivate = await manager.PostAsync($"/api/v1/workers/{outside}/deactivate", null, Ct);
        var create = await CreateAsync(manager, other, "Carla", null);
        var adminList = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/workers?companyId={other}", Ct);

        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(("Ana", "Minha"), (item.GetProperty("fullName").GetString(), item.GetProperty("companyName").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deactivate.StatusCode);
        Assert.Equal("ORG.COMPANY.NOT_FOUND", await AuthTests.CodeAsync(create));
        Assert.Equal("Bruno", Assert.Single(adminList.GetProperty("items").EnumerateArray()).GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Utilizador_le_mas_nao_admite_trabalhadores()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await TwoTenants.CreateWorkerAsync(env.AdminA, company, "Ana");
        await TwoTenants.AddMemberAsync(env.AdminA, "user@a.test", ["OCCUPATIONAL_TECHNICIAN"]);
        var user = await env.Factory.LoginAsync("user@a.test", ApiFactory.MemberPassword);

        var list = await user.GetFromJsonAsync<JsonElement>("/api/v1/workers", Ct);
        var create = await CreateAsync(user, company, "Bruno", null);

        Assert.Equal(1, list.GetProperty("totalCount").GetInt64());
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Documento_repetido_e_edicao_com_If_Match()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        var companyB = await TwoTenants.CreateCompanyAsync(env.AdminB, "Empresa", "5000000001");
        var id = await TwoTenants.CreateWorkerAsync(env.AdminA, company, "Ana", "bi-1");

        var duplicate = await CreateAsync(env.AdminA, company, "Outra", "BI-1");
        var sameInOtherTenant = await CreateAsync(env.AdminB, companyB, "Ana", "BI-1");
        var url = $"/api/v1/workers/{id}";
        var etag = (await env.AdminA.GetAsync(url, Ct)).Headers.ETag!.Tag;
        var updated = await PatchAsync(env.AdminA, url, new { fullName = "Ana Silva", documentNumber = "BI-1", jobTitle = "Soldadora" }, etag);
        var stale = await PatchAsync(env.AdminA, url, new { fullName = "Outra", documentNumber = "BI-1", jobTitle = "X" }, etag);
        var fromOtherTenant = await env.AdminB.GetAsync(url, Ct);

        Assert.Equal("ORG.WORKER.DOCUMENT_NUMBER_TAKEN", await AuthTests.CodeAsync(duplicate));
        Assert.Equal(HttpStatusCode.Created, sameInOtherTenant.StatusCode);
        var body = await updated.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(("Ana Silva", "Soldadora"), (body.GetProperty("fullName").GetString(), body.GetProperty("jobTitle").GetString()));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, fromOtherTenant.StatusCode);
    }

    [Fact]
    public async Task Gestor_so_da_acesso_as_empresas_que_gere()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Minha", "5000000001");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra", "5000000002");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [mine]);
        await TwoTenants.AddMemberAsync(env.AdminA, "outro@a.test", ["OCCUPATIONAL_TECHNICIAN"], [other]);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);

        var inside = await manager.PostAsJsonAsync("/api/v1/members", Member("colega@a.test", "OCCUPATIONAL_TECHNICIAN", mine), Ct);
        var outside = await manager.PostAsJsonAsync("/api/v1/members", Member("intruso@a.test", "OCCUPATIONAL_TECHNICIAN", other), Ct);
        var members = await manager.GetFromJsonAsync<JsonElement>("/api/v1/members?sort=email", Ct);
        var adminMe = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);
        var adminMembership = adminMe.GetProperty("memberships")[0].GetProperty("membershipId").GetGuid();
        var readAdmin = await manager.GetAsync($"/api/v1/members/{adminMembership}", Ct);
        var revokeAdmin = await manager.PostAsync($"/api/v1/members/{adminMembership}/revoke", null, Ct);

        Assert.Equal(HttpStatusCode.Created, inside.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outside.StatusCode);
        Assert.Equal("IDENTITY.MEMBERSHIP.SCOPE_OUTSIDE_OWN", await AuthTests.CodeAsync(outside));
        Assert.Equal(["colega@a.test", "gestor@a.test"], members.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("email").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, readAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, revokeAdmin.StatusCode);
    }

    private static object Member(string email, string role, Guid company) => new
    {
        email,
        displayName = email,
        initialPassword = ApiFactory.MemberPassword,
        roles = new[] { role },
        companyScope = new[] { company },
    };

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, Guid companyId, string fullName, string? documentNumber) =>
        client.PostAsJsonAsync("/api/v1/workers", new { companyId, fullName, documentNumber, jobTitle = "Operário" }, Ct);

    private static Task<HttpResponseMessage> PutLimitAsync(HttpClient client, Guid companyId, int? maxWorkers) =>
        client.PutAsJsonAsync($"/api/v1/companies/{companyId}/worker-limit", new { maxWorkers }, Ct);

    private static async Task<HttpResponseMessage> PatchAsync(HttpClient client, string url, object body, string etag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body) };
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
        return await client.SendAsync(request, Ct);
    }
}
