using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.RefreshSession;

/// <summary>
/// Rotação do refresh token: o token apresentado é consumido e substituído por outro na mesma sessão.
/// Um token já consumido indica roubo: a sessão inteira é revogada e fica um evento de segurança.
/// </summary>
internal sealed class RefreshSessionCommandHandler(
    IUserRepository users,
    ISessionRepository sessions,
    IAccessTokenIssuer accessTokens,
    IRefreshTokenFactory refreshTokens,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    TimeProvider clock) : ICommandHandler<RefreshSessionCommand, TokenPair>
{
    public const int MaxTokenLength = 200;

    public async Task<UseCaseResult<TokenPair>> HandleAsync(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.RefreshToken) || request.RefreshToken.Length > MaxTokenLength)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var now = clock.GetUtcNow();
        var found = await sessions.FindByTokenHashAsync(refreshTokens.Hash(request.RefreshToken), cancellationToken);
        if (found is null)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var (token, session) = found.Value;

        if (token.ConsumedAt is not null || !await sessions.TryConsumeAsync(token.Id, now, cancellationToken))
        {
            session.Revoke(SessionRevocationReason.RefreshTokenReuse, now);
            await unitOfWork.TrySaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                new AuditEntry("auth.refresh_token_reuse", AuditOutcomes.Denied, ActorUserId: session.UserId, ResourceType: "session", ResourceId: session.Id, Reason: "token já consumido; sessão revogada"),
                cancellationToken);
            return IdentityErrors.InvalidRefreshToken;
        }

        if (!session.IsActive(now) || token.ExpiresAt <= now)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var user = await users.GetByIdAsync(session.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            session.Revoke(SessionRevocationReason.UserDisabled, now);
            await unitOfWork.TrySaveChangesAsync(cancellationToken);
            return IdentityErrors.InvalidRefreshToken;
        }

        var (raw, hash) = refreshTokens.Create();
        var next = session.IssueRefreshToken(Guid.CreateVersion7(), hash, now, options.RefreshTokenLifetime);
        await unitOfWork.TrySaveChangesAsync(cancellationToken);

        var access = accessTokens.Issue(user, session, now);
        return UseCaseResult<TokenPair>.Success(new TokenPair(access.Value, access.ExpiresAt, raw, next.ExpiresAt, session.Id));
    }
}
