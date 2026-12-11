using Previta.Domain.Common;

namespace Previta.Application.Security;

/// <summary>
/// Decisão de acesso com motivo legível, para testes e auditoria (decisão explicável).
/// </summary>
public sealed record AccessDecision(bool Allowed, string Permission, string Reason)
{
    public static AccessDecision Allow(string permission, string reason) => new(true, permission, reason);

    public static AccessDecision Deny(string permission, string reason) => new(false, permission, reason);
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
/// Autorização nos casos de uso (não só nos endpoints). RBAC: a permissão tem de estar no contexto.
/// ABAC: o recurso tem de pertencer ao tenant activo e, quando aplicável, ao âmbito de empresas da membership.
/// </summary>
public sealed class AccessControl(ITenantContext context)
{
    /// <summary>Operação dentro do tenant activo.</summary>
    public AccessDecision CanInTenant(string permission)
    {
        if (!context.IsAuthenticated)
        {
            return AccessDecision.Deny(permission, "não autenticado");
        }

        if (context.TenantId is null)
        {
            return AccessDecision.Deny(permission, "sem tenant activo");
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
            return AccessDecision.Deny(permission, "não autenticado");
        }

        return context.PlatformRole is not null && context.Permissions.Contains(permission)
            ? AccessDecision.Allow(permission, "permissão concedida pelo papel de plataforma")
            : AccessDecision.Deny(permission, "sem papel de plataforma com esta permissão");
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

    public static Error ToError(AccessDecision decision, ITenantContext context)
    {
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(context);

        if (!context.IsAuthenticated)
        {
            return AccessErrors.Unauthenticated;
        }

        return decision.Reason == "sem tenant activo" ? AccessErrors.TenantRequired : AccessErrors.Forbidden;
    }
}
