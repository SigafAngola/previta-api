using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Previta.Application.Identity;
using Previta.Application.Platform.Tenants;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Api.Security;

/// <summary>
/// Constrói o contexto do pedido a partir do token: verifica na base de dados que a sessão continua activa
/// e o utilizador também, e escolhe o tenant activo. O header <c>X-Tenant-Id</c> só selecciona entre as
/// memberships activas do próprio utilizador; um tenant forjado devolve 403.
/// </summary>
internal sealed class TenantContextMiddleware(RequestDelegate next)
{
    public const string TenantHeader = "X-Tenant-Id";

    public async Task InvokeAsync(
        HttpContext http,
        RequestContext context,
        ISessionRepository sessions,
        IUserRepository users,
        IMembershipRepository memberships,
        ITenantRepository tenants,
        TimeProvider clock)
    {
        if (http.User.Identity?.IsAuthenticated != true)
        {
            await next(http);
            return;
        }

        var ct = http.RequestAborted;
        if (!Guid.TryParse(http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            || !Guid.TryParse(http.User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value, out var sessionId))
        {
            await WriteProblemAsync(http, StatusCodes.Status401Unauthorized, "AUTH.INVALID_TOKEN", "Token inválido.");
            return;
        }

        var now = clock.GetUtcNow();
        var session = await sessions.GetAsync(sessionId, ct);
        var user = session?.UserId == userId ? await users.GetByIdAsync(userId, ct) : null;
        if (session is null || !session.IsActive(now) || user is null || user.Status != UserStatus.Active)
        {
            await WriteProblemAsync(http, StatusCodes.Status401Unauthorized, "AUTH.SESSION_REVOKED", "A sessão terminou. Inicie sessão novamente.");
            return;
        }

        Membership? membership = null;
        var header = http.Request.Headers[TenantHeader].ToString();
        if (!string.IsNullOrEmpty(header))
        {
            membership = Guid.TryParse(header, out var requestedTenant)
                ? await memberships.GetActiveAsync(userId, requestedTenant, ct)
                : null;
            if (membership is null)
            {
                await WriteProblemAsync(http, StatusCodes.Status403Forbidden, "TENANT.NOT_MEMBER", "Não tem acesso a este tenant.");
                return;
            }
        }
        else
        {
            var all = await memberships.ListActiveForUserAsync(userId, ct);
            if (all.Count == 1)
            {
                membership = all[0];
            }
        }

        if (membership is not null)
        {
            var tenant = await tenants.GetByIdAsync(membership.TenantId, ct);
            if (tenant is null || tenant.Status != TenantStatus.Active)
            {
                await WriteProblemAsync(http, StatusCodes.Status403Forbidden, "TENANT.INACTIVE", "O tenant não está activo.");
                return;
            }
        }

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        if (membership is not null)
        {
            permissions.UnionWith(membership.Permissions());
        }

        if (user.PlatformRole is { } platformRole)
        {
            permissions.UnionWith(Roles.PermissionsFor([platformRole], Roles.Platform));
        }

        context.Initialize(userId, sessionId, user.PlatformRole, membership?.TenantId, membership?.Id, permissions, membership?.CompanyScope ?? []);
        await next(http);
    }

    private static async Task WriteProblemAsync(HttpContext http, int status, string code, string title)
    {
        http.Response.StatusCode = status;
        var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Extensions = { ["code"] = code } },
        });
    }
}
