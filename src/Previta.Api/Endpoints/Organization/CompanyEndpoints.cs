using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Common;
using Previta.Application.Organization.Companies;

namespace Previta.Api.Endpoints.Organization;

internal static class CompanyEndpoints
{
    public static RouteGroupBuilder MapCompanyEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/companies").WithTags("Empresas").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista as empresas do tenant activo (limitadas ao âmbito da membership). Ordenação: name, taxNumber, createdAt. q pesquisa nome ou NIF.")
            .Produces<PagedResult<CompanyDto>>();

        group.MapPost("/", CreateAsync)
            .WithSummary("Regista uma empresa cliente no tenant activo.")
            .Produces<CompanyDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}", GetAsync)
            .WithSummary("Obtém uma empresa do tenant activo.")
            .Produces<CompanyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por estado: Active ou Inactive.")] string? status,
        CompanyHandlers handler,
        CancellationToken ct) =>
        (await handler.ListAsync(list.Page, list.PageSize, list.Sort, list.Q, status, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> CreateAsync(CreateCompanyRequest request, CompanyHandlers handler, CancellationToken ct) =>
        (await handler.CreateAsync(new CreateCompanyCommand(request.Name, request.TaxNumber), ct))
            .ToHttp(c => Results.Created($"/api/v1/companies/{c.Id}", c));

    private static async Task<IResult> GetAsync(Guid id, CompanyHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.GetAsync(id, ct)).ToHttp(c =>
        {
            http.Response.Headers.ETag = $"\"{c.Version}\"";
            return Results.Ok(c);
        });
}

internal sealed record CreateCompanyRequest(string? Name, string? TaxNumber);
