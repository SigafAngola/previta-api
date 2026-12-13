using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Common;
using Previta.Application.Identity;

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
            .WithSummary("Adiciona um membro ao tenant activo, com papéis e âmbito de empresas opcional.")
            .Produces<MemberView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por papel (ex.: HR_MANAGER).")] string? role,
        [Description("Filtra por estado: Active ou Revoked.")] string? status,
        ListMembersHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(list.Page, list.PageSize, list.Sort, list.Q, role, status, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> AddAsync(AddMemberRequest request, AddMemberHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request.ToCommand(platformTenantId: null), ct)).ToHttp(m => Results.Created($"/api/v1/members/{m.MembershipId}", m));
}

/// <summary>Pedido sem TenantId: o tenant vem do contexto autenticado (ou da rota de plataforma).</summary>
internal sealed record AddMemberRequest(string? Email, string? DisplayName, string? InitialPassword, IReadOnlyList<string>? Roles, IReadOnlyList<Guid>? CompanyScope)
{
    public AddMemberCommand ToCommand(Guid? platformTenantId) => new(Email, DisplayName, InitialPassword, Roles, CompanyScope, platformTenantId);
}
