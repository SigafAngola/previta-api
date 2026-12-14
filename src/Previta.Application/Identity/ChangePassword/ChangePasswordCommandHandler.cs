using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.ChangePassword;

internal sealed class ChangePasswordCommandHandler(
    ITenantContext context,
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwords,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<ChangePasswordCommand, Unit>
{
    private const string AuditAction = "auth.password_change";

    public async Task<UseCaseResult<Unit>> HandleAsync(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = context.UserId is { } userId ? await users.GetByIdAsync(userId, cancellationToken) : null;
        if (user is null)
        {
            return AccessErrors.Unauthenticated;
        }

        if (!passwords.Verify(request.CurrentPassword!, user.PasswordHash))
        {
            await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Failure, ActorUserId: user.Id, Reason: "password actual errada"), cancellationToken);
            return Invalid("CurrentPassword", IdentityErrors.CurrentPasswordInvalid.Message);
        }

        if (passwords.Verify(request.NewPassword!, user.PasswordHash))
        {
            return Invalid("NewPassword", IdentityErrors.PasswordUnchanged.Message);
        }

        user.ChangePasswordHash(passwords.Hash(request.NewPassword!));

        // Quem tinha a password antiga deixa de ter sessão: só fica a sessão de quem a mudou.
        var now = clock.GetUtcNow();
        var others = (await sessions.ListActiveForUserAsync(user.Id, now, cancellationToken)).Where(s => s.Id != context.SessionId).ToList();
        foreach (var session in others)
        {
            session.Revoke(SessionRevocationReason.PasswordChanged, now);
        }

        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditEntry(AuditAction, AuditOutcomes.Success, ActorUserId: user.Id, ResourceType: "user", ResourceId: user.Id, Reason: $"{others.Count} outras sessões terminadas"),
            cancellationToken);
        return UseCaseResult<Unit>.Success(Unit.Value);
    }

    private static UseCaseResult<Unit> Invalid(string field, string message) =>
        UseCaseResult<Unit>.Invalid(new ValidationError(new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] }));
}
