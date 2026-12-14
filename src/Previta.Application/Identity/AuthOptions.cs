namespace Previta.Application.Identity;

/// <summary>Política de autenticação (secção <c>Auth</c> da configuração).</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(10);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(1);

    public TimeSpan SessionAbsoluteLifetime { get; set; } = TimeSpan.FromDays(14);

    public int MaxFailedLogins { get; set; } = 5;

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    public int MinPasswordLength { get; set; } = 12;

    /// <summary>
    /// Registo público (POST /auth/register): qualquer visitante cria uma organização e fica ADMIN dela.
    /// Desligado por omissão: só se liga quando o produto aceitar clientes em self-service (ADR-022).
    /// </summary>
    public bool PublicRegistrationEnabled { get; set; }
}
