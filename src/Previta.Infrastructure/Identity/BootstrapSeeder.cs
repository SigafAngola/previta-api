using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Domain.Billing;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Arranque (ADR-022): garante que o utilizador de Bootstrap:AdminEmail existe e é ADMIN de uma organização
/// (Bootstrap:OrganizationName). Cria o que faltar e nunca altera a password de uma conta existente.
/// Corre no migrator. Idempotente: se o utilizador já pertence a alguma organização, não faz nada.
/// </summary>
public sealed partial class BootstrapSeeder(PrevitaDbContext db, IPasswordHasher passwords, AuthOptions options, ILogger<BootstrapSeeder> logger)
{
    public const string DefaultOrganizationName = "Organização PreVita";
    private const int OperatorLicenseYears = 10;
    private const string SuffixAlphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    public async Task SeedAsync(string? email, string? password, string? organizationName, CancellationToken cancellationToken)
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
        if (user is not null && await db.Memberships.IgnoreQueryFilters().AnyAsync(m => m.UserId == user.Id, cancellationToken))
        {
            LogExists(logger);
            return;
        }

        if (user is null)
        {
            user = User.Create(Guid.CreateVersion7(), email, "Administrador", passwords.Hash(password)).Value;
            db.Users.Add(user);
        }

        // O administrador inicial é também PLATFORM_SUPER_ADMIN: pode registar outros tenants e gerir os preços.
        if (user.PlatformRole is null)
        {
            user.GrantPlatformRole(Roles.PlatformSuperAdmin);
        }

        var name = string.IsNullOrWhiteSpace(organizationName) ? DefaultOrganizationName : organizationName.Trim();
        var code = TenantCode.FromName(name, RandomNumberGenerator.GetString(SuffixAlphabet, 4));
        var tenant = Tenant.Create(Guid.CreateVersion7(), name, code.Value);
        if (tenant.IsFailure)
        {
            throw new InvalidOperationException($"Bootstrap:OrganizationName é inválido: {tenant.Error.Message}");
        }

        // A organização inicial é a do operador: nasce activa, sem esperar pela aprovação de uma licença.
        tenant.Value.Reactivate();
        db.Tenants.Add(tenant.Value);
        db.Memberships.Add(Membership.Create(Guid.CreateVersion7(), tenant.Value.Id, user.Id, [Roles.TenantAdmin], []).Value);

        // Sem licença de organização válida, o previta-worker voltaria a suspender a organização.
        var now = DateTimeOffset.UtcNow;
        var today = LicenseCalendar.Today(now);
        db.Licenses.Add(License.ForOperatorOrganization(Guid.CreateVersion7(), tenant.Value.Id, today, today.AddYears(OperatorLicenseYears), user.Id, now));
        await db.SaveChangesAsync(cancellationToken);
        LogCreated(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap do administrador não configurado; nada a fazer")]
    private static partial void LogSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "O administrador inicial já pertence a uma organização; nada a fazer")]
    private static partial void LogExists(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Organização inicial e administrador criados")]
    private static partial void LogCreated(ILogger logger);
}
