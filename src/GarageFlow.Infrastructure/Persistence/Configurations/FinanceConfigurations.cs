using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageFlow.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.InvoiceNumber).HasMaxLength(25).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(15).IsRequired();
        builder.Property(x => x.SubtotalExclVat).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.DiscountTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.NetRevenueExclVat).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.VatTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.GrandTotalInclVat).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.StockPartsCostTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.BuyInPartsCostTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.TechnicianCommissionTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ClaimAdjustmentAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.NetProfitSnapshot).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.IssuedAt).IsRequired();
        builder.Property(x => x.VoidReason).HasMaxLength(500);
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.RepairOrder)
            .WithMany()
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.IssuedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.VoidedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.InvoiceNumber).IsUnique().HasDatabaseName("ux_invoices_number");
        builder.HasIndex(x => x.RepairOrderId)
            .IsUnique()
            .HasFilter("status = 'Issued'")
            .HasDatabaseName("ux_invoices_active_ro");
    }
}

public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("payment_allocations", t =>
        {
            t.HasCheckConstraint("ck_payment_allocations_amount", "amount > 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.PayerType).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.TransactionRef).HasMaxLength(80);
        builder.Property(x => x.PaidAt).IsRequired();

        builder.HasOne(x => x.Invoice)
            .WithMany(i => i.PaymentAllocations)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.PayerCustomer)
            .WithMany()
            .HasForeignKey(x => x.PayerCustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Receivable)
            .WithMany()
            .HasForeignKey(x => x.ReceivableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AccountsReceivableConfiguration : IEntityTypeConfiguration<AccountsReceivable>
{
    public void Configure(EntityTypeBuilder<AccountsReceivable> builder)
    {
        builder.ToTable("accounts_receivable", t =>
        {
            t.HasCheckConstraint("ck_ar_remaining_non_negative", "remaining_amount >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.ArNumber).HasMaxLength(25).IsRequired();
        builder.Property(x => x.OriginalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.WriteOffAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.RemainingAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(15).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.RepairOrder)
            .WithMany()
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Invoice)
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ArNumber).IsUnique().HasDatabaseName("ux_accounts_receivable_number");
    }
}

public sealed class AccountsPayableConfiguration : IEntityTypeConfiguration<AccountsPayable>
{
    public void Configure(EntityTypeBuilder<AccountsPayable> builder)
    {
        builder.ToTable("accounts_payable", t =>
        {
            t.HasCheckConstraint("ck_ap_remaining_non_negative", "remaining_amount >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.ApNumber).HasMaxLength(25).IsRequired();
        builder.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.OriginalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.RemainingAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(15).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.Supplier)
            .WithMany()
            .HasForeignKey(x => x.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.PurchaseReceipt)
            .WithMany()
            .HasForeignKey(x => x.PurchaseReceiptId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.RepairOrder)
            .WithMany()
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.RoLineItem)
            .WithMany()
            .HasForeignKey(x => x.RoLineItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ApNumber).IsUnique().HasDatabaseName("ux_accounts_payable_number");
    }
}

public sealed class DebtSettlementConfiguration : IEntityTypeConfiguration<DebtSettlement>
{
    public void Configure(EntityTypeBuilder<DebtSettlement> builder)
    {
        builder.ToTable("debt_settlements", t =>
        {
            t.HasCheckConstraint("ck_debt_settlements_amount", "amount > 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SettlementType).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.ReferenceNo).HasMaxLength(80);
        builder.Property(x => x.ProcessedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(300);

        builder.HasOne(x => x.Receivable)
            .WithMany()
            .HasForeignKey(x => x.ReceivableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Payable)
            .WithMany()
            .HasForeignKey(x => x.PayableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ProcessedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MaintenanceReminderConfiguration : IEntityTypeConfiguration<MaintenanceReminder>
{
    public void Configure(EntityTypeBuilder<MaintenanceReminder> builder)
    {
        builder.ToTable("maintenance_reminders");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TriggerReason).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasOne(x => x.Vehicle)
            .WithMany()
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.LastRepairOrder)
            .WithMany()
            .HasForeignKey(x => x.LastRepairOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.VehicleId, x.LastRepairOrderId })
            .IsUnique()
            .HasDatabaseName("ux_reminder_vehicle_ro");
    }
}
