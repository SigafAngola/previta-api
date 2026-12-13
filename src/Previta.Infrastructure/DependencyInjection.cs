using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Organization.Companies;
using Previta.Application.Platform.Tenants;
using Previta.Application.Support.Tickets;
using Previta.Infrastructure.Auditing;
using Previta.Infrastructure.Identity;
using Previta.Infrastructure.Notifications;
using Previta.Infrastructure.Persistence;
using Previta.Infrastructure.Persistence.Interceptors;
using Previta.Infrastructure.Persistence.Repositories;

namespace Previta.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Previta";

    /// <summary>
    /// Regista os adaptadores de infraestrutura (PostgreSQL/EF Core, identidade, auditoria, gateway de notificações) para as portas de Application.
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
        services.AddScoped<TenantSessionInterceptor>();

        services.AddDbContext<PrevitaDbContext>((sp, options) =>
        {
            ConfigureDbContext(options, connectionString);
            options.AddInterceptors(
                sp.GetRequiredService<AuditingInterceptor>(),
                sp.GetRequiredService<TenantSessionInterceptor>());
        });

        services.AddScoped<DatabaseMigrator>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddNotifications(configuration);
        services.AddScoped<IAuditWriter, AuditWriter>();

        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<ISupportTicketRepository, SupportTicketRepository>();

        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        services.AddSingleton(auth);
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddScoped<PlatformAdminSeeder>();

        return services;
    }

    /// <summary>
    /// Emissão de access tokens (só nos processos que autenticam: a API).
    /// </summary>
    public static IServiceCollection AddAccessTokenIssuer(this IServiceCollection services, JwtOptions jwt)
    {
        services.AddSingleton(jwt);
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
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
