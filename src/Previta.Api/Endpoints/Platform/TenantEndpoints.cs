using Previta.Api.Http;
using Previta.Application.Platform.Tenants;

namespace Previta.Api.Endpoints.Platform;

/// <summary>
/// Endpoints de tenants. Só traduzem HTTP para casos de uso; não contêm regras de domínio.
/// </summary>
internal static class TenantEndpoints
{
    public static RouteGroupBuilder MapTenantEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/platform/tenants").WithTags("Platform");

        group.MapPost("/", CreateAsync)
            .WithName("CreateTenant")
            .WithSummary("Regista um tenant (organização contratante).")
            .Produces<TenantDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetTenant")
            .WithSummary("Obtém um tenant pelo identificador.")
            .Produces<TenantDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> CreateAsync(
        CreateTenantRequest request,
        CreateTenantHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CreateTenantCommand(request.Name, request.Code), cancellationToken);
        return result.ToHttp(tenant => Results.Created($"/api/v1/platform/tenants/{tenant.Id}", tenant));
    }

    private static async Task<IResult> GetAsync(
        Guid id,
        GetTenantHandler handler,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.ToHttp(tenant =>
        {
            http.Response.Headers.ETag = $"\"{tenant.Version}\"";
            return Results.Ok(tenant);
        });
    }
}

internal sealed record CreateTenantRequest(string? Name, string? Code);
