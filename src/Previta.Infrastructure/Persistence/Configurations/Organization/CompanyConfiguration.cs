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
        builder.Property(c => c.TaxNumber).HasMaxLength(Company.TaxNumberMaxLength).IsRequired();
        builder.Property(c => c.Status).IsRequired();

        // NIF único por tenant; (tenant_id, id) como chave alternativa para FKs compostas das tabelas filhas.
        builder.HasIndex(c => new { c.TenantId, c.TaxNumber }).IsUnique();
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditing();
    }
}
