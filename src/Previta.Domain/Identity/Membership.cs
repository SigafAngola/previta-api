using Previta.Domain.Common;

namespace Previta.Domain.Identity;

public enum MembershipStatus
{
    Active,
    Revoked,
}

/// <summary>
/// Ligação de um utilizador a um tenant, com papéis e âmbito (ABAC). O RH de uma empresa cliente tem
/// membership no tenant do prestador com <see cref="CompanyScope"/> limitado à sua empresa (ADR-004).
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
        var roleList = roles?.Select(r => r.Trim().ToUpperInvariant()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray() ?? [];
        if (roleList.Length == 0)
        {
            return IdentityErrors.RolesRequired;
        }

        // Só papéis de tenant: papéis de plataforma nunca entram por uma membership.
        if (roleList.Any(r => !Identity.Roles.Tenant.ContainsKey(r)))
        {
            return IdentityErrors.UnknownRole;
        }

        var scope = companyScope?.Where(c => c != Guid.Empty).Distinct().ToArray() ?? [];
        return new Membership(id, tenantId, userId, roleList, scope);
    }

    public IReadOnlySet<string> Permissions() => Identity.Roles.PermissionsFor(Roles, Identity.Roles.Tenant);

    public void Revoke() => Status = MembershipStatus.Revoked;
}
