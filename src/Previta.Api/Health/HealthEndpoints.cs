using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Previta.Api.Health;

internal static class HealthEndpoints
{
    public const string ReadyTag = "ready";

    /// <summary>
    /// /health/live: o processo responde (sem dependências). /health/ready: dependências críticas acessíveis.
    /// A resposta só tem o estado agregado, sem detalhes internos.
    /// </summary>
    public static IEndpointRouteBuilder MapPrevitaHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });
        return app;
    }
}
