using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Infrastructure.Support;

namespace Previta.Infrastructure.Persistence.Configurations.Support;

internal sealed class ErrorReportConfiguration : IEntityTypeConfiguration<ErrorReport>
{
    public void Configure(EntityTypeBuilder<ErrorReport> builder)
    {
        builder.ToTable("error_reports", Schemas.Operations);
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Reference).HasMaxLength(ErrorReport.ReferenceMaxLength).IsRequired();
        builder.Property(e => e.Code).HasMaxLength(ErrorReport.CodeMaxLength).IsRequired();
        builder.Property(e => e.Message).HasMaxLength(ErrorReport.MessageMaxLength).IsRequired();
        builder.Property(e => e.Note).HasMaxLength(ErrorReport.NoteMaxLength);
        builder.Property(e => e.Method).HasMaxLength(ErrorReport.MethodMaxLength).IsRequired();
        builder.Property(e => e.Path).HasMaxLength(ErrorReport.PathMaxLength).IsRequired();
        builder.HasIndex(e => e.Reference);
        builder.HasIndex(e => new { e.TenantId, e.OccurredAt });
        builder.HasIndex(e => new { e.UserId, e.OccurredAt });
    }
}
