using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

/// <summary>
/// Corpo clínico: o administrador regista médicos, enfermeiros e técnicos com a cédula profissional; todo o corpo
/// clínico pede, marca e realiza exames; só o médico emite a aptidão. Nada passa entre organizações.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ClinicalStaffTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Administrador_regista_o_medico_que_pede_marca_e_realiza_exames()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        (await env.AdminA.PostAsync("/api/v1/clinical/exam-types/defaults", null, Ct)).EnsureSuccessStatusCode();
        var type = (await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exam-types?pageSize=100", Ct)).GetProperty("items")[0].GetProperty("id").GetGuid();
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa Cliente", "5000000031");
        var worker = await TwoTenants.CreateWorkerAsync(env.AdminA, company, "Ana Trabalhadora", "BI-31");

        // Registo: cédula normalizada, papel clínico em toda a organização, email de boas-vindas.
        var registered = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/staff", Doctor("nova.medica@a.test", " oma-1234 "), Ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var doctorDto = await registered.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var doctorId = doctorDto.GetProperty("userId").GetGuid();
        Assert.Equal("OMA-1234", doctorDto.GetProperty("licenseNumber").GetString());
        Assert.Equal("OCCUPATIONAL_DOCTOR", doctorDto.GetProperty("role").GetString());
        Assert.Equal("Medicina do Trabalho", doctorDto.GetProperty("specialty").GetString());
        Assert.True(doctorDto.GetProperty("registered").GetBoolean());
        Assert.Contains(env.Factory.Welcome.Users, u => u.To == "nova.medica@a.test");

        Assert.Equal("CLINICAL.STAFF.LICENSE_TAKEN", await AuthTests.CodeAsync(await env.AdminA.PostAsJsonAsync("/api/v1/clinical/staff", Doctor("outro@a.test", "OMA-1234"), Ct)));
        Assert.Equal(HttpStatusCode.BadRequest, (await env.AdminA.PostAsJsonAsync("/api/v1/clinical/staff", Doctor("rh-falso@a.test", "OMA-9", role: "HR_MANAGER"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await env.AdminA.PostAsJsonAsync("/api/v1/clinical/staff", Doctor("sem-cedula@a.test", " "), Ct)).StatusCode);

        // O médico pede, marca, regista o resultado e conclui.
        var doctor = await env.Factory.LoginAsync("nova.medica@a.test", ApiFactory.MemberPassword);
        var exam = await RequestAsync(doctor, worker, type);
        (await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{exam.Id}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddHours(2) }, Ct)).EnsureSuccessStatusCode();
        (await doctor.PutAsJsonAsync($"/api/v1/clinical/exams/{exam.Id}/items/{exam.ItemId}/result", new { outcome = "Normal", result = "Sem alterações" }, Ct)).EnsureSuccessStatusCode();
        (await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{exam.Id}/complete", new
        {
            aptitude = "Fit",
            validUntil = DateTime.UtcNow.Date.AddYears(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        }, Ct)).EnsureSuccessStatusCode();

        // Técnico de laboratório adicionado em Membros: aparece sem cédula até o administrador a registar.
        await TwoTenants.AddMemberAsync(env.AdminA, "lab@a.test", ["LABORATORY_TECHNICIAN"]);
        var unregistered = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/staff?registered=false", Ct);
        var lab = Assert.Single(unregistered.GetProperty("items").EnumerateArray());
        var labId = lab.GetProperty("userId").GetGuid();
        Assert.Equal("LABORATORY_TECHNICIAN", lab.GetProperty("role").GetString());
        var updated = await env.AdminA.PutAsJsonAsync($"/api/v1/clinical/staff/{labId}", new { licenseNumber = "TDT-77", specialty = "Análises Clínicas", phone = "+244 923 111 222" }, Ct);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.True((await updated.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("registered").GetBoolean());
        Assert.Equal("CLINICAL.STAFF.LICENSE_TAKEN", await AuthTests.CodeAsync(await env.AdminA.PutAsJsonAsync($"/api/v1/clinical/staff/{labId}", new { licenseNumber = "oma-1234" }, Ct)));
        Assert.Equal("CLINICAL.STAFF.PHONE_INVALID", await AuthTests.CodeAsync(await env.AdminA.PutAsJsonAsync($"/api/v1/clinical/staff/{labId}", new { licenseNumber = "TDT-77", phone = "liga-me" }, Ct)));

        // Todo o corpo clínico pede e marca; só o médico emite a aptidão.
        var labClient = await env.Factory.LoginAsync("lab@a.test", ApiFactory.MemberPassword);
        var labExam = await RequestAsync(labClient, worker, type);
        (await labClient.PostAsJsonAsync($"/api/v1/clinical/exams/{labExam.Id}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddDays(1) }, Ct)).EnsureSuccessStatusCode();
        (await labClient.PutAsJsonAsync($"/api/v1/clinical/exams/{labExam.Id}/items/{labExam.ItemId}/result", new { outcome = "Normal", result = "Normal" }, Ct)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await labClient.PostAsJsonAsync($"/api/v1/clinical/exams/{labExam.Id}/complete", new { aptitude = "Fit" }, Ct)).StatusCode);

        // A lista conta os exames concluídos por cada um.
        var all = await doctor.GetFromJsonAsync<JsonElement>("/api/v1/clinical/staff?sort=-examsCompleted", Ct);
        Assert.Equal(2, all.GetProperty("totalCount").GetInt32());
        var first = all.GetProperty("items")[0];
        Assert.Equal(doctorId, first.GetProperty("userId").GetGuid());
        Assert.Equal(1, first.GetProperty("examsCompleted").GetInt32());
        Assert.Equal(1, (await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/staff?q=tdt-77", Ct)).GetProperty("totalCount").GetInt32());
        var one = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/staff/{labId}", Ct);
        Assert.Equal("TDT-77", one.GetProperty("licenseNumber").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await env.AdminB.GetAsync($"/api/v1/clinical/staff/{labId}", Ct)).StatusCode);

        // Só o administrador regista; o RH nem vê; outra organização não vê nem altera.
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PostAsJsonAsync("/api/v1/clinical/staff", Doctor("x@a.test", "OMA-5"), Ct)).StatusCode);
        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [company]);
        var hr = await env.Factory.LoginAsync("rh@a.test", ApiFactory.MemberPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await hr.GetAsync("/api/v1/clinical/staff", Ct)).StatusCode);
        Assert.Equal(0, (await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/clinical/staff", Ct)).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await env.AdminB.PutAsJsonAsync($"/api/v1/clinical/staff/{doctorId}", new { licenseNumber = "OMA-1" }, Ct)).StatusCode);
        Assert.Equal("CLINICAL.STAFF.NOT_FOUND", await AuthTests.CodeAsync(await env.AdminA.PutAsJsonAsync($"/api/v1/clinical/staff/{Guid.NewGuid()}", new { licenseNumber = "OMA-1" }, Ct)));
    }

    private static object Doctor(string email, string license, string role = "OCCUPATIONAL_DOCTOR") => new
    {
        email,
        displayName = "Dra. Nova Médica",
        initialPassword = ApiFactory.MemberPassword,
        role,
        licenseNumber = license,
        specialty = "Medicina do Trabalho",
        phone = "+244 923 000 000",
    };

    private static async Task<(Guid Id, Guid ItemId)> RequestAsync(HttpClient client, Guid worker, Guid type)
    {
        var response = await client.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", examTypeIds = new[] { type } }, Ct);
        response.EnsureSuccessStatusCode();
        var exam = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (exam.GetProperty("id").GetGuid(), exam.GetProperty("items")[0].GetProperty("id").GetGuid());
    }
}
