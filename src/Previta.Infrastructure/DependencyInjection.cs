using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Billing.Ports;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Clinical.Staff.Ports;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Platform.Billing;
using Previta.Application.Platform.Billing.Ports;
using Previta.Application.Platform.Onboarding.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Reports.Ports;
using Previta.Application.Statistics.Ports;
using Previta.Application.Support;
using Previta.Application.Support.Ports;
using Previta.Application.Support.Tickets;
using Previta.Application.Support.Tickets.Ports;
using Previta.Infrastructure.Auditing;
using Previta.Infrastructure.Billing;
using Previta.Infrastructure.Email;
using Previta.Infrastructure.Identity;
using Previta.Infrastructure.Notifications;
using Previta.Infrastructure.Persistence;
using Previta.Infrastructure.Persistence.Interceptors;
using Previta.Infrastructure.Persistence.Repositories;
using Previta.Infrastructure.Support;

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
        services.TryAddScoped<IDomainEventPublisher, MissingDomainEventPublisher>();
        services.AddNotifications(configuration);
        services.TryAddScoped<RequestSubject>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IErrorReportWriter, ErrorReportWriter>();
        services.AddScoped<IErrorReportRepository, ErrorReportRepository>();
        services.AddScoped<IStatisticsReader, StatisticsReader>();
        services.AddScoped<IClinicalReportReader, ClinicalReportReader>();
        services.AddScoped<ISurveillanceReader, SurveillanceReader>();
        services.AddScoped<ISurveillanceDigestStore, SurveillanceDigestStore>();
        services.AddScoped<IClinicalStaffRepository, ClinicalStaffRepository>();

        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IWorkerRepository, WorkerRepository>();
        services.AddScoped<IExamTypeRepository, ExamTypeRepository>();
        services.AddScoped<IOccupationalExamRepository, OccupationalExamRepository>();
        services.AddScoped<IExamDocumentRepository, ExamDocumentRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<ISupportTicketRepository, SupportTicketRepository>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<ILicenseRepository, LicenseRepository>();
        services.AddSingleton<IPaymentProofStore>(_ =>
            new FilePaymentProofStore(configuration["Billing:ProofStoragePath"]
                ?? Path.Combine(AppContext.BaseDirectory, "payment-proofs")));

        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        services.AddSingleton(auth);
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddSingleton<IOneTimeCodeFactory, OneTimeCodeFactory>();
        services.AddSingleton(configuration.GetSection(PasswordResetOptions.SectionName).Get<PasswordResetOptions>() ?? new PasswordResetOptions());
        services.AddTransient<Seeding.DemoDataSeeder>();
        services.TryAddSingleton<IAccessTokenIssuer, UnavailableAccessTokenIssuer>();
        services.AddScoped<BootstrapSeeder>();
        services.AddSingleton<Seeding.TenantDefaults>();
        services.AddSingleton<ITenantDefaults>(sp => sp.GetRequiredService<Seeding.TenantDefaults>());

        services.AddEmail(configuration);

        return services;
    }

    /// <summary>
    /// Emails: templates, fila e transporte (SMTP se <c>Email:Smtp:Host</c> estiver definido, senão só log).
    /// O envio em segundo plano só arranca nos processos que chamam <see cref="AddEmailDispatcher"/>.
    /// </summary>
    private static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        var email = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
        if (email.IsSmtpConfigured && string.IsNullOrWhiteSpace(email.FromAddress))
        {
            throw new InvalidOperationException("Email:Smtp:Host está definido mas falta o remetente Email:FromAddress.");
        }

        services.AddSingleton(email);
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<EmailTemplateRenderer>();
        services.AddSingleton<IIdentityEmails, IdentityEmails>();
        services.AddSingleton<IWelcomeEmails, WelcomeEmails>();
        services.AddSingleton<ISurveillanceDigestEmails, SurveillanceDigestEmails>();
        services.AddSingleton<IReportEmails, ReportEmails>();
        if (email.IsSmtpConfigured)
        {
            services.AddSingleton<IEmailTransport, SmtpEmailTransport>();
        }
        else
        {
            services.AddSingleton<IEmailTransport, LogOnlyEmailTransport>();
        }

        return services;
    }

    /// <summary>Envio dos emails da fila em segundo plano (na API, enquanto não há outbox no Worker).</summary>
    public static IServiceCollection AddEmailDispatcher(this IServiceCollection services)
    {
        services.AddHostedService<EmailDispatcher>();
        return services;
    }

    /// <summary>
    /// Emissão de access tokens (só nos processos que autenticam: a API).
    /// </summary>
    public static IServiceCollection AddAccessTokenIssuer(this IServiceCollection services, JwtOptions jwt)
    {
        services.AddSingleton(jwt);
        services.Replace(ServiceDescriptor.Singleton<IAccessTokenIssuer, JwtAccessTokenIssuer>());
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
