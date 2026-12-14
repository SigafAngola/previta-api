using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

/// <summary>Endpoints de gestão consumidos pelo frontend: organização, membros, empresas e password.</summary>
[Collection(PostgresTestGroup.Name)]
public sealed class AdministrationEndpointsTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_renomeia_a_organizacao_com_If_Match()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword);
        const string url = "/api/v1/organization";
        var fetched = await admin.GetAsync(url, Ct);
        var etag = fetched.Headers.ETag!.Tag;

        var renamed = await PatchAsync(admin, url, new { name = "Clínica Alfa" }, etag);
        var stale = await PatchAsync(admin, url, new { name = "Outro nome" }, etag);
        var unreadable = await PatchAsync(admin, url, new { name = "Outro nome" }, "\"abc\"");
        var me = await admin.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);

        Assert.Equal("Alfa", (await fetched.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.NotEqual(etag, renamed.Headers.ETag!.Tag);
        Assert.Equal("Clínica Alfa", (await renamed.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("CONCURRENCY.VERSION_MISMATCH", (await stale.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, unreadable.StatusCode);
        Assert.Equal("Clínica Alfa", me.GetProperty("memberships")[0].GetProperty("tenantName").GetString());
    }

    [Fact]
    public async Task Gestor_e_utilizador_leem_mas_nao_renomeiam_a_organizacao()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword);
        var company = await TwoTenants.CreateCompanyAsync(admin, "Empresa", "5417000000");
        await TwoTenants.AddMemberAsync(admin, "gestor@alfa.test", ["COMPANY_ADMIN"], [company]);
        await TwoTenants.AddMemberAsync(admin, "user@alfa.test", ["OCCUPATIONAL_TECHNICIAN"]);

        foreach (var email in new[] { "gestor@alfa.test", "user@alfa.test" })
        {
            var client = await factory.LoginAsync(email, ApiFactory.MemberPassword);
            var read = await client.GetAsync("/api/v1/organization", Ct);
            var rename = await PatchAsync(client, "/api/v1/organization", new { name = "Tomada" }, null);

            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, rename.StatusCode);
        }
    }

    [Fact]
    public async Task Admin_altera_o_papel_e_revoga_membro()
    {
        await using var factory = await CreateFactoryAsync();
        var tenant = await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword, tenant);
        var company = await TwoTenants.CreateCompanyAsync(admin, "Empresa", "5417000000");
        var memberId = await TwoTenants.AddMemberAsync(admin, "rh@alfa.test", ["OCCUPATIONAL_TECHNICIAN"]);
        var memberClient = await factory.LoginAsync("rh@alfa.test", ApiFactory.MemberPassword, tenant);
        var url = $"/api/v1/members/{memberId}";

        var fetched = await admin.GetAsync(url, Ct);
        var managerWithoutScope = await PatchAsync(admin, url, new { roles = new[] { "COMPANY_ADMIN" } }, null);
        var adminWithScope = await PatchAsync(admin, url, new { roles = new[] { "TENANT_ADMIN" }, companyScope = new[] { company } }, null);
        var twoRoles = await PatchAsync(admin, url, new { roles = new[] { "COMPANY_ADMIN", "OCCUPATIONAL_TECHNICIAN" }, companyScope = new[] { company } }, null);
        var changed = await PatchAsync(admin, url, new { roles = new[] { "COMPANY_ADMIN" }, companyScope = new[] { company } }, fetched.Headers.ETag!.Tag);
        var revoked = await admin.PostAsync($"{url}/revoke", null, Ct);
        var revokedAgain = await admin.PostAsync($"{url}/revoke", null, Ct);
        var afterRevoke = await memberClient.GetAsync("/api/v1/companies", Ct);

        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal("IDENTITY.MEMBERSHIP.MANAGER_SCOPE_REQUIRED", await AuthTests.CodeAsync(managerWithoutScope));
        Assert.Equal("IDENTITY.MEMBERSHIP.ADMIN_SCOPE", await AuthTests.CodeAsync(adminWithScope));
        Assert.Equal("IDENTITY.MEMBERSHIP.SINGLE_ROLE", await AuthTests.CodeAsync(twoRoles));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var changedBody = await changed.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(["COMPANY_ADMIN"], changedBody.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal([company], changedBody.GetProperty("companyScope").EnumerateArray().Select(c => c.GetGuid()));
        Assert.Equal("Revoked", (await revoked.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, revokedAgain.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, afterRevoke.StatusCode);
    }

    [Fact]
    public async Task Ninguem_altera_a_propria_membership()
    {
        await using var factory = await CreateFactoryAsync();
        var tenant = await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword, tenant);
        var me = await admin.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);
        var ownId = me.GetProperty("memberships")[0].GetProperty("membershipId").GetGuid();

        var response = await admin.PostAsync($"/api/v1/members/{ownId}/revoke", null, Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("IDENTITY.MEMBERSHIP.SELF_CHANGE", (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Membro_de_outro_tenant_devolve_404()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var tenantB = await factory.RegisterOrganizationAsync("Beta", "admin@beta.test");
        var adminA = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword);
        var adminB = await factory.LoginAsync("admin@beta.test", ApiFactory.MemberPassword, tenantB);
        var meA = await adminA.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);
        var memberOfA = meA.GetProperty("memberships")[0].GetProperty("membershipId").GetGuid();

        var read = await adminB.GetAsync($"/api/v1/members/{memberOfA}", Ct);
        var revoke = await adminB.PostAsync($"/api/v1/members/{memberOfA}/revoke", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, revoke.StatusCode);
    }

    [Fact]
    public async Task Me_inclui_nome_do_tenant()
    {
        await using var factory = await CreateFactoryAsync();
        var tenant = await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword, tenant);

        var me = await admin.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);

        var membership = Assert.Single(me.GetProperty("memberships").EnumerateArray());
        Assert.Equal(("Alfa", "Active"), (membership.GetProperty("tenantName").GetString(), membership.GetProperty("tenantStatus").GetString()));
        Assert.StartsWith("alfa-", membership.GetProperty("tenantCode").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Empresa_muda_de_nome_desactiva_e_reactiva()
    {
        await using var factory = await CreateFactoryAsync();
        var tenant = await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword, tenant);
        var created = await admin.PostAsync("/api/v1/companies", Companies.Form("Empresa", "5417000000"), Ct);
        var url = created.Headers.Location!.OriginalString;
        var companyId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        // A empresa nasce inactiva; a licença aprovada activa-a.
        await TwoTenants.LicenseTestSupport.ActivateAsync(admin, $"/api/v1/billing/companies/{companyId}/licenses");
        var etag = (await admin.GetAsync(url, Ct)).Headers.ETag!.Tag;

        var renamed = await PatchAsync(admin, url, new { name = "Empresa SA" }, etag);
        var stale = await PatchAsync(admin, url, new { name = "Outra" }, etag);
        var deactivated = await admin.PostAsync($"{url}/deactivate", null, Ct);
        var deactivatedAgain = await admin.PostAsync($"{url}/deactivate", null, Ct);
        var activated = await admin.PostAsync($"{url}/activate", null, Ct);

        Assert.Equal("Empresa SA", (await renamed.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Inactive", (await deactivated.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        Assert.Equal("ORG.COMPANY.ALREADY_INACTIVE", (await deactivatedAgain.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString());
        Assert.Equal("Active", (await activated.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Membro_sem_companies_manage_nao_altera_empresa()
    {
        await using var factory = await CreateFactoryAsync();
        var tenant = await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var admin = await factory.LoginAsync("admin@alfa.test", ApiFactory.MemberPassword, tenant);
        var created = await admin.PostAsync("/api/v1/companies", Companies.Form("Empresa", "5417000000"), Ct);
        await TwoTenants.AddMemberAsync(admin, "user@alfa.test", ["OCCUPATIONAL_TECHNICIAN"]);
        var user = await factory.LoginAsync("user@alfa.test", ApiFactory.MemberPassword, tenant);

        var response = await user.PostAsync($"{created.Headers.Location!.OriginalString}/deactivate", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mudar_password_exige_a_actual_e_termina_as_outras_sessoes()
    {
        await using var factory = await CreateFactoryAsync();
        await factory.RegisterOrganizationAsync("Alfa", "admin@alfa.test");
        var other = await factory.LoginForTokensAsync("admin@alfa.test", ApiFactory.MemberPassword);
        var current = await factory.LoginForTokensAsync("admin@alfa.test", ApiFactory.MemberPassword);
        var client = factory.ClientWithToken(current.GetProperty("accessToken").GetString()!);
        const string newPassword = "Nova-Password-456!";

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "errada-errada-1", newPassword }, Ct);
        var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = ApiFactory.MemberPassword, newPassword }, Ct);
        var otherRefresh = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = other.GetProperty("refreshToken").GetString() }, Ct);
        var currentRefresh = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = current.GetProperty("refreshToken").GetString() }, Ct);
        var oldLogin = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@alfa.test", password = ApiFactory.MemberPassword }, Ct);
        var newLogin = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@alfa.test", password = newPassword }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.True((await wrong.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors").TryGetProperty("CurrentPassword", out _));
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, otherRefresh.StatusCode);
        Assert.Equal(HttpStatusCode.OK, currentRefresh.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    private static async Task<HttpResponseMessage> PatchAsync(HttpClient client, string url, object body, string? etag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body) };
        if (etag is not null)
        {
            request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
        }

        return await client.SendAsync(request, Ct);
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        return factory;
    }
}
