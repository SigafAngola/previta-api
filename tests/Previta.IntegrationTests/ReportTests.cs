using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Previta.IntegrationTests;

/// <summary>
/// O que a clínica faz aos trabalhadores aparece nas estatísticas e nos relatórios do RH da empresa cliente
/// (só as suas empresas) e da clínica (todas). Os relatórios nunca levam dados clínicos.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ReportTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string InDays(int days) => DateTime.UtcNow.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Rh_ve_estatisticas_e_exporta_relatorios_so_das_suas_empresas()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        (await env.AdminA.PostAsync("/api/v1/clinical/exam-types/defaults", null, Ct)).EnsureSuccessStatusCode();
        var catalog = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exam-types?pageSize=100", Ct);
        var type = catalog.GetProperty("items")[0].GetProperty("id").GetGuid();

        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa do RH", "5000000011");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra Empresa", "5000000012");
        var examined = await TwoTenants.CreateWorkerAsync(env.AdminA, mine, "Ana Examinada", "BI-11");
        await TwoTenants.CreateWorkerAsync(env.AdminA, mine, "Bruno Sem Exame", "BI-12");
        var elsewhere = await TwoTenants.CreateWorkerAsync(env.AdminA, other, "Carla Doutra Empresa", "BI-13");

        await TwoTenants.AddMemberAsync(env.AdminA, "medico@a.test", ["OCCUPATIONAL_DOCTOR"]);
        var doctor = await env.Factory.LoginAsync("medico@a.test", ApiFactory.MemberPassword);
        var exam = await (await doctor.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = examined, kind = "Periodic", examTypeIds = new[] { type } }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        var examId = exam.GetProperty("id").GetGuid();
        var itemId = exam.GetProperty("items")[0].GetProperty("id").GetGuid();
        await doctor.PutAsJsonAsync($"/api/v1/clinical/exams/{examId}/items/{itemId}/result", new { outcome = "Altered", result = "Resultado secreto" }, Ct);
        (await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/complete", new
        {
            aptitude = "FitWithRestrictions",
            clinicalNotes = "Nota clinica confidencial",
            restrictions = "Sem trabalho em altura",
            validUntil = InDays(10),
        }, Ct)).EnsureSuccessStatusCode();
        (await doctor.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = elsewhere, kind = "Admission", examTypeIds = new[] { type } }, Ct)).EnsureSuccessStatusCode();

        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [mine]);
        var hr = await env.Factory.LoginAsync("rh@a.test", ApiFactory.MemberPassword);
        await TwoTenants.AddMemberAsync(env.AdminA, "colaborador@a.test", ["EMPLOYEE"], [mine]);
        var employee = await env.Factory.LoginAsync("colaborador@a.test", ApiFactory.MemberPassword);

        // Estatísticas: o RH conta só a sua empresa, a clínica conta tudo.
        var hrClinical = (await hr.GetFromJsonAsync<JsonElement>("/api/v1/statistics/overview", Ct)).GetProperty("clinical");
        var surveillance = hrClinical.GetProperty("surveillance");
        Assert.Equal(2, surveillance.GetProperty("activeWorkers").GetInt32());
        Assert.Equal(1, surveillance.GetProperty("expiring").GetInt32());
        Assert.Equal(1, surveillance.GetProperty("neverExamined").GetInt32());
        Assert.Equal(1, hrClinical.GetProperty("aptitude").GetProperty("fitWithRestrictions").GetInt32());
        Assert.Equal(1, surveillance.GetProperty("approved").GetInt32());
        Assert.Equal(0, surveillance.GetProperty("failed").GetInt32());
        Assert.Equal(50, surveillance.GetProperty("compliancePercent").GetInt32());
        Assert.Equal(0, hrClinical.GetProperty("exams").GetProperty("requested").GetInt32());
        Assert.Equal(1, hrClinical.GetProperty("completed").EnumerateArray().Sum(m => m.GetProperty("count").GetInt32()));
        Assert.Single(hrClinical.GetProperty("byCompany").EnumerateArray());

        var adminClinical = (await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/statistics/overview", Ct)).GetProperty("clinical");
        Assert.Equal(3, adminClinical.GetProperty("surveillance").GetProperty("activeWorkers").GetInt32());
        Assert.Equal(1, adminClinical.GetProperty("exams").GetProperty("requested").GetInt32());
        Assert.Equal(2, adminClinical.GetProperty("byCompany").GetArrayLength());

        // Exames vencidos e a vencer: um trabalhador activo por linha, só das empresas do RH.
        var all = await hr.GetFromJsonAsync<JsonElement>("/api/v1/clinical/surveillance", Ct);
        Assert.Equal(2, all.GetProperty("totalCount").GetInt32());
        Assert.Equal("Bruno Sem Exame", all.GetProperty("items")[0].GetProperty("workerName").GetString());
        var expiring = (await hr.GetFromJsonAsync<JsonElement>("/api/v1/clinical/surveillance?status=Expiring", Ct)).GetProperty("items");
        var ana = Assert.Single(expiring.EnumerateArray());
        Assert.Equal("Ana Examinada", ana.GetProperty("workerName").GetString());
        Assert.Equal(10, ana.GetProperty("daysToExpiry").GetInt32());
        Assert.Equal("Approved", ana.GetProperty("outcome").GetString());
        Assert.True(ana.GetProperty("compliant").GetBoolean());
        Assert.Equal("Sem trabalho em altura", ana.GetProperty("restrictions").GetString());
        var missing = (await hr.GetFromJsonAsync<JsonElement>("/api/v1/clinical/surveillance?status=NonCompliant", Ct)).GetProperty("items");
        var bruno = Assert.Single(missing.EnumerateArray());
        Assert.Equal("NeverExamined", bruno.GetProperty("status").GetString());
        Assert.False(bruno.GetProperty("compliant").GetBoolean());
        Assert.Equal(0, (await hr.GetFromJsonAsync<JsonElement>("/api/v1/clinical/surveillance?outcome=Failed", Ct)).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await hr.GetAsync($"/api/v1/clinical/surveillance?companyId={other}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await hr.GetAsync("/api/v1/clinical/surveillance?status=Talvez", Ct)).StatusCode);
        var carla = Assert.Single((await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/surveillance?companyId={other}", Ct)).GetProperty("items").EnumerateArray());
        Assert.True(carla.GetProperty("hasPendingRequest").GetBoolean());
        Assert.Equal(0, (await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/clinical/surveillance", Ct)).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync("/api/v1/clinical/surveillance", Ct)).StatusCode);

        // Relatório de exames: só a empresa do RH e nunca dados clínicos.
        var exams = await hr.GetAsync("/api/v1/reports/exams", Ct);
        Assert.Equal(HttpStatusCode.OK, exams.StatusCode);
        Assert.Equal("text/csv", exams.Content.Headers.ContentType!.MediaType);
        var examsBytes = await exams.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal(Encoding.UTF8.GetPreamble(), examsBytes[..3]);
        var examsCsv = Encoding.UTF8.GetString(examsBytes[3..]);
        Assert.StartsWith("Empresa;NIF;Trabalhador;", examsCsv, StringComparison.Ordinal);
        Assert.Contains("Ana Examinada", examsCsv, StringComparison.Ordinal);
        Assert.Contains("Apto com restrições;Sem trabalho em altura", examsCsv, StringComparison.Ordinal);
        Assert.DoesNotContain("Carla Doutra Empresa", examsCsv, StringComparison.Ordinal);
        Assert.DoesNotContain("confidencial", examsCsv, StringComparison.Ordinal);
        Assert.DoesNotContain("secreto", examsCsv, StringComparison.Ordinal);

        // Mapa de aptidão para a IGT: um trabalhador activo por linha.
        var map = Encoding.UTF8.GetString(await hr.GetByteArrayAsync("/api/v1/reports/aptitude-map", Ct)).TrimStart('﻿');
        var lines = map.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Contains(lines, l => l.Contains("Ana Examinada", StringComparison.Ordinal) && l.Contains("A vencer", StringComparison.Ordinal) && l.Contains("Aprovado", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("Bruno Sem Exame", StringComparison.Ordinal) && l.Contains("Sem exame", StringComparison.Ordinal));

        var adminMap = await env.AdminA.GetStringAsync($"/api/v1/reports/aptitude-map?companyId={other}", Ct);
        Assert.Contains("Carla Doutra Empresa", adminMap, StringComparison.Ordinal);
        Assert.DoesNotContain("Ana Examinada", adminMap, StringComparison.Ordinal);

        // Empresa fora do âmbito, período invertido, sem permissão e outra organização.
        Assert.Equal(HttpStatusCode.NotFound, (await hr.GetAsync($"/api/v1/reports/aptitude-map?companyId={other}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await hr.GetAsync($"/api/v1/reports/exams?companyId={other}", Ct)).StatusCode);
        Assert.Equal("REPORTS.PERIOD_INVALID", await AuthTests.CodeAsync(await hr.GetAsync($"/api/v1/reports/exams?from={InDays(1)}&to={InDays(0)}", Ct)));
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync("/api/v1/reports/exams", Ct)).StatusCode);
        var adminB = await env.AdminB.GetStringAsync("/api/v1/reports/aptitude-map", Ct);
        Assert.DoesNotContain("Ana Examinada", adminB, StringComparison.Ordinal);

        await using var db = env.Factory.CreateAdminDbContext();
        var audited = await db.Database
            .SqlQuery<string>($"SELECT action AS \"Value\" FROM audit.events WHERE action LIKE 'reports.%'")
            .ToListAsync(Ct);
        Assert.Contains("reports.exams_export", audited);
        Assert.Contains("reports.aptitude_map_export", audited);
    }
}
