using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.Login;

/// <summary>
/// Login com email e password. Respostas idênticas para utilizador inexistente, password errada,
/// conta bloqueada ou desactivada, para não revelar a existência de contas.
/// </summary>
internal sealed class LoginCommandHandler(
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwords,
    IAccessTokenIssuer accessTokens,
    IRefreshTokenFactory refreshTokens,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    TimeProvider clock) : ICommandHandler<LoginCommand, TokenPair>
{
    private const string AuditAction = "auth.login";

    public async Task<UseCaseResult<TokenPair>> HandleAsync(LoginCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = clock.GetUtcNow();
        var email = EmailAddress.Create(request.Email);
        var user = email.IsSuccess ? await users.GetByEmailAsync(email.Value, cancellationToken) : null;

        if (user is null)
        {
            passwords.SimulateVerify();
            await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Failure, Reason: "email sem conta"), cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        if (!user.CanSignIn(now))
        {
            passwords.SimulateVerify();
            await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Denied, ActorUserId: user.Id, Reason: "conta bloqueada ou desactivada"), cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        if (!passwords.Verify(request.Password!, user.PasswordHash))
        {
            user.RecordFailedLogin(now, options.MaxFailedLogins, options.LockoutDuration);
            await unitOfWork.TrySaveChangesAsync(cancellationToken);
            await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Failure, ActorUserId: user.Id, Reason: "password errada"), cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        user.RecordSuccessfulLogin(now);
        var session = Session.Start(Guid.CreateVersion7(), user.Id, now, options.SessionAbsoluteLifetime, request.UserAgent);
        var (raw, hash) = refreshTokens.Create();
        var refresh = session.IssueRefreshToken(Guid.CreateVersion7(), hash, now, options.RefreshTokenLifetime);
        sessions.Add(session);
        await unitOfWork.TrySaveChangesAsync(cancellationToken);

        await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Success, ActorUserId: user.Id, ResourceType: "session", ResourceId: session.Id), cancellationToken);

        var access = accessTokens.Issue(user, session, now);
        return UseCaseResult<TokenPair>.Success(new TokenPair(access.Value, access.ExpiresAt, raw, refresh.ExpiresAt, session.Id));
    }
}
