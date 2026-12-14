using System.Security.Cryptography;
using FluentValidation;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

public sealed record RequestPasswordResetCommand(string? Email);

public sealed record VerifyPasswordResetCodeCommand(string? Email, string? Code);

public sealed record ResetPasswordCommand(string? ResetToken, string? NewPassword);

/// <summary>Resposta ao pedido de código: igual quer a conta exista quer não.</summary>
public sealed record PasswordResetRequested(int CodeLength, int CodeExpiresInSeconds);

/// <summary>Token de uso único para gravar a nova password, devolvido depois de o código ser confirmado.</summary>
public sealed record PasswordResetToken(string ResetToken, DateTimeOffset ExpiresAt);

public sealed class RequestPasswordResetValidator : AbstractValidator<RequestPasswordResetCommand>
{
    public RequestPasswordResetValidator()
    {
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
    }
}

public sealed class VerifyPasswordResetCodeValidator : AbstractValidator<VerifyPasswordResetCodeCommand>
{
    public VerifyPasswordResetCodeValidator(PasswordResetOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.Code).NotEmpty().Length(options.CodeLength).Matches("^[0-9]+$").WithMessage("O código tem só algarismos.");
    }
}

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(c => c.ResetToken).NotEmpty().MaximumLength(200);
        RuleFor(c => c.NewPassword).NotEmpty().MinimumLength(options.MinPasswordLength).MaximumLength(1024);
    }
}

/// <summary>
/// Recuperação de password por código OTP enviado por email (ADR-022), em três passos:
/// pedir o código, confirmar o código (devolve um token de redefinição) e gravar a nova password.
/// <para>
/// Nenhum passo revela se o email tem conta: o pedido responde sempre 202 e um código errado ou de um email
/// desconhecido dá o mesmo erro. Ao gravar a nova password, todas as sessões do utilizador terminam.
/// </para>
/// </summary>
public sealed class PasswordResetHandlers(
    IValidator<RequestPasswordResetCommand> requestValidator,
    IValidator<VerifyPasswordResetCodeCommand> verifyValidator,
    IValidator<ResetPasswordCommand> resetValidator,
    IUserRepository users,
    IPasswordResetRepository challenges,
    ISessionRepository sessions,
    IOneTimeCodeFactory codes,
    IRefreshTokenFactory tokens,
    IPasswordHasher passwords,
    IIdentityEmails emails,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    PasswordResetOptions options,
    TimeProvider clock)
{
    private const string Resource = "password_reset";

    public async Task<UseCaseResult<PasswordResetRequested>> RequestAsync(RequestPasswordResetCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await requestValidator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<PasswordResetRequested>.Invalid(validation.ToError());
        }

        var accepted = UseCaseResult<PasswordResetRequested>.Success(
            new PasswordResetRequested(options.CodeLength, (int)options.CodeLifetime.TotalSeconds));

        var now = clock.GetUtcNow();
        var email = EmailAddress.Create(command.Email);
        var user = email.IsSuccess ? await users.GetByEmailAsync(email.Value, cancellationToken) : null;

        if (user is null || user.Status != UserStatus.Active)
        {
            await audit.WriteAsync(new AuditEntry("auth.password_reset.requested", AuditOutcomes.Denied, ActorUserId: user?.Id, Reason: user is null ? "email sem conta" : "conta desactivada"), cancellationToken);
            return accepted;
        }

        var open = await challenges.ListOpenForUserAsync(user.Id, cancellationToken);

        // Anti-abuso: dentro do intervalo mínimo não se envia outro email, mas a resposta é a mesma.
        if (open.Any(c => c.IssuedAt.Add(options.ResendCooldown) > now))
        {
            await audit.WriteAsync(new AuditEntry("auth.password_reset.requested", AuditOutcomes.Denied, ActorUserId: user.Id, ResourceType: Resource, Reason: "pedido repetido dentro do intervalo mínimo"), cancellationToken);
            return accepted;
        }

        foreach (var previous in open)
        {
            previous.Invalidate(now);
        }

        var id = Guid.CreateVersion7();
        var (code, codeHash) = codes.Create(id, options.CodeLength);
        challenges.Add(PasswordResetChallenge.Issue(id, user.Id, codeHash, now, options.CodeLifetime));
        await unitOfWork.TrySaveChangesAsync(cancellationToken);

        await emails.SendPasswordResetCodeAsync(new PasswordResetCodeEmail(user.Email.Value, user.DisplayName, code, options.CodeLifetime), cancellationToken);
        await audit.WriteAsync(new AuditEntry("auth.password_reset.requested", AuditOutcomes.Success, ActorUserId: user.Id, ResourceType: Resource, ResourceId: id), cancellationToken);
        return accepted;
    }

    public async Task<UseCaseResult<PasswordResetToken>> VerifyCodeAsync(VerifyPasswordResetCodeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await verifyValidator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<PasswordResetToken>.Invalid(validation.ToError());
        }

        var now = clock.GetUtcNow();
        var email = EmailAddress.Create(command.Email);
        var user = email.IsSuccess ? await users.GetByEmailAsync(email.Value, cancellationToken) : null;
        var challenge = user is null ? null : await challenges.GetLatestForUserAsync(user.Id, cancellationToken);

        if (user is null || challenge is null)
        {
            await audit.WriteAsync(new AuditEntry("auth.password_reset.code_verified", AuditOutcomes.Failure, ActorUserId: user?.Id, Reason: "sem pedido activo"), cancellationToken);
            return IdentityErrors.InvalidResetCode;
        }

        var matches = CryptographicOperations.FixedTimeEquals(codes.Hash(challenge.Id, command.Code!), challenge.CodeHash);
        var (rawToken, tokenHash) = tokens.Create();
        var verified = challenge.VerifyCode(matches, now, options.MaxCodeAttempts, tokenHash, options.ResetTokenLifetime);
        await unitOfWork.TrySaveChangesAsync(cancellationToken);

        if (verified.IsFailure)
        {
            await audit.WriteAsync(new AuditEntry("auth.password_reset.code_verified", AuditOutcomes.Failure, ActorUserId: user.Id, ResourceType: Resource, ResourceId: challenge.Id, Reason: matches ? "pedido expirado ou esgotado" : "código errado"), cancellationToken);
            return verified.Error;
        }

        await audit.WriteAsync(new AuditEntry("auth.password_reset.code_verified", AuditOutcomes.Success, ActorUserId: user.Id, ResourceType: Resource, ResourceId: challenge.Id), cancellationToken);
        return UseCaseResult<PasswordResetToken>.Success(new PasswordResetToken(rawToken, challenge.ResetTokenExpiresAt!.Value));
    }

    public async Task<UseCaseResult<bool>> ResetAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await resetValidator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<bool>.Invalid(validation.ToError());
        }

        var now = clock.GetUtcNow();
        var challenge = await challenges.FindByResetTokenHashAsync(tokens.Hash(command.ResetToken!), cancellationToken);
        var user = challenge is null ? null : await users.GetByIdAsync(challenge.UserId, cancellationToken);

        if (challenge is null || user is null || user.Status != UserStatus.Active || challenge.Consume(now).IsFailure)
        {
            await audit.WriteAsync(new AuditEntry("auth.password_reset.completed", AuditOutcomes.Failure, ActorUserId: user?.Id, ResourceType: Resource, ResourceId: challenge?.Id, Reason: "token inválido ou expirado"), cancellationToken);
            return IdentityErrors.InvalidResetToken;
        }

        user.ResetPassword(passwords.Hash(command.NewPassword!));

        var active = await sessions.ListActiveForUserAsync(user.Id, now, cancellationToken);
        foreach (var session in active)
        {
            session.Revoke(SessionRevocationReason.PasswordReset, now);
        }

        await unitOfWork.TrySaveChangesAsync(cancellationToken);

        await emails.SendPasswordChangedAsync(new PasswordChangedEmail(user.Email.Value, user.DisplayName, now), cancellationToken);
        await audit.WriteAsync(new AuditEntry("auth.password_reset.completed", AuditOutcomes.Success, ActorUserId: user.Id, ResourceType: Resource, ResourceId: challenge.Id, Reason: $"{active.Count} sessões terminadas"), cancellationToken);
        return UseCaseResult<bool>.Success(true);
    }
}
