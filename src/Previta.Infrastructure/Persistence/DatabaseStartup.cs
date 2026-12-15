using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Infrastructure.Identity;
using Previta.Infrastructure.Persistence.Interceptors;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// Migrations no arranque da API, só quando <c>Database:MigrateOnStartup=true</c> (chave MIGRATE_ON_STARTUP do .env).
/// Faz o mesmo que o previta-migrator (migrations e administrador inicial), com a ligação do dono do schema
/// (<c>ConnectionStrings:PrevitaMigrations</c>), porque o utilizador da API não tem permissões de DDL.
/// Por omissão está desligado (ADR-015): em produção use deploy/migrate.sh.
/// </summary>
public static class DatabaseStartup
{
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";
    public const string MigrationsConnectionStringName = "PrevitaMigrations";

    public static bool IsEnabled(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var value = configuration[MigrateOnStartupKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return bool.TryParse(value.Trim(), out var enabled)
            ? enabled
            : throw new InvalidOperationException($"{MigrateOnStartupKey} (MIGRATE_ON_STARTUP) tem de ser true ou false.");
    }

    public static async Task MigrateOnStartupAsync(this IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!IsEnabled(configuration))
        {
            return;
        }

        var connectionString = configuration.GetConnectionString(MigrationsConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"MIGRATE_ON_STARTUP=true exige a ligação do dono do schema em ConnectionStrings__{MigrationsConnectionStringName}.");
        }

        var options = new DbContextOptionsBuilder<PrevitaDbContext>();
        DependencyInjection.ConfigureDbContext(options, connectionString);
        options.AddInterceptors(new AuditingInterceptor(services.GetRequiredService<TimeProvider>()));

        // Sem utilizador nem tenant, como o previta-migrator.
        await using var db = new PrevitaDbContext(options.Options, new RequestContext());
        var logs = services.GetRequiredService<ILoggerFactory>();

        await new DatabaseMigrator(db, logs.CreateLogger<DatabaseMigrator>()).MigrateAsync(cancellationToken);
        await new BootstrapSeeder(db, services.GetRequiredService<IPasswordHasher>(), services.GetRequiredService<AuthOptions>(), logs.CreateLogger<BootstrapSeeder>())
            .SeedAsync(configuration["Bootstrap:AdminEmail"], configuration["Bootstrap:AdminPassword"], cancellationToken);
        await services.GetRequiredService<Seeding.TenantDefaults>().EnsureAllAsync(cancellationToken);
    }
}
