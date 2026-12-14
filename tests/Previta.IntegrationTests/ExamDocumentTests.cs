using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Previta.IntegrationTests;

/// <summary>
/// A empresa cliente pede, a clínica marca; o comprovativo do exame é carregado só pelo médico que faz o exame
/// e o RH descarrega-o (para a IGT).
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ExamDocumentTests(PostgresFixture postgres)
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\nficha de aptidao assinada\n%%EOF");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string InDays(int days) => DateTime.UtcNow.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Cliente_pede_sem_data_e_so_a_clinica_marca()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (company, worker, types) = await SetUpAsync(env);
        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [company]);
        var hr = await env.Factory.LoginAsync("rh@a.test", ApiFactory.MemberPassword);
        var reception = await MemberAsync(env, "rececao@a.test", "RECEPTIONIST");

        var withDate = await hr.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", scheduledFor = DateTimeOffset.UtcNow.AddDays(3), examTypeIds = types.Take(1) }, Ct);
        var requested = await hr.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", examTypeIds = types.Take(1) }, Ct);
        var examId = (await requested.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var byHr = await hr.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddDays(3) }, Ct);
        var byReception = await reception.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/schedule", new { scheduledFor = DateTimeOffset.UtcNow.AddDays(3) }, Ct);

        // A clínica marca sem pedido: o RH vê a marcação.
        var direct = await reception.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Occasional", scheduledFor = DateTimeOffset.UtcNow.AddDays(5), examTypeIds = types.Take(1) }, Ct);
        var directId = (await direct.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var seenByHr = await hr.GetFromJsonAsync<JsonElement>("/api/v1/clinical/exams?status=Scheduled", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, withDate.StatusCode);
        Assert.Equal(HttpStatusCode.Created, requested.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byHr.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byReception.StatusCode);
        Assert.Equal(HttpStatusCode.Created, direct.StatusCode);
        var ids = seenByHr.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(examId, ids);
        Assert.Contains(directId, ids);
    }

    [Fact]
    public async Task So_o_medico_do_exame_carrega_o_comprovativo_e_o_rh_descarrega()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var (company, worker, types) = await SetUpAsync(env);
        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [company]);
        var hr = await env.Factory.LoginAsync("rh@a.test", ApiFactory.MemberPassword);
        var doctor = await MemberAsync(env, "medico@a.test", "OCCUPATIONAL_DOCTOR");
        var otherDoctor = await MemberAsync(env, "outro.medico@a.test", "OCCUPATIONAL_DOCTOR");
        var nurse = await MemberAsync(env, "enfermeiro@a.test", "NURSE");

        var exam = await (await doctor.PostAsJsonAsync("/api/v1/clinical/exams", new { workerId = worker, kind = "Periodic", examTypeIds = types.Take(1) }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        var examId = exam.GetProperty("id").GetGuid();
        var itemId = exam.GetProperty("items")[0].GetProperty("id").GetGuid();
        await doctor.PutAsJsonAsync($"/api/v1/clinical/exams/{examId}/items/{itemId}/result", new { outcome = "Normal" }, Ct);
        (await doctor.PostAsJsonAsync($"/api/v1/clinical/exams/{examId}/complete", new { aptitude = "Fit", validUntil = InDays(365) }, Ct)).EnsureSuccessStatusCode();
        var url = $"/api/v1/clinical/exams/{examId}/document";

        var beforeUpload = await hr.GetAsync(url, Ct);
        var byHr = await UploadAsync(hr, url, Pdf, "ficha.pdf");
        var byNurse = await UploadAsync(nurse, url, Pdf, "ficha.pdf");
        var byOtherDoctor = await UploadAsync(otherDoctor, url, Pdf, "ficha.pdf");
        var notAFile = await UploadAsync(doctor, url, Encoding.ASCII.GetBytes("isto não é um pdf"), "ficha.pdf");
        var uploaded = await UploadAsync(doctor, url, Pdf, "../Ficha de aptidão.pdf");
        var download = await hr.GetAsync(url, Ct);
        var detail = await hr.GetFromJsonAsync<JsonElement>($"/api/v1/clinical/exams/{examId}", Ct);

        Assert.Equal("CLINICAL.EXAM.DOCUMENT_NOT_FOUND", await AuthTests.CodeAsync(beforeUpload));
        Assert.Equal(HttpStatusCode.Forbidden, byHr.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byNurse.StatusCode);
        Assert.Equal("CLINICAL.EXAM.DOCUMENT_NOT_EXAMINER", await AuthTests.CodeAsync(byOtherDoctor));
        Assert.Equal("CLINICAL.EXAM.DOCUMENT_INVALID", await AuthTests.CodeAsync(notAFile));
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync(Ct));
        var document = detail.GetProperty("document");
        Assert.Equal("Ficha de aptidão.pdf", document.GetProperty("fileName").GetString());
        Assert.Equal(Pdf.Length, document.GetProperty("sizeBytes").GetInt64());

        // A outra organização não vê o comprovativo.
        Assert.Equal(HttpStatusCode.NotFound, (await env.AdminB.GetAsync(url, Ct)).StatusCode);

        await using var db = env.Factory.CreateAdminDbContext();
        var audited = await db.Database
            .SqlQuery<string>($"SELECT action AS \"Value\" FROM audit.events WHERE resource_id = {examId}")
            .ToListAsync(Ct);
        Assert.Contains("clinical.exam_document_upload", audited);
        Assert.Contains("clinical.exam_document_read", audited);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string url, byte[] bytes, string fileName)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        return await client.PutAsync(url, form, Ct);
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
}
