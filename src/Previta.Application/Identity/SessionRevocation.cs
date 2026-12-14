using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

/// <summary>
/// Serviço de aplicação partilhado por <c>Logout</c> e <c>RevokeSession</c>: termina uma sessão do próprio
/// utilizador. O access token dessa sessão deixa de ser aceite no pedido seguinte.
/// </summary>
internal sealed class SessionRevocation(ISessionRepository sessions, IAuditWriter audit, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<UseCaseResult<Unit>> RevokeOwnAsync(Guid userId, Guid sessionId, SessionRevocationReason reason, CancellationToken cancellationToken)
    {
        var session = await sessions.GetAsync(sessionId, cancellationToken);

        // Sessões de outros utilizadores respondem 404, como se não existissem (anti-IDOR).
        if (session is null || session.UserId != userId)
        {
            return IdentityErrors.SessionNotFound;
        }

        session.Revoke(reason, clock.GetUtcNow());
        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditEntry("auth.session_revoked", AuditOutcomes.Success, ActorUserId: userId, ResourceType: "session", ResourceId: sessionId, Reason: reason.ToString()),
            cancellationToken);
        return UseCaseResult<Unit>.Success(Unit.Value);
    }
}
