using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Previta.Api.Http;

internal static class ProblemDetailsSetup
{
    /// <summary>
    /// ProblemDetails RFC 9457 em todas as respostas de erro, com traceId e correlationId (ADR-016).
    /// Nunca inclui stack traces, mensagens de excepção nem dados de outros tenants.
    /// </summary>
    public static IServiceCollection AddPrevitaProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = ctx =>
            {
                var http = ctx.HttpContext;
                ctx.ProblemDetails.Instance = null;
                ctx.ProblemDetails.Extensions.Remove("exception");
                var reference = Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
                ctx.ProblemDetails.Extensions["traceId"] = reference;
                if (http.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId))
                {
                    ctx.ProblemDetails.Extensions["correlationId"] = correlationId;
                }

                ctx.ProblemDetails.Extensions.TryAdd("code", DefaultCode(ctx.ProblemDetails.Status));
                http.Items[ErrorReportMiddleware.ProblemItemKey] = new ProblemSummary(
                    reference,
                    ctx.ProblemDetails.Extensions["code"] as string ?? DefaultCode(ctx.ProblemDetails.Status),
                    Describe(ctx.ProblemDetails));
            });

        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }

    /// <summary>A mensagem que o utilizador viu; nos erros de validação, também os campos (nunca os valores).</summary>
    private static string Describe(ProblemDetails problem)
    {
        var message = problem.Detail ?? problem.Title ?? "Erro";
        return problem is HttpValidationProblemDetails { Errors.Count: > 0 } validation
            ? $"{message} Campos: {string.Join(", ", validation.Errors.Keys)}."
            : message;
    }

    private static string DefaultCode(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => "REQUEST.INVALID",
        StatusCodes.Status401Unauthorized => "AUTH.UNAUTHENTICATED",
        StatusCodes.Status403Forbidden => "AUTH.FORBIDDEN",
        StatusCodes.Status404NotFound => "RESOURCE.NOT_FOUND",
        StatusCodes.Status405MethodNotAllowed => "REQUEST.METHOD_NOT_ALLOWED",
        StatusCodes.Status415UnsupportedMediaType => "REQUEST.UNSUPPORTED_MEDIA_TYPE",
        _ => "SERVER.UNEXPECTED",
    };
}
