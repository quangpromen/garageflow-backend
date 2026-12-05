using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageFlow.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("suppliers", t =>
        {
            t.HasCheckConstraint("ck_suppliers_payable_balance", "current_payable_balance >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Code).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ContactName).HasMaxLength(120);
        builder.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        builder.Property(x => x.TaxCode).HasMaxLength(30);
        builder.Property(x => x.PaymentTermDays).HasDefaultValue(30).IsRequired();
        builder.Property(x => x.CurrentPayableBalance).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ux_suppliers_code");
    }
}

public sealed class PartConfiguration : IEntityTypeConfiguration<Part>
{
    public void Configure(EntityTypeBuilder<Part> builder)
    {
        builder.ToTable("parts", t =>
        {
            t.HasCheckConstraint("ck_parts_stock_invariants", "on_hand_qty >= 0 AND reserved_qty >= 0 AND on_hand_qty >= reserved_qty");
            t.HasCheckConstraint("ck_parts_wac_non_negative", "weighted_avg_cost >= 0");
            t.HasCheckConstraint("ck_parts_sell_price_non_negative", "default_sell_price >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.AvailableQty);
        builder.Ignore(x => x.IsLowStock);

        builder.Property(x => x.Sku).HasMaxLength(50).IsRequired();
        builder.Property(x => x.OemCode).HasMaxLength(60);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Unit).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ShelfLocation).HasMaxLength(40);
        builder.Property(x => x.OnHandQty).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.ReservedQty).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.WeightedAvgCost).HasPrecision(18, 4).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.DefaultSellPrice).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.DefaultVatRate).HasPrecision(5, 2).HasDefaultValue(10m).IsRequired();
        builder.Property(x => x.MinStock).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.DefaultWarrantyMonths).HasDefaultValue(6).IsRequired();
        builder.Property(x => x.DefaultWarrantyKm).HasDefaultValue(10000).IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasIndex(x => x.Sku).IsUnique().HasDatabaseName("ux_parts_sku");
        builder.HasIndex(x => x.OemCode).HasDatabaseName("ix_parts_oem");
        builder.HasIndex(x => new { x.OnHandQty, x.MinStock })
            .HasFilter("is_active = true")
            .HasDatabaseName("ix_parts_low_stock");
    }
}

public sealed class StockPurchaseReceiptConfiguration : IEntityTypeConfiguration<StockPurchaseReceipt>
{
    public void Configure(EntityTypeBuilder<StockPurchaseReceipt> builder)
    {
        builder.ToTable("stock_purchase_receipts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.ReceiptNumber).HasMaxLength(25).IsRequired();
        builder.Property(x => x.SupplierInvoiceNo).HasMaxLength(50);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ReceivedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasOne(x => x.Supplier)
            .WithMany()
            .HasForeignKey(x => x.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ReceivedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ReceiptNumber).IsUnique().HasDatabaseName("ux_stock_purchase_receipts_number");
    }
}

public sealed class StockPurchaseReceiptItemConfiguration : IEntityTypeConfiguration<StockPurchaseReceiptItem>
{
    public void Configure(EntityTypeBuilder<StockPurchaseReceiptItem> builder)
    {
        builder.ToTable("stock_purchase_receipt_items", t =>
        {
            t.HasCheckConstraint("ck_receipt_items_quantity", "quantity > 0");
            t.HasCheckConstraint("ck_receipt_items_cost", "import_unit_cost >= 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ImportUnitCost).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.LineTotal).HasPrecision(18, 2).IsRequired();

        builder.HasOne(x => x.Receipt)
            .WithMany(r => r.Items)
            .HasForeignKey(x => x.ReceiptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Part)
            .WithMany()
            .HasForeignKey(x => x.PartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockLedgerConfiguration : IEntityTypeConfiguration<StockLedger>
{
    public void Configure(EntityTypeBuilder<StockLedger> builder)
    {
        builder.ToTable("stock_ledger");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();

        builder.Property(x => x.MovementType).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.ReferenceType).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.ReferenceCode).HasMaxLength(30).IsRequired();
        builder.Property(x => x.OnHandDelta).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ReservedDelta).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.OnHandBalanceAfter).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ReservedBalanceAfter).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.UnitCost).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(300);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasOne(x => x.Part)
            .WithMany()
            .HasForeignKey(x => x.PartId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PartId, x.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_stock_ledger_part_time");

        builder.HasIndex(x => new { x.ReferenceType, x.ReferenceId })
            .HasDatabaseName("ix_stock_ledger_ref");
    }
}
