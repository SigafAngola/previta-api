using Previta.Domain.Common;

namespace Previta.Domain.Identity;

/// <summary>
/// Sessão de login = família de refresh tokens. Cada refresh consome o token actual e emite outro na mesma família.
/// Reutilizar um token já consumido revoga a família inteira (detecção de roubo).
/// </summary>
public sealed class Session : AggregateRoot
{
    public const int UserAgentMaxLength = 300;

    private readonly List<RefreshToken> _tokens = [];

    private Session(Guid id, Guid userId, DateTimeOffset createdAt, DateTimeOffset expiresAt, string? userAgent)
        : base(id)
    {
        UserId = userId;
        StartedAt = createdAt;
        ExpiresAt = expiresAt;
        LastUsedAt = createdAt;
        UserAgent = userAgent is { Length: > UserAgentMaxLength } ? userAgent[..UserAgentMaxLength] : userAgent;
    }

    private Session()
    {
    }

    public Guid UserId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Fim absoluto da sessão: nenhum refresh a prolonga para além desta data.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset LastUsedAt { get; private set; }

    public string? UserAgent { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public SessionRevocationReason? RevocationReason { get; private set; }

    public IReadOnlyCollection<RefreshToken> Tokens => _tokens.AsReadOnly();

    public static Session Start(Guid id, Guid userId, DateTimeOffset now, TimeSpan absoluteLifetime, string? userAgent) =>
        new(id, userId, now, now.Add(absoluteLifetime), userAgent);

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public RefreshToken IssueRefreshToken(Guid tokenId, byte[] tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        var expires = now.Add(lifetime);
        var token = new RefreshToken(tokenId, Id, tokenHash, now, expires < ExpiresAt ? expires : ExpiresAt);
        _tokens.Add(token);
        LastUsedAt = now;
        return token;
    }

    public void Revoke(SessionRevocationReason reason, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevocationReason = reason;
    }
}

public enum SessionRevocationReason
{
    Logout,
    LogoutAll,
    RevokedByUser,
    RefreshTokenReuse,
    UserDisabled,
    PasswordReset,
    PasswordChanged,
}

/// <summary>
/// Refresh token opaco. Só o hash SHA-256 é guardado; o valor em claro sai uma vez para o cliente.
/// </summary>
public sealed class RefreshToken : Entity
{
    internal RefreshToken(Guid id, Guid sessionId, byte[] tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
        : base(id)
    {
        SessionId = sessionId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    private RefreshToken()
    {
        TokenHash = [];
    }

    public Guid SessionId { get; private set; }

#pragma warning disable CA1819 // Hash binário mapeado para bytea.
    public byte[] TokenHash { get; private set; }
#pragma warning restore CA1819

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }
}
