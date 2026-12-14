using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Statistics;
using Previta.Application.Statistics.GetOverview;

namespace Previta.Api.Endpoints.Statistics;

internal static class StatisticsEndpoints
{
    public static RouteGroupBuilder MapStatisticsEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/statistics").WithTags("Estatísticas").RequireAuthorization();

        group.MapGet("/overview", OverviewAsync)
            .WithSummary("Painel de estatísticas da organização activa: empresas, trabalhadores, admissões (12 meses), capacidade e funções. "
                + "Com org.members.read inclui os utilizadores por papel; com org.support.read, os erros dos últimos 30 dias. "
                + "Quem tem âmbito de empresas só vê as suas. Períodos em UTC.")
            .Produces<StatisticsOverviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return group;
    }

    private static async Task<IResult> OverviewAsync(ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new GetStatisticsOverviewQuery(), ct)).ToHttp(Results.Ok);
}
