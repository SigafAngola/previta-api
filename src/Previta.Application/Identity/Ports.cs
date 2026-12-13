using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken cancellationToken);

    void Add(User user);
}

/// <summary>
/// Memberships são lidas antes de existir tenant activo (para o resolver), por isso este repositório
/// filtra explicitamente por utilizador ou tenant em cada método, sem depender do filtro global.
/// </summary>
public interface IMembershipRepository
{
    Task<IReadOnlyList<Membership>> ListActiveForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<Membership?> GetActiveAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);

    Task<PagedResult<MemberView>> ListForTenantAsync(Guid tenantId, MemberListQuery query, CancellationToken cancellationToken);

    void Add(Membership membership);
}

public sealed record MemberView(Guid MembershipId, Guid UserId, string Email, string DisplayName, IReadOnlyList<string> Roles, IReadOnlyList<Guid> CompanyScope, string Status);

/// <summary>Filtros da listagem de membros, além de paginação, ordenação e pesquisa (q = nome ou email).</summary>
public sealed record MemberListQuery(PageRequest Page, string? Role, MembershipStatus? Status);

public static class MemberSorting
{
    public const string DisplayName = "displayName";
    public const string Email = "email";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { DisplayName, Email, CreatedAt }, DisplayName);
}

public interface ISessionRepository
{
    Task<Session?> GetAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Session>> ListActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Procura o token pelo hash e devolve-o com a respectiva sessão.</summary>
    Task<(RefreshToken Token, Session Session)?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Marca o token como consumido de forma atómica. Devolve <c>false</c> se já tinha sido consumido
    /// (pedido concorrente ou reutilização).
    /// </summary>
    Task<bool> TryConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Session session);
}

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string hash);

    /// <summary>Gasta o mesmo tempo que uma verificação real, para não revelar se o utilizador existe.</summary>
    void SimulateVerify();
}

public interface IAccessTokenIssuer
{
    AccessToken Issue(User user, Session session, DateTimeOffset now);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public interface IRefreshTokenFactory
{
    (string RawToken, byte[] Hash) Create();

    byte[] Hash(string rawToken);
}

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(10);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(1);

    public TimeSpan SessionAbsoluteLifetime { get; set; } = TimeSpan.FromDays(14);

    public int MaxFailedLogins { get; set; } = 5;

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    public int MinPasswordLength { get; set; } = 12;
}

public interface IPasswordResetRepository
{
    /// <summary>Pedidos do utilizador ainda não consumidos nem anulados (podem estar expirados).</summary>
    Task<IReadOnlyList<PasswordResetChallenge>> ListOpenForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>O pedido mais recente do utilizador, qualquer que seja o estado.</summary>
    Task<PasswordResetChallenge?> GetLatestForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<PasswordResetChallenge?> FindByResetTokenHashAsync(byte[] resetTokenHash, CancellationToken cancellationToken);

    void Add(PasswordResetChallenge challenge);
}

/// <summary>Códigos numéricos de uso único (OTP). Só o hash, ligado ao id do pedido, é guardado.</summary>
public interface IOneTimeCodeFactory
{
    (string Code, byte[] Hash) Create(Guid challengeId, int length);

    byte[] Hash(Guid challengeId, string code);
}

/// <summary>Emails transaccionais da identidade. O envio é assíncrono: a chamada só põe o email na fila.</summary>
public interface IIdentityEmails
{
    Task SendPasswordResetCodeAsync(PasswordResetCodeEmail email, CancellationToken cancellationToken);

    Task SendPasswordChangedAsync(PasswordChangedEmail email, CancellationToken cancellationToken);
}

public sealed record PasswordResetCodeEmail(string To, string DisplayName, string Code, TimeSpan ValidFor);

public sealed record PasswordChangedEmail(string To, string DisplayName, DateTimeOffset ChangedAt);

public sealed class PasswordResetOptions
{
    public const string SectionName = "Auth:PasswordReset";

    public int CodeLength { get; set; } = 6;

    public TimeSpan CodeLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Tentativas erradas por código; ao atingir o limite é preciso pedir outro código.</summary>
    public int MaxCodeAttempts { get; set; } = 5;

    /// <summary>Validade do token devolvido depois de confirmar o código, para gravar a nova password.</summary>
    public TimeSpan ResetTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Intervalo mínimo entre dois emails de código para a mesma conta.</summary>
    public TimeSpan ResendCooldown { get; set; } = TimeSpan.FromSeconds(60);
}
