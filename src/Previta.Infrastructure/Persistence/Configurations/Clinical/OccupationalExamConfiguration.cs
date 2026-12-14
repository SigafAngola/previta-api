using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;

namespace Previta.Infrastructure.Persistence.Configurations.Clinical;

internal sealed class OccupationalExamConfiguration : IEntityTypeConfiguration<OccupationalExam>
{
    public void Configure(EntityTypeBuilder<OccupationalExam> builder)
    {
        builder.ToTable("exams", Schemas.Clinical);
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Kind).IsRequired();
        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.RequestedBy).IsRequired();
        builder.Property(e => e.ClinicalNotes).HasMaxLength(OccupationalExam.ClinicalNotesMaxLength);
        builder.Property(e => e.Restrictions).HasMaxLength(OccupationalExam.RestrictionsMaxLength);
        builder.Property(e => e.Recommendations).HasMaxLength(OccupationalExam.RecommendationsMaxLength);
        builder.Property(e => e.CancellationReason).HasMaxLength(OccupationalExam.CancellationReasonMaxLength);
        builder.Property(e => e.ValidUntil).HasColumnType("date");
        builder.Property(e => e.ActivityAt).IsRequired();
        builder.Ignore(e => e.IsOpen);

        builder.HasIndex(e => new { e.TenantId, e.Status, e.ScheduledFor });
        builder.HasIndex(e => new { e.TenantId, e.WorkerId, e.CompletedAt });
        builder.HasIndex(e => new { e.TenantId, e.CompanyId });

        // FKs compostas com o tenant: um exame nunca aponta para trabalhador ou empresa de outro tenant.
        builder.HasOne<Worker>()
            .WithMany()
            .HasForeignKey(e => new { e.TenantId, e.WorkerId })
            .HasPrincipalKey(w => new { w.TenantId, w.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(e => new { e.TenantId, e.CompanyId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.OwnsMany(e => e.Items, items =>
        {
            items.ToTable("exam_items", Schemas.Clinical);
            items.WithOwner().HasForeignKey("ExamId");
            items.HasKey(i => i.Id);
            items.Property(i => i.Id).ValueGeneratedNever();
            items.Property(i => i.TenantId).IsRequired();
            items.Property(i => i.Name).HasMaxLength(ExamType.NameMaxLength).IsRequired();
            items.Property(i => i.Outcome).IsRequired();
            items.Property(i => i.Result).HasMaxLength(ExamItem.ResultMaxLength);
            items.Ignore(i => i.HasResult);
            items.HasIndex("ExamId");
            items.HasOne<ExamType>()
                .WithMany()
                .HasForeignKey(i => new { i.TenantId, i.ExamTypeId })
                .HasPrincipalKey(t => new { t.TenantId, t.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Navigation(e => e.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.ConfigureAuditing();
    }
}

internal sealed class ExamDocumentConfiguration : IEntityTypeConfiguration<ExamDocument>
{
    public void Configure(EntityTypeBuilder<ExamDocument> builder)
    {
        builder.ToTable("exam_documents", Schemas.Clinical, t =>
            t.HasCheckConstraint("ck_exam_documents_size", $"octet_length(content) <= {ExamDocument.MaxBytes}"));
        builder.HasKey(d => d.ExamId);
        builder.Property(d => d.ExamId).ValueGeneratedNever();
        builder.Property(d => d.FileName).HasMaxLength(ExamDocument.FileNameMaxLength).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(50).IsRequired();
        builder.Property(d => d.Content).IsRequired();
        builder.HasIndex(d => d.TenantId);

        // Um comprovativo por exame; apagar o exame apaga o comprovativo.
        builder.HasOne<OccupationalExam>().WithOne().HasForeignKey<ExamDocument>(d => d.ExamId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SurveillanceDigestConfiguration : IEntityTypeConfiguration<SurveillanceDigest>
{
    public void Configure(EntityTypeBuilder<SurveillanceDigest> builder)
    {
        builder.ToTable("surveillance_digests", Schemas.Clinical);

        // Um resumo por utilizador e por semana, em cada organização.
        builder.HasKey(d => new { d.TenantId, d.UserId, d.WeekStart });
    }
}

internal sealed class ClinicalProfessionalConfiguration : IEntityTypeConfiguration<ClinicalProfessional>
{
    public void Configure(EntityTypeBuilder<ClinicalProfessional> builder)
    {
        builder.ToTable("clinical_professionals", Schemas.Clinical);

        // Um registo por utilizador em cada organização; a cédula é única na organização.
        builder.HasKey(p => new { p.TenantId, p.UserId });
        builder.Property(p => p.LicenseNumber).HasMaxLength(ClinicalProfessional.LicenseMaxLength).IsRequired();
        builder.Property(p => p.Specialty).HasMaxLength(ClinicalProfessional.SpecialtyMaxLength);
        builder.Property(p => p.Phone).HasMaxLength(ClinicalProfessional.PhoneMaxLength);
        builder.HasIndex(p => new { p.TenantId, p.LicenseNumber }).IsUnique();
    }
}
