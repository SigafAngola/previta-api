using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Surveillance;
using Previta.Application.Clinical.Surveillance.ListSurveillance;
using Previta.Application.Common;

namespace Previta.Api.Endpoints.Clinical;

internal static class SurveillanceEndpoints
{
    public static RouteGroupBuilder MapSurveillanceEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/clinical/surveillance").WithTags("Medicina do trabalho").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Exames vencidos e a vencer: um trabalhador activo por linha, pelo último exame concluído. Vencido = validade já passou; "
                + "a vencer = vence nos próximos 30 dias; NonCompliant = vencidos e sem exame. Ordenação: urgency (omissão), validUntil, workerName, companyName.")
            .Produces<PagedResult<SurveillanceRowDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Expired, Expiring, NeverExamined, Valid ou NonCompliant.")] string? status,
        [Description("Approved (apto) ou Failed (inapto).")] string? outcome,
        Guid? companyId,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListSurveillanceQuery(list.Page, list.PageSize, list.Sort, list.Q, status, outcome, companyId), ct)).ToHttp(Results.Ok);
}
