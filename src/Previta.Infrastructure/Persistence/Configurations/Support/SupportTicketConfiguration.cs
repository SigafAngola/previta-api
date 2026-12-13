using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;
using Previta.Domain.Support.Tickets;

namespace Previta.Infrastructure.Persistence.Configurations.Support;

internal sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public const string NumberSequence = "ticket_numbers";

    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("tickets", Schemas.Support);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.HasAlternateKey(t => new { t.TenantId, t.Id });

        // Número legível e global, atribuído pela base de dados.
        builder.Property(t => t.Number)
            .HasDefaultValueSql($"nextval('{Schemas.Support}.{NumberSequence}')")
            .ValueGeneratedOnAdd();
        builder.HasIndex(t => t.Number).IsUnique();

        builder.Property(t => t.Subject).HasMaxLength(SupportTicket.SubjectMaxLength).IsRequired();
        builder.Property(t => t.Category).IsRequired();
        builder.Property(t => t.Priority).IsRequired();
        builder.Property(t => t.Area).IsRequired();
        builder.Property(t => t.Status).IsRequired();
        builder.Property(t => t.LastActivityAt).IsRequired();

        builder.HasOne<Tenant>().WithMany().HasForeignKey(t => t.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.RequesterUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.AssigneeUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(t => t.Messages)
            .WithOne()
            .HasForeignKey(m => new { m.TenantId, m.TicketId })
            .HasPrincipalKey(t => new { t.TenantId, t.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(t => t.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(t => new { t.TenantId, t.Status, t.LastActivityAt });
        builder.HasIndex(t => new { t.TenantId, t.RequesterUserId });
        builder.HasIndex(t => new { t.TenantId, t.AssigneeUserId });
        builder.HasIndex(t => t.LastActivityAt);

        builder.ConfigureAuditing();
    }
}

internal sealed class TicketMessageConfiguration : IEntityTypeConfiguration<TicketMessage>
{
    public void Configure(EntityTypeBuilder<TicketMessage> builder)
    {
        builder.ToTable("ticket_messages", Schemas.Support);
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Body).HasMaxLength(TicketMessage.BodyMaxLength).IsRequired();
        builder.Property(m => m.AuthorRole).IsRequired();
        builder.Property(m => m.CreatedAt).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.TicketId, m.CreatedAt });
    }
}
