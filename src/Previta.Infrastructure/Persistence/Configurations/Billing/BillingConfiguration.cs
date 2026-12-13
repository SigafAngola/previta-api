using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;
using Previta.Domain.Platform.Tenants;

namespace Previta.Infrastructure.Persistence.Configurations.Billing;

internal sealed class BillingPriceConfiguration : IEntityTypeConfiguration<BillingPrice>
{
    public void Configure(EntityTypeBuilder<BillingPrice> builder)
    {
        builder.ToTable("billing_prices", Schemas.Platform, t =>
        {
            t.HasCheckConstraint("ck_billing_prices_adhesion", "annual_adhesion_fee > 0");
            t.HasCheckConstraint("ck_billing_prices_per_employee", "price_per_employee >= 0");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.AnnualAdhesionFee).HasPrecision(15, 2).IsRequired();
        builder.Property(p => p.PricePerEmployee).HasPrecision(15, 2).IsRequired();
        builder.Property(p => p.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        builder.Property(p => p.EffectiveFrom).IsRequired();
        builder.Property(p => p.Notes).HasMaxLength(BillingPrice.NotesMaxLength).IsRequired();
        builder.HasIndex(p => p.EffectiveFrom);
        builder.ConfigureAuditing();
    }
}

internal sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.ToTable("subscriptions", Schemas.Platform, t =>
            t.HasCheckConstraint("ck_subscriptions_employee_limit", "employee_limit >= 1"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.AnnualAdhesionFee).HasPrecision(15, 2).IsRequired();
        builder.Property(s => s.PricePerEmployee).HasPrecision(15, 2).IsRequired();
        builder.Property(s => s.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        builder.Property(s => s.Status).IsRequired();
        builder.Property(s => s.EmployeeLimit).IsRequired();
        builder.Ignore(s => s.TotalAmount);
        builder.Ignore(s => s.OutstandingAmount);

        builder.HasOne<Tenant>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BillingPrice>().WithMany().HasForeignKey(s => s.BillingPriceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany()
            .HasForeignKey(s => new { s.TenantId, s.CompanyId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // No máximo uma adesão activa por empresa.
        builder.HasIndex(s => s.CompanyId).IsUnique().HasFilter("status = 'Active'");

        builder.OwnsMany(s => s.Charges, charge =>
        {
            charge.ToTable("subscription_charges", Schemas.Platform, t =>
                t.HasCheckConstraint("ck_subscription_charges_quantity", "quantity >= 1"));
            charge.WithOwner().HasForeignKey("SubscriptionId");
            charge.HasKey(c => c.Id);
            charge.Property(c => c.Id).ValueGeneratedNever();
            charge.Property(c => c.Kind).IsRequired();
            charge.Property(c => c.Status).IsRequired();
            charge.Property(c => c.UnitPrice).HasPrecision(15, 2).IsRequired();
            charge.Property(c => c.Amount).HasPrecision(18, 2).IsRequired();
        });
        builder.Navigation(s => s.Charges).HasField("_charges").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.ConfigureAuditing();
    }
}
