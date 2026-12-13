using System.Diagnostics;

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
                ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
                if (http.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId))
                {
                    ctx.ProblemDetails.Extensions["correlationId"] = correlationId;
                }

                ctx.ProblemDetails.Extensions.TryAdd("code", DefaultCode(ctx.ProblemDetails.Status));
            });

        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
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
