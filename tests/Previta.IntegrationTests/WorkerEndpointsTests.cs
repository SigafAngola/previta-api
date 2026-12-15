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
    public async Task Lista_de_trabalhadores_filtra_por_coluna_sem_substituir_os_outros_filtros()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        await env.AdminA.PostAsJsonAsync("/api/v1/workers", new
        {
            companyId = company,
            fullName = "Ana Silva",
            documentNumber = "BI-123",
            employeeNumber = "EMP-001",
            jobTitle = "Enfermeira",
            gender = "Female",
            birthDate = "1990-04-12",
            address = "Luanda",
            phone = "+244 923 000 000",
        }, Ct);
        await env.AdminA.PostAsJsonAsync("/api/v1/workers", new
        {
            companyId = company,
            fullName = "Ana Manuel",
            documentNumber = "BI-456",
            jobTitle = "Médica",
            gender = "Female",
            birthDate = "1988-02-01",
            address = "Benguela",
        }, Ct);

        var byColumns = await env.AdminA.GetFromJsonAsync<JsonElement>(
            "/api/v1/workers?fullName=Ana&documentNumber=BI-123&employeeNumber=EMP-001&jobTitle=Enfermeira", Ct);
        var byDate = await env.AdminA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/workers?createdDate={DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(1)):yyyy-MM-dd}", Ct);

        var worker = Assert.Single(byColumns.GetProperty("items").EnumerateArray());
        Assert.Equal("Ana Silva", worker.GetProperty("fullName").GetString());
        Assert.Equal(2, byDate.GetProperty("totalCount").GetInt32());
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
        var updated = await PatchAsync(env.AdminA, url, TwoTenants.WorkerUpdateBody("Ana Silva", "BI-1", "Soldadora"), etag);
        var stale = await PatchAsync(env.AdminA, url, TwoTenants.WorkerUpdateBody("Outra", "BI-1", "X"), etag);
        var fromOtherTenant = await env.AdminB.GetAsync(url, Ct);

        Assert.Equal("ORG.WORKER.DOCUMENT_NUMBER_TAKEN", await AuthTests.CodeAsync(duplicate));
        Assert.Equal(HttpStatusCode.Created, sameInOtherTenant.StatusCode);
        var body = await updated.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(("Ana Silva", "Soldadora"), (body.GetProperty("fullName").GetString(), body.GetProperty("jobTitle").GetString()));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, fromOtherTenant.StatusCode);
    }

    [Fact]
    public async Task Dados_pessoais_obrigatorios_e_numero_de_colaborador_unico_na_empresa()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000041");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra", "5000000042");

        var created = await env.AdminA.PostAsJsonAsync("/api/v1/workers", new
        {
            companyId = company,
            fullName = "Maria João",
            documentNumber = "bi-77",
            gender = "female",
            birthDate = "1988-03-02",
            address = "Bairro Prenda, Maianga, Luanda",
            phone = "+244 923 111 222",
            email = "Maria@Empresa.AO",
            employeeNumber = "em-01",
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var worker = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Female", worker.GetProperty("gender").GetString());
        Assert.Equal("1988-03-02", worker.GetProperty("birthDate").GetString());
        Assert.Equal("Bairro Prenda, Maianga, Luanda", worker.GetProperty("address").GetString());
        Assert.Equal("+244 923 111 222", worker.GetProperty("phone").GetString());
        Assert.Equal("maria@empresa.ao", worker.GetProperty("email").GetString());
        Assert.Equal("EM-01", worker.GetProperty("employeeNumber").GetString());
        Assert.Equal(JsonValueKind.Null, worker.GetProperty("jobTitle").ValueKind);

        // Sem BI, género, data de nascimento e morada: 400 com o erro de cada campo.
        var missing = await env.AdminA.PostAsJsonAsync("/api/v1/workers", new { companyId = company, fullName = "Sem Dados" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var errors = (await missing.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
        foreach (var field in new[] { "DocumentNumber", "Gender", "BirthDate", "Address" })
        {
            Assert.True(errors.TryGetProperty(field, out var pascal) || errors.TryGetProperty(char.ToLowerInvariant(field[0]) + field[1..], out pascal), field);
        }

        var tooYoung = await env.AdminA.PostAsJsonAsync("/api/v1/workers", new
        {
            companyId = company, fullName = "Menor", documentNumber = "BI-78", gender = "Male",
            birthDate = DateTime.UtcNow.Date.AddYears(-13).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            address = "Luanda",
        }, Ct);
        Assert.Equal("ORG.WORKER.BIRTH_DATE_INVALID", await AuthTests.CodeAsync(tooYoung));

        // O número de colaborador repete-se noutra empresa, nunca na mesma.
        var sameNumber = await env.AdminA.PostAsJsonAsync("/api/v1/workers", new
        {
            companyId = company, fullName = "Outro", documentNumber = "BI-79", gender = "Male", birthDate = "1990-01-01", address = "Luanda", employeeNumber = "EM-01",
        }, Ct);
        Assert.Equal("ORG.WORKER.EMPLOYEE_NUMBER_TAKEN", await AuthTests.CodeAsync(sameNumber));
        var otherCompany = await env.AdminA.PostAsJsonAsync("/api/v1/workers", new
        {
            companyId = other, fullName = "Outro", documentNumber = "BI-80", gender = "Male", birthDate = "1990-01-01", address = "Luanda", employeeNumber = "EM-01",
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, otherCompany.StatusCode);

        // A pesquisa encontra pelo número de colaborador.
        var found = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/workers?companyId={company}&q=em-01", Ct);
        Assert.Equal(1, found.GetProperty("totalCount").GetInt32());
        Assert.Equal("Female", found.GetProperty("items")[0].GetProperty("gender").GetString());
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
        client.PostAsJsonAsync("/api/v1/workers", TwoTenants.WorkerBody(companyId, fullName, documentNumber), Ct);

    private static Task<HttpResponseMessage> PutLimitAsync(HttpClient client, Guid companyId, int? maxWorkers) =>
        client.PutAsJsonAsync($"/api/v1/companies/{companyId}/worker-limit", new { maxWorkers }, Ct);

    private static async Task<HttpResponseMessage> PatchAsync(HttpClient client, string url, object body, string etag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body) };
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
        return await client.SendAsync(request, Ct);
    }
}
