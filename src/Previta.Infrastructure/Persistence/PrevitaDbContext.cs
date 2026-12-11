using Microsoft.EntityFrameworkCore;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// DbContext dos contextos não clínicos. Cada módulo aplica as suas configurações no seu schema.
/// </summary>
public sealed class PrevitaDbContext(DbContextOptions<PrevitaDbContext> options) : DbContext(options)
{
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Tenant> Tenants => Set<Tenant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PrevitaDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Instantes sempre em timestamptz UTC; enums gravados como texto (ADR-014).
        configurationBuilder.Properties<DateTimeOffset>().HaveColumnType("timestamp with time zone");
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(50);
    }
}
