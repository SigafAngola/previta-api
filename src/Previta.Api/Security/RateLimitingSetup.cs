using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Previta.Api.Security;

internal static class RateLimitingSetup
{
    public const string AuthPolicy = "auth";

    /// <summary>
    /// Limite por IP nos endpoints de autenticação (login e refresh), contra força bruta.
    /// Configurável em <c>RateLimiting:AuthPermitPerMinute</c>. Por trás de um proxy, configure ForwardedHeaders.
    /// </summary>
    public static IServiceCollection AddPrevitaRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permit = configuration.GetValue("RateLimiting:AuthPermitPerMinute", 10);

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(AuthPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            options.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                ctx.HttpContext.Response.Headers.RetryAfter = "60";
                var problems = ctx.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = ctx.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Demasiados pedidos. Tente novamente dentro de um minuto.",
                        Extensions = { ["code"] = "REQUEST.RATE_LIMITED" },
                    },
                });
            };
        });

        return services;
    }
}
