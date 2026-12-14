using Previta.Domain.Identity;

namespace Previta.Application.Identity.Ports;

public interface IPasswordResetRepository
{
    /// <summary>Pedidos do utilizador ainda não consumidos nem anulados (podem estar expirados).</summary>
    Task<IReadOnlyList<PasswordResetChallenge>> ListOpenForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>O pedido mais recente do utilizador, qualquer que seja o estado.</summary>
    Task<PasswordResetChallenge?> GetLatestForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<PasswordResetChallenge?> FindByResetTokenHashAsync(byte[] resetTokenHash, CancellationToken cancellationToken);

    void Add(PasswordResetChallenge challenge);
}

/// <summary>Códigos numéricos de uso único (OTP). Só o hash, ligado ao id do pedido, é guardado.</summary>
public interface IOneTimeCodeFactory
{
    (string Code, byte[] Hash) Create(Guid challengeId, int length);

    byte[] Hash(Guid challengeId, string code);
}

/// <summary>Emails transaccionais da identidade. O envio é assíncrono: a chamada só põe o email na fila.</summary>
public interface IIdentityEmails
{
    Task SendPasswordResetCodeAsync(PasswordResetCodeEmail email, CancellationToken cancellationToken);

    Task SendPasswordChangedAsync(PasswordChangedEmail email, CancellationToken cancellationToken);
}

public sealed record PasswordResetCodeEmail(string To, string DisplayName, string Code, TimeSpan ValidFor);

public sealed record PasswordChangedEmail(string To, string DisplayName, DateTimeOffset ChangedAt);

public sealed class PasswordResetOptions
{
    public const string SectionName = "Auth:PasswordReset";

    public int CodeLength { get; set; } = 6;

    public TimeSpan CodeLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Tentativas erradas por código; ao atingir o limite é preciso pedir outro código.</summary>
    public int MaxCodeAttempts { get; set; } = 5;

    /// <summary>Validade do token devolvido depois de confirmar o código, para gravar a nova password.</summary>
    public TimeSpan ResetTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Intervalo mínimo entre dois emails de código para a mesma conta.</summary>
    public TimeSpan ResendCooldown { get; set; } = TimeSpan.FromSeconds(60);
}
