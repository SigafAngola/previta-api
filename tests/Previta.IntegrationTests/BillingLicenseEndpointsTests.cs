using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Previta.Domain.Billing;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class BillingLicenseEndpointsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Admin_activa_todas_as_empresas_sem_licenca_numa_operacao_auditada()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        var tenantId = await factory.RegisterOrganizationAsync("Organização Lote", "admin@lote.test");
        var admin = await factory.LoginAsync("admin@lote.test", ApiFactory.MemberPassword, tenantId);
        var firstCompany = await CreateUnlicensedCompanyAsync(admin, "Empresa Lote 1", "5417000011");
        var secondCompany = await CreateUnlicensedCompanyAsync(admin, "Empresa Lote 2", "5417000012");
        var today = AngolaToday();

        var response = await admin.PostAsJsonAsync(
            "/api/v1/billing/companies/activate-all-without-proof",
            new
            {
                validFrom = today,
                validUntil = today.AddDays(7),
                reason = "Activação inicial autorizada sem comprovativo.",
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(2, result.GetProperty("activatedCount").GetInt32());
        Assert.Equal(0, result.GetProperty("alreadyLicensedCount").GetInt32());
        Assert.Equal(
            new[] { firstCompany, secondCompany }.Order(),
            result.GetProperty("activatedCompanyIds").EnumerateArray().Select(id => id.GetGuid()).Order());
        foreach (var companyId in new[] { firstCompany, secondCompany })
        {
            var company = await admin.GetFromJsonAsync<JsonElement>(
                $"/api/v1/companies/{companyId}",
                TestContext.Current.CancellationToken);
            Assert.Equal("Active", company.GetProperty("status").GetString());
            var licenses = await admin.GetFromJsonAsync<JsonElement>(
                $"/api/v1/billing/companies/{companyId}/licenses",
                TestContext.Current.CancellationToken);
            Assert.False(licenses.GetProperty("items")[0].GetProperty("hasProof").GetBoolean());
        }
    }

    [Fact]
    public async Task Admin_activa_empresa_sem_comprovativo_com_excepcao_auditada()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();
        var tenantId = await factory.RegisterOrganizationAsync("Organização Excepção", "admin@excepcao.test");
        var admin = await factory.LoginAsync("admin@excepcao.test", ApiFactory.MemberPassword, tenantId);
        var companyResponse = await admin.PostAsync("/api/v1/companies", Companies.Form("Empresa Excepção", "5417000001"),
            TestContext.Current.CancellationToken);
        companyResponse.EnsureSuccessStatusCode();
        var company = await companyResponse.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var companyId = company.GetProperty("id").GetGuid();
        var today = AngolaToday();

        var activated = await admin.PostAsJsonAsync(
            $"/api/v1/billing/companies/{companyId}/licenses/activate-without-proof",
            new
            {
                validFrom = today,
                validUntil = today.AddDays(7),
                reason = "Activação inicial autorizada sem comprovativo.",
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, activated.StatusCode);
        var license = await activated.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.False(license.GetProperty("hasProof").GetBoolean());
        Assert.Equal("Activação inicial autorizada sem comprovativo.", license.GetProperty("proofExceptionReason").GetString());
        await using (var db = factory.CreateAdminDbContext())
        {
            var auditReason = await db.Database.SqlQuery<string>(
                    $"SELECT reason AS \"Value\" FROM audit.events WHERE action = 'billing.license_activate_without_proof' AND resource_id = {license.GetProperty("id").GetGuid()}")
                .SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Activação inicial autorizada sem comprovativo.", auditReason);
        }

        var activeCompany = await admin.GetFromJsonAsync<JsonElement>(
            $"/api/v1/companies/{companyId}",
            TestContext.Current.CancellationToken);
        Assert.Equal("Active", activeCompany.GetProperty("status").GetString());

        var proof = await admin.GetAsync(
            $"/api/v1/billing/companies/{companyId}/licenses/{license.GetProperty("id").GetGuid()}/proof",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, proof.StatusCode);
        Assert.Equal("BILLING.PROOF.NOT_AVAILABLE", await AuthTests.CodeAsync(proof));
    }

    [Fact]
    public async Task Admin_submete_comprovativos_aprova_licencas_e_activa_empresa()
    {
        var storagePath = Path.Combine(Path.GetTempPath(), "previta-test-proofs", Guid.CreateVersion7().ToString("N"));
        try
        {
            await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
            factory.Settings["Billing:ProofStoragePath"] = storagePath;
            await factory.MigrateAsync();

            var tenantId = await factory.RegisterOrganizationAsync("Organização Licenciada", "admin@licenca.test", activateForOperations: false);
            var admin = await factory.LoginAsync("admin@licenca.test", ApiFactory.MemberPassword, tenantId);
            var organizationUpload = await UploadProofAsync(admin, "/api/v1/billing/organization/licenses");
            var organizationLicenseId = organizationUpload.GetProperty("body").GetProperty("id").GetGuid();
            var organizationLicenseUrl = $"/api/v1/billing/organization/licenses/{organizationLicenseId}";
            var organizationRead = await admin.GetAsync(organizationLicenseUrl, TestContext.Current.CancellationToken);
            var organizationProof = await admin.GetAsync($"{organizationLicenseUrl}/proof", TestContext.Current.CancellationToken);

            Assert.Equal((int)HttpStatusCode.Created, organizationUpload.GetProperty("status").GetInt32());
            Assert.Equal("Pending", organizationUpload.GetProperty("body").GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.OK, organizationRead.StatusCode);
            Assert.Equal("application/pdf", organizationProof.Content.Headers.ContentType!.MediaType);
            Assert.Equal("%PDF-1.7\npayment evidence", await organizationProof.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

            var organizationApproved = await ApproveAsync(admin, organizationLicenseUrl, organizationRead.Headers.ETag!.Tag!);
            Assert.Equal(HttpStatusCode.OK, organizationApproved.StatusCode);
            Assert.Equal("Active", (await organizationApproved.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("status").GetString());

            var secondOrganizationUpload = await UploadProofAsync(admin, "/api/v1/billing/organization/licenses");
            var secondOrganizationLicenseId = secondOrganizationUpload.GetProperty("body").GetProperty("id").GetGuid();
            var secondOrganizationLicenseUrl = $"/api/v1/billing/organization/licenses/{secondOrganizationLicenseId}";
            var secondOrganizationRead = await admin.GetAsync(secondOrganizationLicenseUrl, TestContext.Current.CancellationToken);
            var secondOrganizationApproved = await ApproveAsync(admin, secondOrganizationLicenseUrl, secondOrganizationRead.Headers.ETag!.Tag!);
            Assert.Equal(HttpStatusCode.OK, secondOrganizationApproved.StatusCode);

            var licensesPage = await admin.GetFromJsonAsync<JsonElement>(
                "/api/v1/billing/organization/licenses?pageSize=1&page=2&sort=submittedAt",
                TestContext.Current.CancellationToken);
            Assert.Equal(2, licensesPage.GetProperty("totalCount").GetInt64());
            Assert.Equal(1, licensesPage.GetProperty("items").GetArrayLength());
            Assert.False(licensesPage.GetProperty("hasNextPage").GetBoolean());
            var activeLicenses = await admin.GetFromJsonAsync<JsonElement>(
                "/api/v1/billing/organization/licenses?status=active",
                TestContext.Current.CancellationToken);
            Assert.Equal(1, activeLicenses.GetProperty("totalCount").GetInt64());

            var companyResponse = await admin.PostAsync("/api/v1/companies", Companies.Form("Empresa Licenciada", "5417000000"), TestContext.Current.CancellationToken);
            companyResponse.EnsureSuccessStatusCode();
            var companyUrl = companyResponse.Headers.Location!.OriginalString;
            var company = await companyResponse.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            var companyId = company.GetProperty("id").GetGuid();
            Assert.Equal("Inactive", company.GetProperty("status").GetString());
            var activationWithoutLicense = await admin.PostAsync($"{companyUrl}/activate", null, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, activationWithoutLicense.StatusCode);
            Assert.Equal("BILLING.LICENSE.ACTIVE_REQUIRED", (await activationWithoutLicense.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("code").GetString());

            var companyLicenseUrl = $"/api/v1/billing/companies/{companyId}/licenses";
            var companyUpload = await UploadProofAsync(admin, companyLicenseUrl);
            var companyLicenseId = companyUpload.GetProperty("body").GetProperty("id").GetGuid();
            var companyLicenseItemUrl = $"{companyLicenseUrl}/{companyLicenseId}";
            var companyRead = await admin.GetAsync(companyLicenseItemUrl, TestContext.Current.CancellationToken);
            var companyApproved = await ApproveAsync(admin, companyLicenseItemUrl, companyRead.Headers.ETag!.Tag!);
            var reactivatedCompany = await admin.GetFromJsonAsync<JsonElement>(companyUrl, TestContext.Current.CancellationToken);

            Assert.Equal("Active", (await companyApproved.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("status").GetString());
            Assert.Equal("Active", reactivatedCompany.GetProperty("status").GetString());
        }
        finally
        {
            if (Directory.Exists(storagePath))
            {
                Directory.Delete(storagePath, recursive: true);
            }
        }
    }

    private static async Task<JsonElement> UploadProofAsync(HttpClient client, string path)
    {
        var contents = Encoding.UTF8.GetBytes("%PDF-1.7\npayment evidence");
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(contents);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "proof", "receipt.pdf");
        var response = await client.PostAsync(path, form, TestContext.Current.CancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {responseBody}");
        using var document = JsonDocument.Parse(responseBody);
        var body = document.RootElement.Clone();
        return JsonSerializer.SerializeToElement(new { status = (int)response.StatusCode, body });
    }

    private static async Task<HttpResponseMessage> ApproveAsync(HttpClient client, string path, string etag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{path}/approve")
        {
            Content = JsonContent.Create(new
            {
                validFrom = AngolaToday(),
                validUntil = AngolaToday().AddYears(1),
            }),
        };
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static DateOnly AngolaToday() =>
        LicenseCalendar.Today(DateTimeOffset.UtcNow);

    private static async Task<Guid> CreateUnlicensedCompanyAsync(HttpClient client, string name, string taxNumber)
    {
        var response = await client.PostAsync(
            "/api/v1/companies",
            Companies.Form(name, taxNumber),
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken))
            .GetProperty("id")
            .GetGuid();
    }
}
