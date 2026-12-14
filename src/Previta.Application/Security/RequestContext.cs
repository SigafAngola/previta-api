namespace Previta.Application.Security;

/// <summary>
/// Implementação por pedido (scoped) do <see cref="ITenantContext"/>. Preenchida uma única vez pela borda
/// (API ou job do Worker) e só de leitura a partir daí.
/// </summary>
public sealed class RequestContext : ITenantContext
{
    private static readonly IReadOnlySet<string> NoPermissions = new HashSet<string>();
    private bool _initialized;

    public bool IsAuthenticated => UserId is not null;

    public Guid? UserId { get; private set; }

    public Guid? SessionId { get; private set; }

    public Guid? TenantId { get; private set; }

    public Guid? MembershipId { get; private set; }

    public string? PlatformRole { get; private set; }

    public IReadOnlySet<string> Permissions { get; private set; } = NoPermissions;

    public IReadOnlyList<Guid> CompanyScope { get; private set; } = [];

    public void Initialize(
        Guid userId,
        Guid sessionId,
        Guid? tenantId,
        Guid? membershipId,
        IReadOnlySet<string> permissions,
        IReadOnlyList<Guid> companyScope,
        string? platformRole = null)
    {
        if (_initialized)
        {
            throw new InvalidOperationException("O contexto do pedido já foi inicializado.");
        }

        _initialized = true;
        UserId = userId;
        SessionId = sessionId;
        TenantId = tenantId;
        MembershipId = membershipId;
        Permissions = permissions;
        CompanyScope = companyScope;
        PlatformRole = platformRole;
    }
}
