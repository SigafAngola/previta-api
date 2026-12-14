using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Identity.ResolveRequestContext;
using Previta.Domain.Common;

namespace Previta.Api.Security;

/// <summary>
/// Adaptador de entrada do contexto do pedido: lê a identidade do token já validado e o header
/// <c>X-Tenant-Id</c>, e delega no caso de uso <see cref="ResolveRequestContextCommand"/>, que confirma sessão,
/// utilizador e membership na base de dados. Um tenant forjado devolve 403.
/// </summary>
internal sealed class TenantContextMiddleware(RequestDelegate next)
{
    public const string TenantHeader = "X-Tenant-Id";

    private static readonly Error InvalidToken = new("AUTH.INVALID_TOKEN", "Token inválido.", ErrorType.Unauthorized);

    public async Task InvokeAsync(HttpContext http, ISender sender)
    {
        if (http.User.Identity?.IsAuthenticated != true)
        {
            await next(http);
            return;
        }

        if (!Guid.TryParse(http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            || !Guid.TryParse(http.User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value, out var sessionId))
        {
            await WriteProblemAsync(http, InvalidToken);
            return;
        }

        var header = http.Request.Headers[TenantHeader].ToString();
        var path = http.Request.Path;
        // Com o tenant suspenso continuam disponíveis: licenças (para o reactivar), a própria conta e as rotas da
        // equipa PREVITA, que só exigem o papel de plataforma e nunca usam dados do tenant activo.
        var allowSuspendedTenant = path.StartsWithSegments("/api/v1/billing", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/v1/platform", StringComparison.OrdinalIgnoreCase);
        var result = await sender.SendAsync(new ResolveRequestContextCommand(
            userId,
            sessionId,
            header,
            allowSuspendedTenant), http.RequestAborted);
        if (!result.IsSuccess)
        {
            await WriteProblemAsync(http, result.Error!);
            return;
        }

        await next(http);
    }

    private static async Task WriteProblemAsync(HttpContext http, Error error)
    {
        var status = UseCaseResultExtensions.StatusFor(error.Type);
        http.Response.StatusCode = status;
        var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails { Status = status, Title = error.Message, Extensions = { ["code"] = error.Code } },
        });
    }
}
