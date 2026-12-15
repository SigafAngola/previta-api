using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Seeder de produção (ADR-022): garante que o utilizador de Bootstrap:AdminEmail existe e é PLATFORM_SUPER_ADMIN.
/// Não cria organizações nem outros dados de negócio: são criados na aplicação (área da plataforma ou registo).
/// Nunca altera a password de uma conta existente. Idempotente; corre no migrator.
/// </summary>
public sealed partial class BootstrapSeeder(PrevitaDbContext db, IPasswordHasher passwords, AuthOptions options, ILogger<BootstrapSeeder> logger)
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

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == address.Value, cancellationToken);
        if (user is not null
            && (user.PlatformRole is not null || await db.Memberships.IgnoreQueryFilters().AnyAsync(m => m.UserId == user.Id, cancellationToken)))
        {
            // Já é administrador de plataforma, ou é uma conta de organização: não se lhe dá a plataforma.
            LogExists(logger);
            return;
        }

        if (user is null)
        {
            user = User.Create(Guid.CreateVersion7(), email, "Administrador", passwords.Hash(password)).Value;
            db.Users.Add(user);
        }

        // Pode registar organizações, gerir os preços e os pedidos de licença.
        user.GrantPlatformRole(Roles.PlatformSuperAdmin);
        await db.SaveChangesAsync(cancellationToken);
        LogCreated(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap do administrador não configurado; nada a fazer")]
    private static partial void LogSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "O administrador de plataforma já existe; nada a fazer")]
    private static partial void LogExists(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Administrador de plataforma criado")]
    private static partial void LogCreated(ILogger logger);
}
