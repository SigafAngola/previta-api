using Previta.Domain.Common;

namespace Previta.Domain.Identity;

public enum MembershipStatus
{
    Active,
    Revoked,
}

/// <summary>
/// Ligação de um utilizador a uma organização (tenant), com um papel e âmbito de empresas (ABAC, ADR-022):
/// TENANT_ADMIN nunca tem âmbito (vê tudo), COMPANY_ADMIN tem sempre (só as suas empresas), os restantes podem ter ou não.
/// </summary>
public sealed class Membership : AggregateRoot, ITenantOwned
{
    // Não readonly: o EF Core materializa estes campos (arrays PostgreSQL).
#pragma warning disable IDE0044
    private string[] _roles;
    private Guid[] _companyScope;
#pragma warning restore IDE0044

    private Membership(Guid id, Guid tenantId, Guid userId, string[] roles, Guid[] companyScope)
        : base(id)
    {
        TenantId = tenantId;
        UserId = userId;
        _roles = roles;
        _companyScope = companyScope;
        Status = MembershipStatus.Active;
    }

    private Membership()
    {
        _roles = [];
        _companyScope = [];
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public IReadOnlyList<string> Roles => _roles;

    /// <summary>Empresas a que a membership está limitada. Vazio = todas as empresas do tenant.</summary>
    public IReadOnlyList<Guid> CompanyScope => _companyScope;

    public MembershipStatus Status { get; private set; }

    public bool IsActive => Status == MembershipStatus.Active;

    public static Result<Membership> Create(Guid id, Guid tenantId, Guid userId, IEnumerable<string>? roles, IEnumerable<Guid>? companyScope)
    {
        var roleList = NormalizeRoles(roles);
        if (roleList.IsFailure)
        {
            return roleList.Error;
        }

        var scope = NormalizeScope(companyScope);
        var scopeRule = CheckScope(roleList.Value, scope);
        if (scopeRule.IsFailure)
        {
            return scopeRule.Error;
        }

        var membership = new Membership(id, tenantId, userId, roleList.Value, scope);
        membership.Raise(new MembershipGranted(membership.Id, tenantId, userId, roleList.Value));
        return membership;
    }

    public IReadOnlySet<string> Permissions() => Identity.Roles.PermissionsFor(Roles, Identity.Roles.Tenant);

    /// <summary>Substitui papéis e âmbito de empresas. Uma membership revogada não muda.</summary>
    public Result ChangeAccess(IEnumerable<string>? roles, IEnumerable<Guid>? companyScope)
    {
        if (!IsActive)
        {
            return Result.Failure(IdentityErrors.MembershipRevoked);
        }

        var roleList = NormalizeRoles(roles);
        if (roleList.IsFailure)
        {
            return Result.Failure(roleList.Error);
        }

        var scope = NormalizeScope(companyScope);
        var scopeRule = CheckScope(roleList.Value, scope);
        if (scopeRule.IsFailure)
        {
            return scopeRule;
        }

        _roles = roleList.Value;
        _companyScope = scope;
        Raise(new MembershipAccessChanged(Id, TenantId, UserId, _roles));
        return Result.Success();
    }

    /// <summary>Retira o acesso ao tenant. A conta do utilizador mantém-se (pode ter outros tenants).</summary>
    public Result Revoke()
    {
        if (!IsActive)
        {
            return Result.Failure(IdentityErrors.MembershipRevoked);
        }

        Status = MembershipStatus.Revoked;
        Raise(new MembershipRevoked(Id, TenantId, UserId));
        return Result.Success();
    }

    private static Result<string[]> NormalizeRoles(IEnumerable<string>? roles)
    {
        var roleList = roles?.Select(r => r.Trim().ToUpperInvariant()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray() ?? [];
        if (roleList.Length == 0)
        {
            return IdentityErrors.RolesRequired;
        }

        if (roleList.Any(r => !Identity.Roles.Tenant.ContainsKey(r)))
        {
            return IdentityErrors.UnknownRole;
        }

        return roleList.Length > 1 ? IdentityErrors.SingleRole : roleList;
    }

    /// <summary>TENANT_ADMIN vê todas as empresas (sem âmbito); COMPANY_ADMIN só existe associado a empresas concretas.</summary>
    private static Result CheckScope(string[] roles, Guid[] scope)
    {
        if (roles.Contains(Identity.Roles.TenantAdmin, StringComparer.Ordinal) && scope.Length > 0)
        {
            return Result.Failure(IdentityErrors.AdminScopeNotAllowed);
        }

        if (roles.Contains(Identity.Roles.CompanyAdmin, StringComparer.Ordinal) && scope.Length == 0)
        {
            return Result.Failure(IdentityErrors.ManagerScopeRequired);
        }

        return Result.Success();
    }

    private static Guid[] NormalizeScope(IEnumerable<Guid>? companyScope) =>
        companyScope?.Where(c => c != Guid.Empty).Distinct().ToArray() ?? [];
}
