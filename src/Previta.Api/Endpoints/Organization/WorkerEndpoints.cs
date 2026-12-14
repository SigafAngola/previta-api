using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Workers;
using Previta.Application.Organization.Workers.ActivateWorker;
using Previta.Application.Organization.Workers.CreateWorker;
using Previta.Application.Organization.Workers.DeactivateWorker;
using Previta.Application.Organization.Workers.GetWorker;
using Previta.Application.Organization.Workers.ListWorkers;
using Previta.Application.Organization.Workers.UpdateWorker;

namespace Previta.Api.Endpoints.Organization;

internal static class WorkerEndpoints
{
    public static RouteGroupBuilder MapWorkerEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/workers").WithTags("Trabalhadores").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista os trabalhadores (limitados ao âmbito de empresas da membership). Ordenação: fullName, documentNumber, createdAt. q pesquisa nome, documento ou função.")
            .Produces<PagedResult<WorkerDto>>();

        group.MapPost("/", CreateAsync)
            .WithSummary("Admite um trabalhador numa empresa, dentro do limite de trabalhadores activos dela.")
            .Produces<WorkerDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetAsync)
            .WithSummary("Obtém um trabalhador.")
            .Produces<WorkerDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .WithSummary("Altera nome, documento e função. Envie If-Match com o ETag.")
            .Produces<WorkerDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{id:guid}/deactivate", DeactivateAsync)
            .WithSummary("Desactiva o trabalhador e liberta a vaga no limite da empresa.")
            .Produces<WorkerDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{id:guid}/activate", ActivateAsync)
            .WithSummary("Reactiva o trabalhador, se a empresa tiver vaga.")
            .Produces<WorkerDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por estado: Active ou Inactive.")] string? status,
        [Description("Filtra por empresa.")] Guid? companyId,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListWorkersQuery(list.Page, list.PageSize, list.Sort, list.Q, status, companyId), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> CreateAsync(CreateWorkerRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new CreateWorkerCommand(request.CompanyId ?? Guid.Empty, request.FullName, request.DocumentNumber, request.JobTitle), ct))
            .ToHttp(w => Results.Created($"/api/v1/workers/{w.Id}", w));

    private static async Task<IResult> GetAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetWorkerQuery(id), ct)).ToHttp(w => EntityTags.OkWithTag(http, w, w.Version));

    private static async Task<IResult> UpdateAsync(Guid id, UpdateWorkerRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new UpdateWorkerCommand(id, request.FullName, request.DocumentNumber, request.JobTitle, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(w => EntityTags.OkWithTag(http, w, w.Version));

    private static async Task<IResult> DeactivateAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new DeactivateWorkerCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(w => EntityTags.OkWithTag(http, w, w.Version));

    private static async Task<IResult> ActivateAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ActivateWorkerCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(w => EntityTags.OkWithTag(http, w, w.Version));
}

internal sealed record CreateWorkerRequest(Guid? CompanyId, string? FullName, string? DocumentNumber, string? JobTitle);

internal sealed record UpdateWorkerRequest(string? FullName, string? DocumentNumber, string? JobTitle);
