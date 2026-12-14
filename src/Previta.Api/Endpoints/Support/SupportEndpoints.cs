using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Support;
using Previta.Application.Support.GetErrorReport;
using Previta.Application.Support.ListErrorReports;

namespace Previta.Api.Endpoints.Support;

internal static class SupportEndpoints
{
    public static RouteGroupBuilder MapSupportEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/support").WithTags("Suporte").RequireAuthorization();

        group.MapGet("/errors", ListAsync)
            .WithSummary("Erros recentes da organização (só administradores). Ordenação: occurredAt (por omissão -occurredAt), status, code. q pesquisa referência, código, caminho e email.")
            .Produces<PagedResult<ErrorReportDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/errors/{reference}", GetAsync)
            .WithSummary("Encontra um erro pela referência mostrada ao utilizador (traceId), para dar assistência. Só administradores.")
            .Produces<ErrorReportDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra pelo código HTTP do erro (400 a 599).")] int? status,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListErrorReportsQuery(list.Page, list.PageSize, list.Sort, list.Q, status), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> GetAsync(string reference, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new GetErrorReportQuery(reference), ct)).ToHttp(Results.Ok);
}
