using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Configurations.Organization;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("companies", Schemas.Organization);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(Company.NameMaxLength).IsRequired();
        builder.Property(c => c.TaxNumber)
            .HasConversion(nif => nif.Value, value => TaxNumber.Create(value).Value)
            .HasMaxLength(TaxNumber.MaxLength)
            .IsRequired();
        builder.Property(c => c.Email).HasMaxLength(Domain.Identity.EmailAddress.MaxLength).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(c => c.Phone).HasMaxLength(Company.PhoneMaxLength).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(c => c.Address).HasMaxLength(Company.AddressMaxLength).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(c => c.ContactName).HasMaxLength(Company.ContactNameMaxLength).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(c => c.HasLogo).IsRequired().HasDefaultValue(false);
        builder.Property(c => c.Status).IsRequired();
        builder.Property(c => c.MaxWorkers);
        builder.Property(c => c.ActiveWorkers).IsRequired().HasDefaultValue(0);
        builder.ToTable(t => t.HasCheckConstraint("ck_companies_active_workers", "active_workers >= 0 AND (max_workers IS NULL OR active_workers <= max_workers)"));

        // NIF único por tenant; (tenant_id, id) como chave alternativa para FKs compostas das tabelas filhas.
        builder.HasIndex(c => new { c.TenantId, c.TaxNumber }).IsUnique();
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditing();
    }
}

internal sealed class CompanyLogoConfiguration : IEntityTypeConfiguration<CompanyLogo>
{
    public void Configure(EntityTypeBuilder<CompanyLogo> builder)
    {
        builder.ToTable("company_logos", Schemas.Organization, t =>
            t.HasCheckConstraint("ck_company_logos_size", $"octet_length(content) <= {CompanyLogo.MaxBytes}"));
        builder.HasKey(l => l.CompanyId);
        builder.Property(l => l.CompanyId).ValueGeneratedNever();
        builder.Property(l => l.ContentType).HasMaxLength(50).IsRequired();
        builder.Property(l => l.Content).IsRequired();

        // FK composta: o logotipo pertence sempre a uma empresa do mesmo tenant.
        builder.HasOne<Company>().WithOne()
            .HasForeignKey<CompanyLogo>(l => new { l.TenantId, l.CompanyId })
            .HasPrincipalKey<Company>(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
