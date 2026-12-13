using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using Previta.Api.Http;
using Previta.Application.Common;
using Previta.Application.Support.Tickets;

namespace Previta.Api.Endpoints.Support;

/// <summary>
/// Área de suporte: qualquer membro abre tickets e acompanha os seus; agentes do tenant e da plataforma respondem.
/// Tickets que o utilizador não pode ver respondem 404.
/// </summary>
internal static class SupportTicketEndpoints
{
    public static RouteGroupBuilder MapSupportTicketEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/support/tickets").WithTags("Suporte").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista tickets visíveis para o utilizador. Ordenação: number, subject, status, priority, createdAt, updatedAt, lastActivityAt (omissão -lastActivityAt). q pesquisa no assunto ou pelo número (ex.: 1024 ou #1024).")
            .Produces<PagedResult<TicketSummaryDto>>()
            .ProducesValidationProblem();

        group.MapGet("/counts", CountAsync)
            .WithSummary("Contagem de tickets por estado, no mesmo âmbito da listagem (para separadores e painéis).")
            .Produces<TicketStatusCountsDto>();

        group.MapPost("/", OpenAsync)
            .WithSummary("Abre um ticket no tenant activo. Não escreva dados clínicos no texto: a área só serve para encaminhar.")
            .Produces<TicketDetailDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", GetAsync)
            .WithSummary("Obtém um ticket com a conversa. Notas internas só aparecem a agentes.")
            .Produces<TicketDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/messages", AddMessageAsync)
            .WithSummary("Responde ao ticket. internal=true cria uma nota só visível a agentes. A resposta do requerente reabre um ticket resolvido; a de um agente passa-o a WaitingOnRequester.")
            .Produces<TicketMessageDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}/status", ChangeStatusAsync)
            .WithSummary("Muda o estado. Agentes: qualquer estado. Requerente: fechar, ou reabrir (Open) um ticket resolvido. Closed é final.")
            .Produces<TicketDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}/priority", ChangePriorityAsync)
            .WithSummary("Muda a prioridade (só agentes).")
            .Produces<TicketDetailDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}/assignee", AssignAsync)
            .WithSummary("Atribui o ticket a um agente (assigneeUserId) ou retira a atribuição (null). Só agentes.")
            .Produces<TicketDetailDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [AsParameters] TicketFilterParameters filters,
        SupportTicketHandlers handler,
        CancellationToken ct) =>
        (await handler.ListAsync(list.Page, list.PageSize, list.Sort, list.Q, filters.ToFilters(), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> CountAsync(
        [Description("Só agentes de plataforma: limita a um tenant.")] Guid? tenantId,
        SupportTicketHandlers handler,
        CancellationToken ct) =>
        (await handler.CountAsync(tenantId, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> OpenAsync(OpenTicketRequest request, SupportTicketHandlers handler, CancellationToken ct) =>
        (await handler.OpenAsync(new OpenTicketCommand(request.Subject, request.Message, request.Category, request.Priority, request.Area, request.ResourceId), ct))
            .ToHttp(t => Results.Created($"/api/v1/support/tickets/{t.Ticket.Id}", t));

    private static async Task<IResult> GetAsync(Guid id, SupportTicketHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.GetAsync(id, ct)).ToHttp(t => WithETag(http, t));

    private static async Task<IResult> AddMessageAsync(Guid id, AddTicketMessageRequest request, SupportTicketHandlers handler, CancellationToken ct) =>
        (await handler.AddMessageAsync(new AddTicketMessageCommand(id, request.Body, request.Internal ?? false), ct))
            .ToHttp(m => Results.Created($"/api/v1/support/tickets/{id}", m));

    private static async Task<IResult> ChangeStatusAsync(Guid id, ChangeTicketStatusRequest request, SupportTicketHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.ChangeStatusAsync(id, request.Status, ct)).ToHttp(t => WithETag(http, t));

    private static async Task<IResult> ChangePriorityAsync(Guid id, ChangeTicketPriorityRequest request, SupportTicketHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.ChangePriorityAsync(id, request.Priority, ct)).ToHttp(t => WithETag(http, t));

    private static async Task<IResult> AssignAsync(Guid id, AssignTicketRequest request, SupportTicketHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.AssignAsync(id, request.AssigneeUserId, ct)).ToHttp(t => WithETag(http, t));

    private static IResult WithETag(HttpContext http, TicketDetailDto ticket)
    {
        http.Response.Headers.ETag = $"\"{ticket.Ticket.Version}\"";
        return Results.Ok(ticket);
    }
}

/// <summary>Filtros específicos da listagem de tickets.</summary>
internal sealed record TicketFilterParameters(
    [FromQuery(Name = "status")][property: Description("Um ou mais estados separados por vírgula: Open, InProgress, WaitingOnRequester, Resolved, Closed.")] string? Status,
    [FromQuery(Name = "priority")][property: Description("Low, Normal, High ou Urgent.")] string? Priority,
    [FromQuery(Name = "category")][property: Description("Question, Problem, Incident, AccessRequest, FeatureRequest, Billing ou Other.")] string? Category,
    [FromQuery(Name = "area")][property: Description("Módulo a que o ticket se refere (General, Account, Platform, Organization, Workers, Providers, Scheduling, Clinical, Safety, Compliance, Documents, Billing, Notifications, Integrations).")] string? Area,
    [FromQuery(Name = "assigneeUserId")][property: Description("Tickets atribuídos a este agente.")] Guid? AssigneeUserId,
    [FromQuery(Name = "assigned")][property: Description("true: só atribuídos; false: só por atribuir.")] bool? Assigned,
    [FromQuery(Name = "assignedToMe")][property: Description("true: só os atribuídos a mim.")] bool? AssignedToMe,
    [FromQuery(Name = "mine")][property: Description("true: só os que eu abri.")] bool? Mine,
    [FromQuery(Name = "requesterUserId")][property: Description("Tickets abertos por este utilizador.")] Guid? RequesterUserId,
    [FromQuery(Name = "resourceId")][property: Description("Tickets que referem este registo.")] Guid? ResourceId,
    [FromQuery(Name = "tenantId")][property: Description("Só agentes de plataforma: limita a um tenant.")] Guid? TenantId,
    [FromQuery(Name = "createdFrom")][property: Description("Criados a partir deste instante (ISO 8601).")] DateTimeOffset? CreatedFrom,
    [FromQuery(Name = "createdTo")][property: Description("Criados até este instante (ISO 8601).")] DateTimeOffset? CreatedTo)
{
    public TicketListFilters ToFilters() =>
        new(Status, Priority, Category, Area, AssigneeUserId, Assigned, AssignedToMe, Mine, RequesterUserId, ResourceId, TenantId, CreatedFrom, CreatedTo);
}

/// <summary>Sem TenantId nem requerente: vêm do contexto autenticado.</summary>
internal sealed record OpenTicketRequest(string? Subject, string? Message, string? Category, string? Priority, string? Area, Guid? ResourceId);

internal sealed record AddTicketMessageRequest(string? Body, bool? Internal);

internal sealed record ChangeTicketStatusRequest(string? Status);

internal sealed record ChangeTicketPriorityRequest(string? Priority);

internal sealed record AssignTicketRequest(Guid? AssigneeUserId);
