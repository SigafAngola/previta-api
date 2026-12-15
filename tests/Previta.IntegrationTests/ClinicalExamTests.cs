using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Previta.IntegrationTests;

/// <summary>
/// Medicina do trabalho (ADR-025): fluxo do exame de ponta a ponta e os níveis de acesso. A entidade empregadora
/// (ADMIN, MANAGER, USER) vê agenda e aptidão; só a equipa clínica vê resultados e notas; só o médico emite aptidão.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ClinicalExamTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string InDays(int days) => DateTime.UtcNow.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Exame_completo_com_separacao_clinica()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (company, worker, types) = await SetUpAsync(env);
        var doctor = await MemberAsync(env, "medico@a.test", "OCCUPATIONAL_DOCTOR");
        var nurse = await MemberAsync(env, "enfermeiro@a.test", "NURSE");
        var technician = await MemberAsync(env, "tecnico@a.test", "LABORATORY_TECHNICIAN");

        var requested = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Admission", examTypeIds = types.Take(2) }, Ct);
        Assert.Equal(HttpStatusCode.Created, requested.StatusCode);
        var exam = await requested.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var examId = exam.GetProperty("id").GetGuid();
        var items = exam.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        Assert.Equal("Requested", exam.GetProperty("status").GetString());

        var scheduled = await nurse.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddDays(2) }, Ct);
        var tooEarly = await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/complete", new { aptitude = "Fit", validUntil = InDays(365) }, Ct);
        var first = await technician.PutAsJsonAsync($"/api/v1/clinical/exams/{examId}/items/{items[0]}/result", new { outcome = "Normal", result = "Sem alterações" }, Ct);
        var second = await nurse.PutAsJsonAsync($"/api/v1/clinical/exams/{examId}/items/{items[1]}/result", new { outcome = "Altered", result = "Hipoacusia ligeira à esquerda" }, Ct);
        var byTechnician = await technician.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/complete", new { aptitude = "Fit", validUntil = InDays(365) }, Ct);
        var withoutRestrictions = await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/complete", new { aptitude = "FitWithRestrictions", validUntil = InDays(365) }, Ct);
        var completed = await doctor.PostAsJsonAsync(
            $"/api/v1/clinical/exams/{examId}/complete",
            new { aptitude = "FitWithRestrictions", clinicalNotes = "Anamnese sem queixas.", restrictions = "Usar protecção auditiva.", validUntil = InDays(365) },
            Ct);

        Assert.Equal("Scheduled", (await scheduled.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        Assert.Equal("CLINICAL.EXAM.RESULTS_PENDING", await AuthTests.CodeAsync(tooEarly));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        // Só o médico conclui e emite a aptidão.
        Assert.Equal(HttpStatusCode.Forbidden, byTechnician.StatusCode);
        Assert.Equal("CLINICAL.EXAM.RESTRICTIONS_REQUIRED", await AuthTests.CodeAsync(withoutRestrictions));
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);

        // A entidade empregadora vê a aptidão e as restrições, nunca as notas nem os resultados.
        var asAdmin = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams/{examId}", Ct);
        Assert.False(asAdmin.GetProperty("clinicalAccess").GetBoolean());
        Assert.Equal(JsonValueKind.Null, asAdmin.GetProperty("clinicalNotes").ValueKind);
        Assert.All(asAdmin.GetProperty("items").EnumerateArray(), i =>
        {
            Assert.True(i.GetProperty("hasResult").GetBoolean());
            Assert.Equal(JsonValueKind.Null, i.GetProperty("outcome").ValueKind);
            Assert.Equal(JsonValueKind.Null, i.GetProperty("result").ValueKind);
        });
        Assert.Equal("FitWithRestrictions", asAdmin.GetProperty("aptitude").GetString());
        Assert.Equal("Usar protecção auditiva.", asAdmin.GetProperty("restrictions").GetString());
        Assert.Equal("medico@a.test", asAdmin.GetProperty("examinedByName").GetString());

        var asDoctor = await doctor.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams/{examId}", Ct);
        Assert.True(asDoctor.GetProperty("clinicalAccess").GetBoolean());
        Assert.Equal("Anamnese sem queixas.", asDoctor.GetProperty("clinicalNotes").GetString());
        Assert.Contains(asDoctor.GetProperty("items").EnumerateArray(), i => i.GetProperty("outcome").GetString() == "Altered");

        // Concluído não muda mais.
        var afterClose = await nurse.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/cancel", new { reason = "Engano" }, Ct);
        Assert.Equal("CLINICAL.EXAM.CLOSED", await AuthTests.CodeAsync(afterClose));

        // Leitura clínica fica auditada; a do ADMIN não.
        await using var db = env.Factory.CreateAdminDbContext();
        var reads = db.Database.SqlQuery<Guid?>($"SELECT resource_id AS \"Value\" FROM audit.events WHERE action = 'clinical.record_read'").ToList();
        Assert.Equal([examId], reads.Select(r => r!.Value));
        Assert.NotEqual(Guid.Empty, company);
    }

    [Fact]
    public async Task Niveis_de_acesso_por_papel()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (company, worker, types) = await SetUpAsync(env);
        var user = await MemberAsync(env, "consulta@a.test", "OCCUPATIONAL_TECHNICIAN");
        var technician = await MemberAsync(env, "tecnico@a.test", "LABORATORY_TECHNICIAN");
        var request = new { workerId = worker, kind = "Periodic", examTypeIds = types.Take(1) };

        var byUser = await user.PostAsJsonAsync("/api/v1/clinical/exams", request, Ct);
        var byTechnician = await technician.PostAsJsonAsync("/api/v1/clinical/exams", request, Ct);
        var created = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/exams", request, Ct);
        var exam = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var examId = exam.GetProperty("id").GetGuid();
        var itemId = exam.GetProperty("items")[0].GetProperty("id").GetGuid();
        var resultByAdmin = await env.AdminA.PutAsJsonAsync($"/api/v1/clinical/exams/{examId}/items/{itemId}/result", new { outcome = "Normal" }, Ct);
        var catalogByUser = await user.PostAsJsonAsync("/api/v1/clinical/exam-types", new { name = "Novo", category = "Laboratory" }, Ct);
        var readByUser = await user.GetAsync($"/api/v1/clinical/exams/{examId}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, byUser.StatusCode);
        // Todo o corpo clínico pede exames, incluindo o técnico de laboratório; o técnico de SST não.
        Assert.Equal(HttpStatusCode.Created, byTechnician.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, resultByAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, catalogByUser.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readByUser.StatusCode);
        Assert.NotEqual(Guid.Empty, company);
    }

    [Fact]
    public async Task Gestor_so_ve_exames_das_suas_empresas_e_nao_atribui_papeis_clinicos()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (companyA, workerA, types) = await SetUpAsync(env);
        var companyB = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra", "5000000099");
        var workerB = await TwoTenants.CreateWorkerAsync(env.AdminA, companyB, "Carla", "BI-99");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [companyA]);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);

        var outside = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = workerB, kind = "Periodic", examTypeIds = types.Take(1) }, Ct);
        var outsideId = (await outside.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var own = await manager.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = workerA, kind = "Periodic", examTypeIds = types.Take(1) }, Ct);
        var forbiddenWorker = await manager.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = workerB, kind = "Periodic", examTypeIds = types.Take(1) }, Ct);
        var read = await manager.GetAsync($"/api/v1/clinical/exams/{outsideId}", Ct);
        var list = await manager.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams", Ct);
        var grantDoctor = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            email = "medico2@a.test",
            displayName = "Médico",
            initialPassword = ApiFactory.MemberPassword,
            roles = new[] { "OCCUPATIONAL_DOCTOR" },
            companyScope = new[] { companyA },
        }, Ct);

        Assert.Equal(HttpStatusCode.Created, own.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, forbiddenWorker.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.All(list.GetProperty("items").EnumerateArray(), e => Assert.Equal(companyA, e.GetProperty("companyId").GetGuid()));
        Assert.Equal("IDENTITY.MEMBERSHIP.CLINICAL_ROLE_ADMIN_ONLY", await AuthTests.CodeAsync(grantDoctor));
    }

    [Fact]
    public async Task Outra_organizacao_nao_ve_exames_nem_catalogo()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (_, worker, types) = await SetUpAsync(env);
        var created = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Admission", examTypeIds = types.Take(1) }, Ct);
        var examId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        var read = await env.AdminB.GetAsync($"/api/v1/clinical/exams/{examId}", Ct);
        var list = await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams", Ct);
        var catalog = await env.AdminB.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exam-types", Ct);
        var withForeignType = await env.AdminB.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Admission", examTypeIds = types.Take(1) }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(0, list.GetProperty("totalCount").GetInt32());
        // B tem o seu próprio catálogo base, nunca os exames do catálogo de A.
        Assert.DoesNotContain(catalog.GetProperty("items").EnumerateArray().Select(t => t.GetProperty("id").GetGuid()), types.Contains);
        Assert.Equal(HttpStatusCode.NotFound, withForeignType.StatusCode);
    }

    [Fact]
    public async Task Catalogo_base_sem_duplicados_e_exames_a_vencer()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (_, worker, types) = await SetUpAsync(env);
        var again = await env.AdminA.PostAsync("/api/v1/clinical/exam-types/defaults", null, Ct);
        var duplicate = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/exam-types", new { name = "AUDIOMETRIA TONAL", category = "Functional" }, Ct);
        var doctor = await MemberAsync(env, "medico@a.test", "OCCUPATIONAL_DOCTOR");

        var exam = await (await doctor.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", examTypeIds = types.Take(1) }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        var examId = exam.GetProperty("id").GetGuid();
        var itemId = exam.GetProperty("items")[0].GetProperty("id").GetGuid();
        await doctor.PutAsJsonAsync($"/api/v1/clinical/exams/{examId}/items/{itemId}/result", new { outcome = "Normal" }, Ct);
        await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/complete", new { aptitude = "Fit", validUntil = InDays(20) }, Ct);

        var expiring = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams?expiringBefore={InDays(30)}", Ct);
        var notYet = await env.AdminA.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams?expiringBefore={InDays(10)}", Ct);

        Assert.Equal(0, (await again.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("added").GetInt32());
        Assert.Equal("CLINICAL.EXAM_TYPE.NAME_TAKEN", await AuthTests.CodeAsync(duplicate));
        Assert.Equal(examId, Assert.Single(expiring.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(0, notYet.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Exames_fora_da_data_passam_ao_historico_intactos_e_nao_misturam_com_os_actuais()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (_, worker, types) = await SetUpAsync(env);
        var doctor = await MemberAsync(env, "medico@a.test", "OCCUPATIONAL_DOCTOR");

        var old = await (await doctor.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", examTypeIds = types.Take(1) }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        var oldId = old.GetProperty("id").GetGuid();
        var itemId = old.GetProperty("items")[0].GetProperty("id").GetGuid();
        await doctor.PutAsJsonAsync($"/api/v1/clinical/exams/{oldId}/items/{itemId}/result", new { outcome = "Normal" }, Ct);
        (await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{oldId}/complete", new { aptitude = "Fit", validUntil = InDays(20) }, Ct)).EnsureSuccessStatusCode();
        var current = await (await doctor.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", examTypeIds = types.Take(1) }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        var currentId = current.GetProperty("id").GetGuid();
        var missed = await (await doctor.PostAsJsonAsync(
                "/api/v1/clinical/exams", new { workerId = worker, kind = "Occasional", scheduledFor = DateTimeOffset.UtcNow.AddDays(1), examTypeIds = types.Take(1) }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        var missedId = missed.GetProperty("id").GetGuid();

        // A validade passou (ontem foi o último dia) e o marcado era para anteontem.
        await using (var db = env.Factory.CreateAdminDbContext())
        {
            var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1));
            var twoDaysAgo = DateTimeOffset.UtcNow.AddDays(-2);
            await db.Database.ExecuteSqlAsync($"UPDATE clinical.exams SET valid_until = {yesterday} WHERE id = {oldId}", Ct);
            await db.Database.ExecuteSqlAsync($"UPDATE clinical.exams SET scheduled_for = {twoDaysAgo} WHERE id = {missedId}", Ct);
        }

        var currentList = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams?validity=Current", Ct);
        var history = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams?validity=Expired", Ct);
        var all = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams", Ct);
        var detail = await doctor.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams/{oldId}", Ct);
        var upload = await UploadPdfAsync(doctor, $"/api/v1/clinical/exams/{oldId}/document");
        var invalid = await env.AdminA.GetAsync("/api/v1/clinical/exams?validity=Antigos", Ct);
        var missedItem = missed.GetProperty("items")[0].GetProperty("id").GetGuid();
        var lateResult = await doctor.PutAsJsonAsync($"/api/v1/clinical/exams/{missedId}/items/{missedItem}/result", new { outcome = "Normal" }, Ct);
        var lateCancel = await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{missedId}/cancel", new { reason = "Faltou" }, Ct);
        var pastSchedule = await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{currentId}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddDays(-3) }, Ct);

        var currentRow = Assert.Single(currentList.GetProperty("items").EnumerateArray());
        Assert.Equal(currentId, currentRow.GetProperty("id").GetGuid());
        Assert.False(currentRow.GetProperty("expired").GetBoolean());
        var historyRows = history.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { missedId, oldId }.Order(), historyRows.Select(r => r.GetProperty("id").GetGuid()).Order());
        Assert.All(historyRows, r => Assert.True(r.GetProperty("expired").GetBoolean()));
        Assert.Equal(3, all.GetProperty("totalCount").GetInt32());
        Assert.Equal("CLINICAL.EXAM.EXPIRED", await AuthTests.CodeAsync(lateResult));
        Assert.Equal("CLINICAL.EXAM.EXPIRED", await AuthTests.CodeAsync(lateCancel));
        Assert.Equal(HttpStatusCode.Conflict, lateCancel.StatusCode);
        Assert.Equal("CLINICAL.EXAM.SCHEDULED_IN_PAST", await AuthTests.CodeAsync(pastSchedule));
        Assert.True(detail.GetProperty("expired").GetBoolean());
        Assert.Equal("Fit", detail.GetProperty("aptitude").GetString());
        Assert.Equal(HttpStatusCode.Conflict, upload.StatusCode);
        Assert.Equal("CLINICAL.EXAM.DOCUMENT_EXAM_EXPIRED", await AuthTests.CodeAsync(upload));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Alteracao_com_versao_antiga_devolve_412()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (_, worker, types) = await SetUpAsync(env);
        var created = await env.AdminA.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Admission", examTypeIds = types.Take(1) }, Ct);
        var examId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var etag = created.Headers.ETag!.Tag;

        var first = await SendAsync(env.AdminA, HttpMethod.Post, $"/api/v1/clinical/exams/{examId}/items", new { examTypeId = types[1] }, etag);
        var stale = await SendAsync(env.AdminA, HttpMethod.Post, $"/api/v1/clinical/exams/{examId}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddDays(1) }, etag);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(2, (await first.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    private static async Task<(Guid Company, Guid Worker, List<Guid> Types)> SetUpAsync(TwoTenants env)
    {
        (await env.AdminA.PostAsync("/api/v1/clinical/exam-types/defaults", null, Ct)).EnsureSuccessStatusCode();
        var catalog = await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exam-types?pageSize=100", Ct);
        var types = catalog.GetProperty("items").EnumerateArray().Select(t => t.GetProperty("id").GetGuid()).ToList();
        var company = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa", "5000000001");
        var worker = await TwoTenants.CreateWorkerAsync(env.AdminA, company, "Ana Trabalhadora", "BI-1");
        return (company, worker, types);
    }

    private static async Task<HttpClient> MemberAsync(TwoTenants env, string email, string role)
    {
        await TwoTenants.AddMemberAsync(env.AdminA, email, [role]);
        return await env.Factory.LoginAsync(email, ApiFactory.MemberPassword);
    }

    private static async Task<HttpResponseMessage> UploadPdfAsync(HttpClient client, string url)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent("%PDF-1.4 comprovativo"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "ficha.pdf");
        return await client.PutAsync(url, form, Ct);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, object body, string etag)
    {
        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
        return await client.SendAsync(request, Ct);
    }
}
