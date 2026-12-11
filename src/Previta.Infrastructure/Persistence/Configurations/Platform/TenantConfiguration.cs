using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Configurations.Platform;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("tenants", Schemas.Platform, t =>
            t.HasCheckConstraint("ck_tenants_code_format", "code ~ '^[a-z0-9]([a-z0-9-]*[a-z0-9])?$'"));

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Name).HasMaxLength(Tenant.NameMaxLength).IsRequired();

        builder.Property(t => t.Code)
            .HasConversion(code => code.Value, value => TenantCode.Create(value).Value)
            .HasMaxLength(TenantCode.MaxLength)
            .IsRequired();
        builder.HasIndex(t => t.Code).IsUnique();

        builder.Property(t => t.Status).IsRequired();

        builder.ConfigureAuditing();
    }
}
