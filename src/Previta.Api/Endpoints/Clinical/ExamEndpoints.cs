using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using Previta.Api.Endpoints.Organization;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Exams;
using Previta.Application.Clinical.Exams.AddExamItem;
using Previta.Application.Clinical.Exams.CancelExam;
using Previta.Application.Clinical.Exams.CompleteExam;
using Previta.Application.Clinical.Exams.GetExam;
using Previta.Application.Clinical.Exams.GetExamDocument;
using Previta.Application.Clinical.Exams.ListExams;
using Previta.Application.Clinical.Exams.RecordExamResult;
using Previta.Application.Clinical.Exams.RemoveExamItem;
using Previta.Application.Clinical.Exams.RequestExam;
using Previta.Application.Clinical.Exams.ScheduleExam;
using Previta.Application.Clinical.Exams.UploadExamDocument;
using Previta.Application.Common;

namespace Previta.Api.Endpoints.Clinical;

/// <summary>
/// Exames de medicina do trabalho (ADR-025). Os dados de saúde (notas clínicas e resultados) só saem para a
/// equipa clínica; a entidade empregadora vê a agenda, a aptidão, as restrições e a validade.
/// </summary>
internal static class ExamEndpoints
{
    public static RouteGroupBuilder MapExamEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/clinical/exams").WithTags("Medicina do trabalho").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista os exames (no âmbito de empresas). Ordenação: createdAt, scheduledFor, validUntil, workerName. q pesquisa nome ou documento do trabalhador. validity=Current|Expired separa os actuais do histórico fora da validade.")
            .Produces<PagedResult<ExamSummaryDto>>();

        group.MapPost("/", RequestAsync)
            .WithSummary("Pede um exame para um trabalhador activo. Tipos: Admission, Periodic, ReturnToWork, JobChange, Dismissal, Occasional.")
            .Produces<ExamDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetAsync)
            .WithSummary("Obtém um exame. Notas e resultados só com clinical.records.read; cada leitura clínica fica auditada.")
            .Produces<ExamDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/schedule", ScheduleAsync)
            .WithSummary("Marca ou remarca a data. Envie If-Match com o ETag.")
            .Produces<ExamDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{id:guid}/items", AddItemAsync)
            .WithSummary("Acrescenta um exame complementar do catálogo.")
            .Produces<ExamDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}/items/{itemId:guid}", RemoveItemAsync)
            .WithSummary("Retira um exame complementar ainda sem resultado.")
            .Produces<ExamDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPut("/{id:guid}/items/{itemId:guid}/result", RecordResultAsync)
            .WithSummary("Regista ou corrige o resultado de um exame complementar (Normal ou Altered). Equipa clínica.")
            .Produces<ExamDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{id:guid}/complete", CompleteAsync)
            .WithSummary("Conclui o exame e emite a aptidão (Fit, FitWithRestrictions, TemporarilyUnfit, Unfit). Só o médico do trabalho.")
            .Produces<ExamDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/cancel", CancelAsync)
            .WithSummary("Cancela um exame aberto, com motivo.")
            .Produces<ExamDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        // multipart/form-data com o ficheiro "file". API sem cookies (JWT no header): antiforgery não se aplica.
        group.MapPut("/{id:guid}/document", UploadDocumentAsync)
            .WithSummary("Carrega ou substitui o comprovativo do exame (PDF, PNG ou JPEG até 10 MB, campo \"file\"). Só o médico do trabalho; concluído o exame, só o médico que o concluiu.")
            .Accepts<ExamDocumentForm>("multipart/form-data")
            .DisableAntiforgery()
            .Produces<ExamDocumentDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}/document", GetDocumentAsync)
            .WithSummary("Descarrega o comprovativo do exame. Quem vê o exame (incluindo o RH da empresa) pode descarregá-lo; cada descarga fica auditada.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> UploadDocumentAsync(Guid id, [FromForm] ExamDocumentForm form, ISender sender, CancellationToken ct)
    {
        var content = await FormFiles.ReadAsync(form.File, UploadExamDocumentCommand.MaxBytes, ct);
        return (await sender.SendAsync(new UploadExamDocumentCommand(id, form.File?.FileName, content), ct)).ToHttp(Results.Ok);
    }

    private static async Task<IResult> GetDocumentAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetExamDocumentQuery(id), ct)).ToHttp(file =>
        {
            http.Response.Headers.CacheControl = "private, no-store";
            return Results.File(file.Content, file.ContentType, file.FileName);
        });

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Requested, Scheduled, Completed ou Cancelled.")] string? status,
        [Description("Admission, Periodic, ReturnToWork, JobChange, Dismissal ou Occasional.")] string? kind,
        [Description("Fit, FitWithRestrictions, TemporarilyUnfit ou Unfit.")] string? aptitude,
        Guid? companyId,
        Guid? workerId,
        [Description("Último exame concluído de cada trabalhador cuja validade acaba até esta data (aaaa-mm-dd).")] DateOnly? expiringBefore,
        [Description("Current (exames actuais) ou Expired (histórico: concluídos fora da validade, só de consulta). Sem valor: todos.")] string? validity,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListExamsQuery(list.Page, list.PageSize, list.Sort, list.Q, status, kind, aptitude, companyId, workerId, expiringBefore, validity), ct))
            .ToHttp(Results.Ok);

    private static async Task<IResult> RequestAsync(RequestExamRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new RequestExamCommand(request.WorkerId, request.Kind, request.ScheduledFor, request.ExamTypeIds), ct)).ToHttp(e =>
        {
            http.Response.Headers.ETag = $"\"{e.Version}\"";
            return Results.Created($"/api/v1/clinical/exams/{e.Id}", e);
        });

    private static async Task<IResult> GetAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetExamQuery(id), ct)).ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));

    private static async Task<IResult> ScheduleAsync(Guid id, ScheduleRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ScheduleExamCommand(id, request.ScheduledFor, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));

    private static async Task<IResult> AddItemAsync(Guid id, AddItemRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new AddExamItemCommand(id, request.ExamTypeId, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));

    private static async Task<IResult> RemoveItemAsync(Guid id, Guid itemId, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new RemoveExamItemCommand(id, itemId, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));

    private static async Task<IResult> RecordResultAsync(Guid id, Guid itemId, ResultRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new RecordExamResultCommand(id, itemId, request.Outcome, request.Result, request.PerformedAt, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));

    private static async Task<IResult> CompleteAsync(Guid id, CompleteRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(
            new CompleteExamCommand(id, request.Aptitude, request.ClinicalNotes, request.Restrictions, request.Recommendations, request.ValidUntil, EntityTags.ExpectedVersion(http.Request)),
            ct)).ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));

    private static async Task<IResult> CancelAsync(Guid id, CancelRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new CancelExamCommand(id, request.Reason, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(e => EntityTags.OkWithTag(http, e, e.Version));
}

internal sealed record RequestExamRequest(Guid WorkerId, string? Kind, DateTimeOffset? ScheduledFor, IReadOnlyList<Guid>? ExamTypeIds);

internal sealed record ScheduleRequest(DateTimeOffset? ScheduledFor);

internal sealed record AddItemRequest(Guid ExamTypeId);

internal sealed record ResultRequest(string? Outcome, string? Result, DateTimeOffset? PerformedAt);

internal sealed record CompleteRequest(string? Aptitude, string? ClinicalNotes, string? Restrictions, string? Recommendations, DateOnly? ValidUntil);

internal sealed record CancelRequest(string? Reason);

internal sealed class ExamDocumentForm
{
    [Description("Comprovativo do exame: PDF, PNG ou JPEG até 10 MB.")]
    public IFormFile? File { get; init; }
}
