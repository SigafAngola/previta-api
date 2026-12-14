using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Identity.ListSessions;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(PrevitaDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public void Add(User user) => db.Users.Add(user);
}

/// <summary>
/// Ignora o filtro global de tenant de forma deliberada: a resolução do tenant precisa das memberships do
/// utilizador antes de haver tenant activo. Cada consulta filtra explicitamente por utilizador ou tenant.
/// </summary>
internal sealed class MembershipRepository(PrevitaDbContext db) : IMembershipRepository
{
    public async Task<IReadOnlyList<Membership>> ListActiveForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<Membership?> GetActiveAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken) =>
        db.Memberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.TenantId == tenantId && m.Status == MembershipStatus.Active, cancellationToken);

    public Task<Membership?> GetInTenantAsync(Guid tenantId, Guid membershipId, CancellationToken cancellationToken) =>
        db.Memberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == membershipId, cancellationToken);

    public Task<bool> ExistsAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken) =>
        db.Memberships.IgnoreQueryFilters().AnyAsync(m => m.UserId == userId && m.TenantId == tenantId, cancellationToken);

    public async Task<PagedResult<MemberView>> ListForTenantAsync(Guid tenantId, MemberListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows =
            from m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
            join u in db.Users.AsNoTracking() on m.UserId equals u.Id
            where m.TenantId == tenantId
            select new MemberRow { Membership = m, Email = u.Email, DisplayName = u.DisplayName, CreatedAt = m.CreatedAt, Id = m.Id };

        if (query.Status is { } status)
        {
            rows = rows.Where(r => r.Membership.Status == status);
        }

        if (query.WithinScope is { Count: > 0 } within)
        {
            // Âmbito não vazio e contido no de quem pede (array <@ array no PostgreSQL).
            var allowed = within.ToArray();
            rows = rows.Where(r => EF.Property<Guid[]>(r.Membership, "_companyScope").Length > 0
                && EF.Property<Guid[]>(r.Membership, "_companyScope").All(c => allowed.Contains(c)));
        }

        if (query.Role is { } role)
        {
            rows = rows.Where(r => EF.Property<string[]>(r.Membership, "_roles").Contains(role));
        }

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            rows = rows.Where(r => EF.Functions.ILike(r.DisplayName, pattern) || EF.Functions.ILike((string)(object)r.Email, pattern));
        }

        var sorted = query.Page.Sort.Field switch
        {
            MemberSorting.Email => query.Page.Sort.Descending ? rows.OrderByDescending(r => r.Email) : rows.OrderBy(r => r.Email),
            MemberSorting.CreatedAt => query.Page.Sort.Descending ? rows.OrderByDescending(r => r.CreatedAt) : rows.OrderBy(r => r.CreatedAt),
            _ => query.Page.Sort.Descending ? rows.OrderByDescending(r => r.DisplayName) : rows.OrderBy(r => r.DisplayName),
        };

        var page = await sorted.ThenBy(r => r.Id).ToPagedAsync(query.Page, cancellationToken);
        return page.Map(r => new MemberView(r.Membership.Id, r.Membership.UserId, r.Email.Value, r.DisplayName, r.Membership.Roles, r.Membership.CompanyScope, r.Membership.Status.ToString(), r.Membership.Version));
    }

    private sealed class MemberRow
    {
        public required Membership Membership { get; init; }

        public required EmailAddress Email { get; init; }

        public required string DisplayName { get; init; }

        public DateTimeOffset CreatedAt { get; init; }

        public Guid Id { get; init; }
    }

    public void Add(Membership membership) => db.Memberships.Add(membership);
}

internal sealed class SessionRepository(PrevitaDbContext db) : ISessionRepository
{
    public Task<Session?> GetAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<Session>> ListActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastUsedAt)
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<Session>> ListActiveForUserAsync(
        Guid userId,
        DateTimeOffset now,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var query = db.Sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now);
        if (page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            query = query.Where(s => s.UserAgent != null && EF.Functions.ILike(s.UserAgent, pattern));
        }

        var fields = new Dictionary<string, System.Linq.Expressions.Expression<Func<Session, object?>>>(StringComparer.Ordinal)
        {
            [SessionSorting.StartedAt] = session => session.StartedAt,
            [SessionSorting.LastUsedAt] = session => session.LastUsedAt,
            [SessionSorting.ExpiresAt] = session => session.ExpiresAt,
        };
        var ordered = query.OrderBySpec(page.Sort, fields, session => session.Id);
        return await ordered.ToPagedAsync(page, cancellationToken);
    }

    public async Task<(RefreshToken Token, Session Session)?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken)
    {
        var token = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        if (token is null)
        {
            return null;
        }

        var session = await db.Sessions.FirstAsync(s => s.Id == token.SessionId, cancellationToken);
        return (token, session);
    }

    public async Task<bool> TryConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var updated = await db.RefreshTokens
            .Where(t => t.Id == tokenId && t.ConsumedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.ConsumedAt, now), cancellationToken);
        return updated == 1;
    }

    public void Add(Session session) => db.Sessions.Add(session);
}

internal sealed class PasswordResetRepository(PrevitaDbContext db) : IPasswordResetRepository
{
    public async Task<IReadOnlyList<PasswordResetChallenge>> ListOpenForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.PasswordResetChallenges
            .Where(c => c.UserId == userId && c.ConsumedAt == null && c.InvalidatedAt == null)
            .ToListAsync(cancellationToken);

    public Task<PasswordResetChallenge?> GetLatestForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.PasswordResetChallenges
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IssuedAt)
            .ThenByDescending(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<PasswordResetChallenge?> FindByResetTokenHashAsync(byte[] resetTokenHash, CancellationToken cancellationToken) =>
        db.PasswordResetChallenges.FirstOrDefaultAsync(c => c.ResetTokenHash == resetTokenHash, cancellationToken);

    public void Add(PasswordResetChallenge challenge) => db.PasswordResetChallenges.Add(challenge);
}
