using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Previta.IntegrationTests;

/// <summary>
/// Envio de relatórios por email em vez de os descarregar: para o próprio, para o email da empresa (o cliente) ou
/// para emails indicados. Mesmo âmbito e conteúdo da exportação; cada envio fica auditado com os destinatários.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ReportEmailTests(PostgresFixture postgres)
{
    private const string Url = "/api/v1/reports/send";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Envia_para_o_proprio_para_a_empresa_e_para_emails_indicados()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa Cliente", "5000000021");
        await TwoTenants.CreateWorkerAsync(env.AdminA, company, "Ana Trabalhadora", "BI-21");

        var me = await env.AdminA.PostAsJsonAsync(Url, new { report = "AptitudeMap", recipient = "Me" }, Ct);
        var toCompany = await env.AdminA.PostAsJsonAsync(Url, new { report = "Exams", companyId = company, recipient = "Company", message = "Segue o relatório do mês." }, Ct);
        var custom = await env.AdminA.PostAsJsonAsync(Url, new { report = "AptitudeMap", recipient = "Custom", emails = new[] { "igt@inspeccao.test", "IGT@inspeccao.test", "rh@cliente.test" } }, Ct);

        Assert.Equal(HttpStatusCode.Accepted, me.StatusCode);
        Assert.Equal(["admin@a.test"], await SentToAsync(me));
        Assert.Equal(["rh@empresa.test"], await SentToAsync(toCompany));
        Assert.Equal(["igt@inspeccao.test", "rh@cliente.test"], await SentToAsync(custom));

        var sent = env.Factory.Reports.Sent;
        Assert.Equal(4, sent.Count);
        var mine = sent.Single(e => e.To == "admin@a.test");
        Assert.Equal("Mapa de aptidão (IGT)", mine.ReportTitle);
        Assert.Equal("Tenant A", mine.OrganizationName);
        Assert.StartsWith("mapa-de-aptidao-", mine.Attachment.FileName, StringComparison.Ordinal);
        Assert.Contains("Ana Trabalhadora", Encoding.UTF8.GetString(mine.Attachment.Content), StringComparison.Ordinal);
        var client = sent.Single(e => e.To == "rh@empresa.test");
        Assert.Equal("Empresa Cliente", client.CompanyName);
        Assert.Equal("Segue o relatório do mês.", client.Message);

        await using var db = env.Factory.CreateAdminDbContext();
        var audited = await db.Database
            .SqlQuery<string>($"SELECT reason AS \"Value\" FROM audit.events WHERE action = 'reports.send'")
            .ToListAsync(Ct);
        Assert.Equal(3, audited.Count);
        Assert.Contains(audited, r => r.Contains("igt@inspeccao.test, rh@cliente.test", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Recusa_destinatarios_invalidos_e_empresas_fora_do_ambito()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa do RH", "5000000031");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra Empresa", "5000000032");
        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [mine]);
        var hr = await env.Factory.LoginAsync("rh@a.test", ApiFactory.MemberPassword);

        var companyWithoutId = await hr.PostAsJsonAsync(Url, new { report = "AptitudeMap", recipient = "Company" }, Ct);
        var noEmails = await hr.PostAsJsonAsync(Url, new { report = "AptitudeMap", recipient = "Custom", emails = Array.Empty<string>() }, Ct);
        var tooMany = await hr.PostAsJsonAsync(Url, new { report = "AptitudeMap", recipient = "Custom", emails = Enumerable.Range(1, 6).Select(i => $"x{i}@a.test") }, Ct);
        var invalid = await hr.PostAsJsonAsync(Url, new { report = "AptitudeMap", recipient = "Custom", emails = new[] { "nao-e-email" } }, Ct);
        var outside = await hr.PostAsJsonAsync(Url, new { report = "Exams", companyId = other, recipient = "Me" }, Ct);
        var foreign = await env.AdminB.PostAsJsonAsync(Url, new { report = "Exams", companyId = mine, recipient = "Company" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, companyWithoutId.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noEmails.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal("REPORTS.EMAIL_INVALID", await AuthTests.CodeAsync(invalid));
        Assert.Equal(HttpStatusCode.NotFound, outside.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Empty(env.Factory.Reports.Sent);
    }

    private static async Task<string[]> SentToAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return [.. body.GetProperty("sentTo").EnumerateArray().Select(e => e.GetString()!)];
    }
}
