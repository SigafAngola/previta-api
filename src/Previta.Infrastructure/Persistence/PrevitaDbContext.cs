using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Security;
using Previta.Domain.Billing;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;
using Previta.Domain.Platform.Billing;
using Previta.Domain.Platform.Tenants;
using Previta.Domain.Support.Tickets;
using Previta.Infrastructure.Auditing;
using Previta.Infrastructure.Support;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// DbContext dos contextos não clínicos. Cada módulo aplica as suas configurações no seu schema.
/// Entidades <see cref="ITenantOwned"/> têm filtro global pelo tenant activo; sem tenant activo, não devolvem nada.
/// </summary>
public sealed class PrevitaDbContext(DbContextOptions<PrevitaDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PasswordResetChallenge> PasswordResetChallenges => Set<PasswordResetChallenge>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();

    public DbSet<CompanyLogo> CompanyLogos => Set<CompanyLogo>();

    public DbSet<BillingPrice> BillingPrices => Set<BillingPrice>();

    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<License> Licenses => Set<License>();

    public DbSet<Worker> Workers => Set<Worker>();

    public DbSet<ExamType> ExamTypes => Set<ExamType>();

    public DbSet<OccupationalExam> OccupationalExams => Set<OccupationalExam>();

    public DbSet<ExamDocument> ExamDocuments => Set<ExamDocument>();

    public DbSet<SurveillanceDigest> SurveillanceDigests => Set<SurveillanceDigest>();

    public DbSet<ClinicalProfessional> ClinicalProfessionals => Set<ClinicalProfessional>();

    internal DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    internal DbSet<ErrorReport> ErrorReports => Set<ErrorReport>();

    /// <summary>Lido pelo EF Core em cada consulta (parâmetro do filtro global).</summary>
    public Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PrevitaDbContext).Assembly);
        modelBuilder.HasSequence<long>(Configurations.Support.SupportTicketConfiguration.NumberSequence, Schemas.Support).StartsAt(1000);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType).HasQueryFilter(BuildTenantFilter(entityType.ClrType));
            }
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Instantes sempre em timestamptz UTC; enums gravados como texto (ADR-014).
        configurationBuilder.Properties<DateTimeOffset>().HaveColumnType("timestamp with time zone");
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(50);
    }

    private LambdaExpression BuildTenantFilter(Type type)
    {
        // e => e.TenantId == this.CurrentTenantId
        var parameter = Expression.Parameter(type, "e");
        var tenantId = Expression.Convert(Expression.Property(parameter, nameof(ITenantOwned.TenantId)), typeof(Guid?));
        var current = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
        return Expression.Lambda(Expression.Equal(tenantId, current), parameter);
    }
}
