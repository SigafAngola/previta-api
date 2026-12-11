using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Common;
using Previta.Application.Platform.Tenants;
using Previta.Infrastructure.Notifications;
using Previta.Infrastructure.Persistence;
using Previta.Infrastructure.Persistence.Interceptors;
using Previta.Infrastructure.Persistence.Repositories;

namespace Previta.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Previta";

    /// <summary>
    /// Regista os adaptadores de infraestrutura (PostgreSQL/EF Core, gateway de notificações) para as portas de Application.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"A connection string '{ConnectionStringName}' não está configurada (ConnectionStrings__{ConnectionStringName}).");
        }

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<AuditingInterceptor>();

        services.AddDbContext<PrevitaDbContext>((sp, options) =>
        {
            ConfigureDbContext(options, connectionString);
            options.AddInterceptors(sp.GetRequiredService<AuditingInterceptor>());
        });

        services.AddScoped<DatabaseMigrator>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddNotifications(configuration);

        return services;
    }

    /// <summary>
    /// Verificação de prontidão: a base de dados responde.
    /// </summary>
    public static IHealthChecksBuilder AddInfrastructureHealthChecks(this IHealthChecksBuilder builder, params string[] tags) =>
        builder.AddDbContextCheck<PrevitaDbContext>("postgresql", tags: tags);

    internal static void ConfigureDbContext(DbContextOptionsBuilder options, string connectionString)
    {
        options
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(PrevitaDbContext.MigrationsHistoryTable, Schemas.Platform))
            .UseSnakeCaseNamingConvention();
    }
}
