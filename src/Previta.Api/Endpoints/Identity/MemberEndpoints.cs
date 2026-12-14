using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Identity.AddMember;
using Previta.Application.Identity.ChangeMemberAccess;
using Previta.Application.Identity.GetMember;
using Previta.Application.Identity.ListMembers;
using Previta.Application.Identity.RevokeMember;

namespace Previta.Api.Endpoints.Identity;

internal static class MemberEndpoints
{
    public static RouteGroupBuilder MapMemberEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/members").WithTags("Membros").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista os membros do tenant activo. Ordenação: displayName, email, createdAt. q pesquisa nome ou email.")
            .Produces<PagedResult<MemberView>>();

        group.MapPost("/", AddAsync)
            .WithSummary("Adiciona um membro ao tenant activo com um papel (ADMIN, MANAGER ou USER) e o âmbito de empresas. Um MANAGER só dá acesso às suas empresas.")
            .Produces<MemberView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}", GetAsync)
            .WithSummary("Obtém um membro do tenant activo (por identificador da membership).")
            .Produces<MemberView>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", ChangeAccessAsync)
            .WithSummary("Substitui os papéis e o âmbito de empresas de um membro. Ninguém altera a própria membership.")
            .Produces<MemberView>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/revoke", RevokeAsync)
            .WithSummary("Revoga a membership: o utilizador perde o acesso a este tenant de imediato.")
            .Produces<MemberView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por papel: ADMIN, MANAGER ou USER.")] string? role,
        [Description("Filtra por estado: Active ou Revoked.")] string? status,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListMembersQuery(list.Page, list.PageSize, list.Sort, list.Q, role, status), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> GetAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetMemberQuery(id), ct)).ToHttp(m => EntityTags.OkWithTag(http, m, m.Version));

    private static async Task<IResult> ChangeAccessAsync(Guid id, ChangeMemberAccessRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ChangeMemberAccessCommand(id, request.Roles, request.CompanyScope, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(m => EntityTags.OkWithTag(http, m, m.Version));

    private static async Task<IResult> RevokeAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new RevokeMemberCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(m => EntityTags.OkWithTag(http, m, m.Version));

    private static async Task<IResult> AddAsync(AddMemberRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(request.ToCommand(), ct)).ToHttp(m => Results.Created($"/api/v1/members/{m.MembershipId}", m));
}

internal sealed record ChangeMemberAccessRequest(IReadOnlyList<string>? Roles, IReadOnlyList<Guid>? CompanyScope);

/// <summary>Pedido sem TenantId: o tenant vem sempre do contexto autenticado.</summary>
internal sealed record AddMemberRequest(string? Email, string? DisplayName, string? InitialPassword, IReadOnlyList<string>? Roles, IReadOnlyList<Guid>? CompanyScope)
{
    public AddMemberCommand ToCommand() => new(Email, DisplayName, InitialPassword, Roles, CompanyScope);
}
