using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.RevokeSession;

internal sealed class RevokeSessionCommandHandler(ITenantContext context, SessionRevocation revocation) : ICommandHandler<RevokeSessionCommand, Unit>
{
    public Task<UseCaseResult<Unit>> HandleAsync(RevokeSessionCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return context.UserId is { } userId
            ? revocation.RevokeOwnAsync(userId, request.SessionId, SessionRevocationReason.RevokedByUser, cancellationToken)
            : Task.FromResult(UseCaseResult<Unit>.Failure(AccessErrors.Unauthenticated));
    }
}
