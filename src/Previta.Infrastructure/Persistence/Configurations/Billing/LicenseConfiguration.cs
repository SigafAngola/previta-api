using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Billing;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Configurations.Billing;

internal sealed class LicenseConfiguration : IEntityTypeConfiguration<License>
{
    public void Configure(EntityTypeBuilder<License> builder)
    {
        builder.ToTable("licenses", Schemas.Billing, table =>
        {
            table.HasCheckConstraint("ck_licenses_proof_length", "(has_proof AND proof_length > 0 AND proof_length <= 10485760) OR (NOT has_proof AND proof_length = 0)");
            table.HasCheckConstraint("ck_licenses_proof_exception_reason", "(has_proof AND proof_exception_reason IS NULL) OR (NOT has_proof AND proof_exception_reason IS NOT NULL AND length(proof_exception_reason) BETWEEN 10 AND 500)");
            table.HasCheckConstraint("ck_licenses_validity", "valid_from IS NULL OR valid_until IS NULL OR valid_until >= valid_from");
        });

        builder.HasKey(license => license.Id);
        builder.Property(license => license.Id).ValueGeneratedNever();
        builder.Property(license => license.Target).IsRequired();
        builder.Property(license => license.TargetId).IsRequired();
        builder.Property(license => license.Status).IsRequired();
        builder.Property(license => license.ProofName).HasMaxLength(License.ProofNameMaxLength).IsRequired();
        builder.Property(license => license.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(license => license.ProofLength).IsRequired();
        builder.Property(license => license.HasProof).HasDefaultValue(true).IsRequired();
        builder.Property(license => license.SubmittedAt).IsRequired();
        builder.Property(license => license.RejectionReason).HasMaxLength(License.RejectionReasonMaxLength);
        builder.Property(license => license.ProofExceptionReason).HasMaxLength(License.ProofExceptionReasonMaxLength);
        builder.HasIndex(license => new { license.TenantId, license.Target, license.TargetId })
            .IsUnique()
            .HasFilter("\"status\" = 'Pending'");
        builder.HasIndex(license => new { license.Status, license.ValidUntil });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(license => license.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditing();
    }
}
