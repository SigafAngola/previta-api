using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Previta.Application.Identity;
using Previta.Domain.Identity;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Cria o primeiro PLATFORM_SUPER_ADMIN a partir de variáveis de ambiente (Bootstrap:AdminEmail e
/// Bootstrap:AdminPassword), só se ainda não existir nenhum utilizador com esse email. Corre no migrator.
/// </summary>
public sealed partial class PlatformAdminSeeder(PrevitaDbContext db, IPasswordHasher passwords, AuthOptions options, ILogger<PlatformAdminSeeder> logger)
{
    public async Task SeedAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            LogSkipped(logger);
            return;
        }

        if (password.Length < options.MinPasswordLength)
        {
            throw new InvalidOperationException($"Bootstrap:AdminPassword tem de ter pelo menos {options.MinPasswordLength} caracteres.");
        }

        var address = EmailAddress.Create(email);
        if (address.IsFailure)
        {
            throw new InvalidOperationException("Bootstrap:AdminEmail é inválido.");
        }

        if (await db.Users.AnyAsync(u => u.Email == address.Value, cancellationToken))
        {
            LogExists(logger);
            return;
        }

        var user = User.Create(Guid.CreateVersion7(), email, "Administrador PREVITA", passwords.Hash(password)).Value;
        user.GrantPlatformRole(Roles.PlatformSuperAdmin);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        LogCreated(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap do administrador de plataforma não configurado; nada a fazer")]
    private static partial void LogSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Administrador de plataforma já existe; nada a fazer")]
    private static partial void LogExists(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Administrador de plataforma criado")]
    private static partial void LogCreated(ILogger logger);
}
