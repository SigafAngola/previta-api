using Previta.Api.Endpoints.Identity;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Identity;
using Previta.Application.Platform.Tenants;
using Previta.Application.Platform.Tenants.AddTenantMember;
using Previta.Application.Platform.Tenants.CreateTenant;
using Previta.Application.Platform.Tenants.GetTenant;

namespace Previta.Api.Endpoints.Platform;

/// <summary>
/// Endpoints de tenants da equipa PREVITA. Só traduzem HTTP para casos de uso; não contêm regras de domínio.
/// </summary>
internal static class TenantEndpoints
{
    public static RouteGroupBuilder MapTenantEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/platform/tenants").WithTags("Plataforma").RequireAuthorization();

        group.MapPost("/", CreateAsync)
            .WithName("CreateTenant")
            .WithSummary("Regista um tenant (organização contratante). Só equipa PREVITA.")
            .Produces<TenantDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetTenant")
            .WithSummary("Obtém um tenant pelo identificador. Só equipa PREVITA.")
            .Produces<TenantDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/members", AddMemberAsync)
            .WithName("AddTenantMember")
            .WithSummary("Adiciona um membro (por exemplo o primeiro TENANT_ADMIN) a um tenant. Só equipa PREVITA.")
            .Produces<MemberView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return group;
    }

    private static async Task<IResult> CreateAsync(CreateTenantRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new CreateTenantCommand(request.Name, request.Code), ct))
            .ToHttp(tenant => Results.Created($"/api/v1/platform/tenants/{tenant.Id}", tenant));

    private static async Task<IResult> GetAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetTenantQuery(id), ct)).ToHttp(tenant => EntityTags.OkWithTag(http, tenant, tenant.Version));

    private static async Task<IResult> AddMemberAsync(Guid id, AddMemberRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new AddTenantMemberCommand(id, request.Email, request.DisplayName, request.InitialPassword, request.Roles, request.CompanyScope), ct))
            .ToHttp(m => Results.Created($"/api/v1/members/{m.MembershipId}", m));
}

internal sealed record CreateTenantRequest(string? Name, string? Code);
