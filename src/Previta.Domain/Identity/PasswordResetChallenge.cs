using Previta.Domain.Common;

namespace Previta.Domain.Identity;

/// <summary>
/// Pedido de recuperação de password com código de uso único (OTP) enviado por email.
/// <para>
/// Fluxo: o código é emitido (<see cref="Issue"/>), o utilizador prova que o recebeu (<see cref="VerifyCode"/>) e recebe
/// um token de redefinição de curta duração, que é consumido ao gravar a nova password (<see cref="Consume"/>).
/// Só os hashes do código e do token são guardados.
/// </para>
/// </summary>
public sealed class PasswordResetChallenge : AggregateRoot
{
    private PasswordResetChallenge(Guid id, Guid userId, byte[] codeHash, DateTimeOffset now, TimeSpan codeLifetime)
        : base(id)
    {
        UserId = userId;
        CodeHash = codeHash;
        IssuedAt = now;
        CodeExpiresAt = now.Add(codeLifetime);
    }

    private PasswordResetChallenge()
    {
        CodeHash = [];
    }

    public Guid UserId { get; private set; }

    public byte[] CodeHash { get; private set; }

    public DateTimeOffset IssuedAt { get; private set; }

    public DateTimeOffset CodeExpiresAt { get; private set; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public byte[]? ResetTokenHash { get; private set; }

    public DateTimeOffset? ResetTokenExpiresAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public DateTimeOffset? InvalidatedAt { get; private set; }

    public static PasswordResetChallenge Issue(Guid id, Guid userId, byte[] codeHash, DateTimeOffset now, TimeSpan codeLifetime)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        if (codeHash.Length == 0)
        {
            throw new ArgumentException("O hash do código é obrigatório.", nameof(codeHash));
        }

        return new PasswordResetChallenge(id, userId, codeHash, now, codeLifetime);
    }

    /// <summary>O código ainda pode ser verificado: não expirou, não foi usado, nem esgotou as tentativas.</summary>
    public bool AcceptsCode(DateTimeOffset now, int maxAttempts) =>
        VerifiedAt is null && ConsumedAt is null && InvalidatedAt is null && CodeExpiresAt > now && FailedAttempts < maxAttempts;

    /// <summary>
    /// Regista o resultado da comparação do código. Se o código estiver certo, guarda o hash do token de redefinição.
    /// Cada falha conta para o limite de tentativas; ao atingi-lo, o pedido deixa de aceitar códigos.
    /// </summary>
    public Result VerifyCode(bool codeMatches, DateTimeOffset now, int maxAttempts, byte[] resetTokenHash, TimeSpan resetTokenLifetime)
    {
        ArgumentNullException.ThrowIfNull(resetTokenHash);

        if (!AcceptsCode(now, maxAttempts))
        {
            return Result.Failure(IdentityErrors.InvalidResetCode);
        }

        if (!codeMatches)
        {
            FailedAttempts++;
            return Result.Failure(IdentityErrors.InvalidResetCode);
        }

        VerifiedAt = now;
        ResetTokenHash = resetTokenHash;
        ResetTokenExpiresAt = now.Add(resetTokenLifetime);
        return Result.Success();
    }

    public bool AcceptsResetToken(DateTimeOffset now) =>
        VerifiedAt is not null && ConsumedAt is null && InvalidatedAt is null && ResetTokenExpiresAt > now;

    public Result Consume(DateTimeOffset now)
    {
        if (!AcceptsResetToken(now))
        {
            return Result.Failure(IdentityErrors.InvalidResetToken);
        }

        ConsumedAt = now;
        return Result.Success();
    }

    /// <summary>Anula o pedido (por exemplo, quando é pedido um código novo).</summary>
    public void Invalidate(DateTimeOffset now)
    {
        if (ConsumedAt is null && InvalidatedAt is null)
        {
            InvalidatedAt = now;
        }
    }
}
