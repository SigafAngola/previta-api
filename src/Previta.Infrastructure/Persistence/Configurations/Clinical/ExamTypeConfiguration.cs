using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Configurations.Clinical;

internal sealed class ExamTypeConfiguration : IEntityTypeConfiguration<ExamType>
{
    public void Configure(EntityTypeBuilder<ExamType> builder)
    {
        builder.ToTable("exam_types", Schemas.Clinical);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(ExamType.NameMaxLength).IsRequired();
        builder.Property(t => t.Category).IsRequired();
        builder.Property(t => t.Status).IsRequired();
        builder.Ignore(t => t.IsActive);

        // Nome único por tenant, sem distinguir maiúsculas (índice sobre lower(name) na migration).
        builder.HasIndex(t => new { t.TenantId, t.Status });
        builder.HasAlternateKey(t => new { t.TenantId, t.Id });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(t => t.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditing();
    }
}
