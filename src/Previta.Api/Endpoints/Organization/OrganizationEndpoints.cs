using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Organization.Profile.GetOrganization;
using Previta.Application.Organization.Profile.RenameOrganization;
using Previta.Application.Platform.Tenants;

namespace Previta.Api.Endpoints.Organization;

internal static class OrganizationEndpoints
{
    public static RouteGroupBuilder MapOrganizationEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/organization").WithTags("Organização").RequireAuthorization();

        group.MapGet("/", GetAsync)
            .WithSummary("A organização activa (o tenant de X-Tenant-Id, ou o único do utilizador).")
            .Produces<TenantDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPatch("/", RenameAsync)
            .WithSummary("Muda o nome da organização activa. Só administradores. Envie If-Match com o ETag.")
            .Produces<TenantDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        return group;
    }

    private static async Task<IResult> GetAsync(ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetOrganizationQuery(), ct)).ToHttp(t => EntityTags.OkWithTag(http, t, t.Version));

    private static async Task<IResult> RenameAsync(RenameRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new RenameOrganizationCommand(request.Name, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(t => EntityTags.OkWithTag(http, t, t.Version));
}
