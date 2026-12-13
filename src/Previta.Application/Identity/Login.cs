using FluentValidation;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

public sealed record LoginCommand(string? Email, string? Password, string? UserAgent);

public sealed record TokenPair(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId);

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.Password).NotEmpty().MaximumLength(1024);
    }
}

/// <summary>
/// Login com email e password. Respostas idênticas para utilizador inexistente, password errada,
/// conta bloqueada ou desactivada, para não revelar a existência de contas.
/// </summary>
public sealed class LoginHandler(
    IValidator<LoginCommand> validator,
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwords,
    IAccessTokenIssuer accessTokens,
    IRefreshTokenFactory refreshTokens,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    TimeProvider clock)
{
    public async Task<UseCaseResult<TokenPair>> HandleAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<TokenPair>.Invalid(validation.ToError());
        }

        var now = clock.GetUtcNow();
        var email = EmailAddress.Create(command.Email);
        var user = email.IsSuccess ? await users.GetByEmailAsync(email.Value, cancellationToken) : null;

        if (user is null)
        {
            passwords.SimulateVerify();
            await audit.WriteAsync(new AuditEntry("auth.login", AuditOutcomes.Failure, Reason: "credenciais inválidas"), cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        if (!user.CanSignIn(now))
        {
            passwords.SimulateVerify();
            await audit.WriteAsync(new AuditEntry("auth.login", AuditOutcomes.Denied, ActorUserId: user.Id, Reason: "conta bloqueada ou desactivada"), cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        if (!passwords.Verify(command.Password!, user.PasswordHash))
        {
            user.RecordFailedLogin(now, options.MaxFailedLogins, options.LockoutDuration);
            await unitOfWork.TrySaveChangesAsync(cancellationToken);
            await audit.WriteAsync(new AuditEntry("auth.login", AuditOutcomes.Failure, ActorUserId: user.Id, Reason: "password errada"), cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        user.RecordSuccessfulLogin(now);
        var session = Session.Start(Guid.CreateVersion7(), user.Id, now, options.SessionAbsoluteLifetime, command.UserAgent);
        var (raw, hash) = refreshTokens.Create();
        var refresh = session.IssueRefreshToken(Guid.CreateVersion7(), hash, now, options.RefreshTokenLifetime);
        sessions.Add(session);
        await unitOfWork.TrySaveChangesAsync(cancellationToken);

        await audit.WriteAsync(new AuditEntry("auth.login", AuditOutcomes.Success, ActorUserId: user.Id, ResourceType: "session", ResourceId: session.Id), cancellationToken);

        var access = accessTokens.Issue(user, session, now);
        return UseCaseResult<TokenPair>.Success(new TokenPair(access.Value, access.ExpiresAt, raw, refresh.ExpiresAt, session.Id));
    }
}
