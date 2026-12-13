using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

public sealed record SessionDto(Guid Id, DateTimeOffset StartedAt, DateTimeOffset LastUsedAt, DateTimeOffset ExpiresAt, string? UserAgent, bool Current);

/// <summary>
/// Gestão das sessões do próprio utilizador: listar, terminar a actual, uma específica ou todas.
/// O access token de uma sessão revogada deixa de ser aceite no pedido seguinte.
/// </summary>
public sealed class SessionHandlers(
    ITenantContext context,
    ISessionRepository sessions,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<UseCaseResult<IReadOnlyList<SessionDto>>> ListAsync(CancellationToken cancellationToken)
    {
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var list = await sessions.ListActiveForUserAsync(userId, clock.GetUtcNow(), cancellationToken);
        return UseCaseResult<IReadOnlyList<SessionDto>>.Success(
            list.Select(s => new SessionDto(s.Id, s.StartedAt, s.LastUsedAt, s.ExpiresAt, s.UserAgent, s.Id == context.SessionId)).ToList());
    }

    public Task<UseCaseResult<bool>> LogoutAsync(CancellationToken cancellationToken) =>
        context.SessionId is { } current
            ? RevokeAsync(current, SessionRevocationReason.Logout, cancellationToken)
            : Task.FromResult(UseCaseResult<bool>.Failure(AccessErrors.Unauthenticated));

    public Task<UseCaseResult<bool>> RevokeAsync(Guid sessionId, CancellationToken cancellationToken) =>
        RevokeAsync(sessionId, SessionRevocationReason.RevokedByUser, cancellationToken);

    public async Task<UseCaseResult<int>> LogoutAllAsync(CancellationToken cancellationToken)
    {
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var now = clock.GetUtcNow();
        var active = await sessions.ListActiveForUserAsync(userId, now, cancellationToken);
        foreach (var session in active)
        {
            session.Revoke(SessionRevocationReason.LogoutAll, now);
        }

        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditEntry("auth.logout_all", AuditOutcomes.Success, ActorUserId: userId), cancellationToken);
        return UseCaseResult<int>.Success(active.Count);
    }

    private async Task<UseCaseResult<bool>> RevokeAsync(Guid sessionId, SessionRevocationReason reason, CancellationToken cancellationToken)
    {
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var session = await sessions.GetAsync(sessionId, cancellationToken);

        // Sessões de outros utilizadores respondem 404, como se não existissem (anti-IDOR).
        if (session is null || session.UserId != userId)
        {
            return IdentityErrors.SessionNotFound;
        }

        session.Revoke(reason, clock.GetUtcNow());
        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditEntry("auth.session_revoked", AuditOutcomes.Success, ActorUserId: userId, ResourceType: "session", ResourceId: sessionId, Reason: reason.ToString()), cancellationToken);
        return UseCaseResult<bool>.Success(true);
    }
}
