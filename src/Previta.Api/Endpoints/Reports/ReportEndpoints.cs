using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Reports;
using Previta.Application.Reports.ExportAptitudeMap;
using Previta.Application.Reports.ExportExams;

namespace Previta.Api.Endpoints.Reports;

internal static class ReportEndpoints
{
    public static RouteGroupBuilder MapReportEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/reports").WithTags("Relatórios").RequireAuthorization();

        group.MapGet("/exams", ExamsAsync)
            .WithSummary("Relatório dos exames (CSV para Excel: separador ';', UTF-8). Filtros: companyId, from, to (data de conclusão, "
                + "marcação ou pedido) e status. Só aptidão, restrições e validade; nunca resultados clínicos. Quem tem âmbito só exporta as suas empresas.")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/aptitude-map", AptitudeMapAsync)
            .WithSummary("Mapa de aptidão para a Inspecção Geral do Trabalho (CSV): um trabalhador activo por linha, com o último exame, "
                + "a aptidão, a validade, a situação e o próximo exame marcado. Filtro: companyId.")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ExamsAsync(Guid? companyId, DateOnly? from, DateOnly? to, string? status, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ExportExamsReportQuery(companyId, from, to, status), ct)).ToHttp(file => Download(http, file));

    private static async Task<IResult> AptitudeMapAsync(Guid? companyId, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ExportAptitudeMapQuery(companyId), ct)).ToHttp(file => Download(http, file));

    private static IResult Download(HttpContext http, ReportFile file)
    {
        http.Response.Headers.CacheControl = "private, no-store";
        return Results.File(file.Content, file.ContentType, file.FileName);
    }
}
