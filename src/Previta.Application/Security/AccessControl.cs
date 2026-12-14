using Previta.Domain.Common;

namespace Previta.Application.Security;

/// <summary>Porque é que um acesso foi recusado; decide o erro devolvido (401 ou 403).</summary>
public enum AccessDenial
{
    None,
    Unauthenticated,
    TenantRequired,
    Forbidden,
}

/// <summary>
/// Decisão de acesso com motivo legível, para testes e auditoria (decisão explicável).
/// </summary>
public sealed record AccessDecision(bool Allowed, string Permission, string Reason, AccessDenial Denial = AccessDenial.None)
{
    public static AccessDecision Allow(string permission, string reason) => new(true, permission, reason);

    public static AccessDecision Deny(string permission, string reason, AccessDenial denial = AccessDenial.Forbidden) =>
        new(false, permission, reason, denial);

    /// <summary>Erro estável a devolver ao cliente quando o acesso é recusado.</summary>
    public Error ToError() => Denial switch
    {
        AccessDenial.Unauthenticated => AccessErrors.Unauthenticated,
        AccessDenial.TenantRequired => AccessErrors.TenantRequired,
        _ => AccessErrors.Forbidden,
    };
}

public static class AccessErrors
{
    public static readonly Error Unauthenticated =
        new("AUTH.UNAUTHENTICATED", "É necessária autenticação.", ErrorType.Unauthorized);

    public static readonly Error Forbidden =
        Error.Forbidden("AUTH.FORBIDDEN", "Não tem permissão para esta operação.");

    public static readonly Error TenantRequired =
        Error.Forbidden("TENANT.REQUIRED", "Esta operação exige um tenant activo.");
}

/// <summary>
/// Regras de autorização (ADR-007), avaliadas no pipeline e nos casos de uso, nunca só nos endpoints.
/// RBAC: a permissão tem de estar no contexto. ABAC: o recurso tem de pertencer ao tenant activo e, quando
/// aplicável, ao âmbito de empresas da membership.
/// </summary>
public sealed class AccessControl(ITenantContext context)
{
    public const string AuthenticatedUser = "authenticated-user";

    /// <summary>Operação sobre os dados do próprio utilizador (sessões, perfil).</summary>
    public AccessDecision RequireAuthenticatedUser() =>
        context.IsAuthenticated
            ? AccessDecision.Allow(AuthenticatedUser, "utilizador autenticado")
            : AccessDecision.Deny(AuthenticatedUser, "não autenticado", AccessDenial.Unauthenticated);

    /// <summary>Operação dentro do tenant activo.</summary>
    public AccessDecision CanInTenant(string permission)
    {
        if (!context.IsAuthenticated)
        {
            return AccessDecision.Deny(permission, "não autenticado", AccessDenial.Unauthenticated);
        }

        if (context.TenantId is null)
        {
            return AccessDecision.Deny(permission, "sem tenant activo", AccessDenial.TenantRequired);
        }

        return context.Permissions.Contains(permission)
            ? AccessDecision.Allow(permission, "permissão concedida pela membership")
            : AccessDecision.Deny(permission, "permissão em falta na membership");
    }

    /// <summary>Operação de plataforma (equipa PREVITA), fora de qualquer tenant.</summary>
    public AccessDecision CanOnPlatform(string permission)
    {
        if (!context.IsAuthenticated)
        {
            return AccessDecision.Deny(permission, "não autenticado", AccessDenial.Unauthenticated);
        }

        return context.PlatformRole is not null && context.Permissions.Contains(permission)
            ? AccessDecision.Allow(permission, "permissão concedida pelo papel de plataforma")
            : AccessDecision.Deny(permission, "sem papel de plataforma com esta permissão");
    }

    /// <summary>Erro a devolver por um caso de uso que decide o acesso fora do pipeline.</summary>
    public static Error ToError(AccessDecision decision, ITenantContext context)
    {
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(context);
        return context.IsAuthenticated ? decision.ToError() : AccessErrors.Unauthenticated;
    }

    /// <summary>A membership activa está limitada a empresas concretas (ex.: COMPANY_ADMIN).</summary>
    public bool IsScoped => context.CompanyScope.Count > 0;

    /// <summary>
    /// ABAC sobre outra membership ou âmbito pedido: quem tem âmbito só alcança âmbitos não vazios e contidos no seu
    /// (nunca "todas as empresas", logo nunca um ADMIN). Sem âmbito, alcança tudo.
    /// </summary>
    public bool CoversScope(IReadOnlyCollection<Guid> scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return !IsScoped || (scope.Count > 0 && scope.All(context.CompanyScope.Contains));
    }

    /// <summary>ABAC: recurso do tenant activo e dentro do âmbito de empresas.</summary>
    public AccessDecision CanAccessCompany(string permission, Guid resourceTenantId, Guid companyId)
    {
        var decision = CanInTenant(permission);
        if (!decision.Allowed)
        {
            return decision;
        }

        if (resourceTenantId != context.TenantId)
        {
            return AccessDecision.Deny(permission, "recurso de outro tenant");
        }

        if (context.CompanyScope.Count > 0 && !context.CompanyScope.Contains(companyId))
        {
            return AccessDecision.Deny(permission, "empresa fora do âmbito da membership");
        }

        return AccessDecision.Allow(permission, "permissão e âmbito válidos");
    }
}
