using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.LogoutAll;

internal sealed class LogoutAllCommandHandler(
    ITenantContext context,
    ISessionRepository sessions,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<LogoutAllCommand, int>
{
    public async Task<UseCaseResult<int>> HandleAsync(LogoutAllCommand request, CancellationToken cancellationToken)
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
}
