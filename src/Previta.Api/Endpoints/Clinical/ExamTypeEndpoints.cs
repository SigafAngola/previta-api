using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.ExamTypes;
using Previta.Application.Clinical.ExamTypes.ActivateExamType;
using Previta.Application.Clinical.ExamTypes.CreateExamType;
using Previta.Application.Clinical.ExamTypes.DeactivateExamType;
using Previta.Application.Clinical.ExamTypes.ListExamTypes;
using Previta.Application.Clinical.ExamTypes.LoadDefaultExamTypes;
using Previta.Application.Clinical.ExamTypes.UpdateExamType;
using Previta.Application.Common;

namespace Previta.Api.Endpoints.Clinical;

/// <summary>Catálogo de exames complementares (audiometria, espirometria, análises, ...) da organização.</summary>
internal static class ExamTypeEndpoints
{
    public static RouteGroupBuilder MapExamTypeEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/clinical/exam-types").WithTags("Medicina do trabalho").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista o catálogo de exames complementares. Ordenação: name, category, createdAt. q pesquisa o nome.")
            .Produces<PagedResult<ExamTypeDto>>();

        group.MapPost("/", CreateAsync)
            .WithSummary("Acrescenta um exame ao catálogo. Categorias: Laboratory, Imaging, Functional, Clinical, Other.")
            .Produces<ExamTypeDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/defaults", LoadDefaultsAsync)
            .WithSummary("Acrescenta os exames base que ainda não existem no catálogo (pode repetir-se sem duplicar).")
            .Produces<LoadDefaultExamTypesResult>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .WithSummary("Muda o nome e a categoria. Os exames já pedidos guardam o nome antigo. Envie If-Match com o ETag.")
            .Produces<ExamTypeDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{id:guid}/deactivate", DeactivateAsync)
            .WithSummary("Retira o exame das escolhas novas.")
            .Produces<ExamTypeDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/activate", ActivateAsync)
            .WithSummary("Volta a disponibilizar o exame.")
            .Produces<ExamTypeDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por estado: Active ou Inactive.")] string? status,
        [Description("Filtra por categoria: Laboratory, Imaging, Functional, Clinical ou Other.")] string? category,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListExamTypesQuery(list.Page, list.PageSize, list.Sort, list.Q, status, category), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> CreateAsync(ExamTypeRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new CreateExamTypeCommand(request.Name, request.Category), ct)).ToHttp(t =>
        {
            http.Response.Headers.ETag = $"\"{t.Version}\"";
            return Results.Created($"/api/v1/clinical/exam-types/{t.Id}", t);
        });

    private static async Task<IResult> LoadDefaultsAsync(ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new LoadDefaultExamTypesCommand(), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> UpdateAsync(Guid id, ExamTypeRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new UpdateExamTypeCommand(id, request.Name, request.Category, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(t => EntityTags.OkWithTag(http, t, t.Version));

    private static async Task<IResult> DeactivateAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new DeactivateExamTypeCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(t => EntityTags.OkWithTag(http, t, t.Version));

    private static async Task<IResult> ActivateAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ActivateExamTypeCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(t => EntityTags.OkWithTag(http, t, t.Version));
}

internal sealed record ExamTypeRequest(string? Name, string? Category);
