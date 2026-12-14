using Previta.Domain.Common;

namespace Previta.Domain.Identity;

public enum UserStatus
{
    Active,
    Disabled,
}

/// <summary>
/// Pessoa que se autentica. Pode ter memberships em várias organizações; o acesso vem sempre de uma membership.
/// </summary>
public sealed class User : AggregateRoot
{
    public const int DisplayNameMaxLength = 200;

    private User(Guid id, EmailAddress email, string displayName, string passwordHash)
        : base(id)
    {
        Email = email;
        DisplayName = displayName;
        PasswordHash = passwordHash;
        Status = UserStatus.Active;
    }

    private User()
    {
        Email = null!;
        DisplayName = string.Empty;
        PasswordHash = string.Empty;
    }

    public EmailAddress Email { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public UserStatus Status { get; private set; }

    /// <summary>Papel de plataforma (equipa PREVITA), separado das memberships; nunca dá acesso clínico.</summary>
    public string? PlatformRole { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public static Result<User> Create(Guid id, string? email, string? displayName, string passwordHash)
    {
        var emailResult = EmailAddress.Create(email);
        if (emailResult.IsFailure)
        {
            return emailResult.Error;
        }

        var name = displayName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > DisplayNameMaxLength)
        {
            return IdentityErrors.DisplayNameInvalid;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        var user = new User(id, emailResult.Value, name, passwordHash);
        user.Raise(new UserRegistered(user.Id));
        return user;
    }

    public bool CanSignIn(DateTimeOffset now) =>
        Status == UserStatus.Active && (LockedUntil is null || LockedUntil <= now);

    /// <summary>
    /// Regista uma tentativa falhada. Ao atingir o limite, bloqueia a conta durante o período indicado.
    /// </summary>
    public void RecordFailedLogin(DateTimeOffset now, int maxAttempts, TimeSpan lockoutDuration)
    {
        if (LockedUntil is not null && LockedUntil <= now)
        {
            FailedLoginCount = 0;
            LockedUntil = null;
        }

        FailedLoginCount++;
        if (FailedLoginCount >= maxAttempts)
        {
            LockedUntil = now.Add(lockoutDuration);
        }
    }

    public void RecordSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginCount = 0;
        LockedUntil = null;
        LastLoginAt = now;
    }

    public void ChangePasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
        Raise(new UserPasswordChanged(Id));
    }

    /// <summary>Nova password definida pelo próprio utilizador (recuperação): desbloqueia a conta.</summary>
    public void ResetPassword(string passwordHash)
    {
        ChangePasswordHash(passwordHash);
        FailedLoginCount = 0;
        LockedUntil = null;
    }

    public Result GrantPlatformRole(string role)
    {
        if (!Roles.Platform.ContainsKey(role))
        {
            return Result.Failure(IdentityErrors.UnknownRole);
        }

        PlatformRole = role;
        return Result.Success();
    }

    public void Disable() => Status = UserStatus.Disabled;
}
