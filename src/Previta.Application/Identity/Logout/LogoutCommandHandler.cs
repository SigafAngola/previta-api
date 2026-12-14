using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.Logout;

internal sealed class LogoutCommandHandler(ITenantContext context, SessionRevocation revocation) : ICommandHandler<LogoutCommand, Unit>
{
    public Task<UseCaseResult<Unit>> HandleAsync(LogoutCommand request, CancellationToken cancellationToken) =>
        context is { UserId: { } userId, SessionId: { } sessionId }
            ? revocation.RevokeOwnAsync(userId, sessionId, SessionRevocationReason.Logout, cancellationToken)
            : Task.FromResult(UseCaseResult<Unit>.Failure(AccessErrors.Unauthenticated));
}
