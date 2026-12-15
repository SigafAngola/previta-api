using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Reports;
using Previta.Application.Reports.ExportAptitudeMap;
using Previta.Application.Reports.ExportExams;
using Previta.Application.Reports.SendReport;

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

        group.MapPost("/send", SendAsync)
            .WithSummary("Envia um relatório por email (CSV em anexo) em vez de o descarregar. report: Exams ou AptitudeMap, com os mesmos "
                + "filtros da exportação. recipient: Me (o seu email), Company (email de contacto da empresa em companyId) ou Custom "
                + "(emails, até 5). message: nota opcional. Cada envio fica auditado com os destinatários.")
            .Produces<SendReportResult>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return group;
    }

    private static async Task<IResult> SendAsync(SendReportRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(
            new SendReportCommand(request.Report, request.CompanyId, request.From, request.To, request.Status, request.Recipient, request.Emails, request.Message),
            ct)).ToHttp(result => Results.Accepted(value: result));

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

internal sealed record SendReportRequest(
    string? Report,
    Guid? CompanyId,
    DateOnly? From,
    DateOnly? To,
    string? Status,
    string? Recipient,
    IReadOnlyList<string>? Emails,
    string? Message);
