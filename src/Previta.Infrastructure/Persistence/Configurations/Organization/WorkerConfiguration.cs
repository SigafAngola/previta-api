using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;

namespace Previta.Infrastructure.Persistence.Configurations.Organization;

internal sealed class WorkerConfiguration : IEntityTypeConfiguration<Worker>
{
    public void Configure(EntityTypeBuilder<Worker> builder)
    {
        builder.ToTable("workers", Schemas.Organization);
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.FullName).HasMaxLength(Worker.FullNameMaxLength).IsRequired();
        builder.Property(w => w.DocumentNumber).HasMaxLength(Worker.DocumentNumberMaxLength);
        builder.Property(w => w.JobTitle).HasMaxLength(Worker.JobTitleMaxLength);
        builder.Property(w => w.Status).IsRequired();

        // Dados pessoais: obrigatórios no domínio para registos novos; nulos nas colunas por causa dos antigos.
        builder.Property(w => w.Address).HasMaxLength(Worker.AddressMaxLength);
        builder.Property(w => w.Phone).HasMaxLength(Worker.PhoneMaxLength);
        builder.Property(w => w.Email).HasMaxLength(Worker.EmailMaxLength);
        builder.Property(w => w.EmployeeNumber).HasMaxLength(Worker.EmployeeNumberMaxLength);

        // Documento único por tenant, quando indicado.
        builder.HasIndex(w => new { w.TenantId, w.DocumentNumber }).IsUnique().HasFilter("document_number IS NOT NULL");
        builder.HasIndex(w => new { w.TenantId, w.CompanyId, w.Status });

        // Número de colaborador único em cada empresa, quando indicado.
        builder.HasIndex(w => new { w.TenantId, w.CompanyId, w.EmployeeNumber }).IsUnique().HasFilter("employee_number IS NOT NULL");

        // FK composta (tenant_id, company_id): um trabalhador nunca aponta para a empresa de outro tenant.
        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(w => new { w.TenantId, w.CompanyId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditing();
    }
}
