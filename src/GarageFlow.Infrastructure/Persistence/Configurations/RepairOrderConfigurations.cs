using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageFlow.Infrastructure.Persistence.Configurations;

public sealed class RepairOrderConfiguration : IEntityTypeConfiguration<RepairOrder>
{
    public void Configure(EntityTypeBuilder<RepairOrder> builder)
    {
        builder.ToTable("repair_orders", t =>
        {
            t.HasCheckConstraint("ck_ro_intake_odo", "intake_odo >= 0");
            t.HasCheckConstraint("ck_ro_fuel_level", "fuel_level_percent BETWEEN 0 AND 100");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.RoNumber).HasMaxLength(25).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.KanbanStage).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.CustomerSymptoms).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.ExteriorConditionNote).HasMaxLength(500);
        builder.Property(x => x.PersonalBelongingsNote).HasMaxLength(500);
        builder.Property(x => x.DiagnosticSummary).HasMaxLength(1500);
        builder.Property(x => x.QcNote).HasMaxLength(500);

        builder.Property(x => x.SubtotalAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.OrderDiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.OrderDiscountAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.TotalDiscountAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.VatAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.GrandTotalAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.CancelReason).HasMaxLength(500);
        builder.Property(x => x.ReceivedAt).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.Vehicle)
            .WithMany()
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ServiceAdvisorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.QcInspectorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.DiscountApprovedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ServiceBay)
            .WithMany()
            .HasForeignKey(x => x.ServiceBayId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.RoNumber).IsUnique().HasDatabaseName("ux_repair_orders_ro_number");
        builder.HasIndex(x => new { x.Status, x.KanbanStage }).HasDatabaseName("ix_ro_status_kanban");
        builder.HasIndex(x => new { x.VehicleId, x.ReceivedAt }).IsDescending(false, true).HasDatabaseName("ix_ro_vehicle_received");
        builder.HasIndex(x => x.CustomerId).HasDatabaseName("ix_ro_customer");
        builder.HasIndex(x => x.QuotedAt).HasFilter("status = 'Quoted'").HasDatabaseName("ix_ro_quoted_expiry");
    }
}

public sealed class RoIntakeMediaConfiguration : IEntityTypeConfiguration<RoIntakeMedia>
{
    public void Configure(EntityTypeBuilder<RoIntakeMedia> builder)
    {
        builder.ToTable("ro_intake_media");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Slot).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ObjectKey).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Caption).HasMaxLength(200);
        builder.Property(x => x.UploadedAt).IsRequired();

        builder.HasOne(x => x.RepairOrder)
            .WithMany(r => r.IntakeMedia)
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RoQuoteRevisionConfiguration : IEntityTypeConfiguration<RoQuoteRevision>
{
    public void Configure(EntityTypeBuilder<RoQuoteRevision> builder)
    {
        builder.ToTable("ro_quote_revisions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RevisionNumber).IsRequired();
        builder.Property(x => x.IsSupplemental).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.TokenHash).HasColumnType("char(64)");
        builder.Property(x => x.DemoRawToken).HasMaxLength(100);
        builder.Property(x => x.VerifiedPhoneLast4).HasColumnType("char(4)");
        builder.Property(x => x.ClientIp).HasMaxLength(45);
        builder.Property(x => x.ClientUserAgent).HasMaxLength(300);
        builder.Property(x => x.CustomerFeedback).HasMaxLength(500);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(64);
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.RepairOrder)
            .WithMany(r => r.QuoteRevisions)
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TokenHash)
            .IsUnique()
            .HasFilter("token_hash IS NOT NULL")
            .HasDatabaseName("ux_quote_rev_token_hash");

        builder.HasIndex(x => new { x.RepairOrderId, x.RevisionNumber })
            .IsUnique()
            .HasDatabaseName("ux_ro_quote_revision_no");
    }
}

public sealed class RoLineItemConfiguration : IEntityTypeConfiguration<RoLineItem>
{
    public void Configure(EntityTypeBuilder<RoLineItem> builder)
    {
        builder.ToTable("ro_line_items", t =>
        {
            t.HasCheckConstraint("ck_ro_items_quantity", "quantity > 0");
            t.HasCheckConstraint("ck_ro_items_reserved_qty", "reserved_qty >= 0");
            t.HasCheckConstraint("ck_ro_items_issued_qty", "issued_qty >= 0");
            t.HasCheckConstraint("ck_ro_items_unit_price", "unit_price_snapshot >= 0");
            t.HasCheckConstraint("ck_ro_items_discount_percent", "discount_percent BETWEEN 0 AND 100");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.LineItemType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DviRiskLevel).HasConversion<string>().HasMaxLength(15).IsRequired();
        builder.Property(x => x.IsMandatory).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.IsWarrantyRework).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ItemCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ItemName).HasMaxLength(250).IsRequired();
        builder.Property(x => x.DviFindingNote).HasMaxLength(500);
        builder.Property(x => x.Unit).HasMaxLength(20).IsRequired();

        builder.Property(x => x.Quantity).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ReservedQty).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.IssuedQty).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.EstimatedUnitCost).HasPrecision(18, 4).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.UnitCostSnapshot).HasPrecision(18, 4).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.UnitPriceSnapshot).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.DiscountAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.NetAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.VatRate).HasPrecision(5, 2).HasDefaultValue(8m).IsRequired();
        builder.Property(x => x.VatAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.CommissionPercentSnapshot).HasPrecision(5, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.CommissionAmountSnapshot).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();

        builder.Property(x => x.FulfillmentStatus).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.LaborTaskStatus).HasConversion<string>().HasMaxLength(25).IsRequired();
        builder.Property(x => x.WarrantyMonths).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.WarrantyKm).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.RepairOrder)
            .WithMany(r => r.LineItems)
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.QuoteRevision)
            .WithMany()
            .HasForeignKey(x => x.QuoteRevisionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Part)
            .WithMany()
            .HasForeignKey(x => x.PartId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Supplier)
            .WithMany()
            .HasForeignKey(x => x.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.TechnicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.RepairOrderId).HasDatabaseName("ix_ro_items_ro");
        builder.HasIndex(x => new { x.TechnicianId, x.LaborTaskStatus }).HasDatabaseName("ix_ro_items_tech");
        builder.HasIndex(x => x.PartId).HasDatabaseName("ix_ro_items_part");
    }
}

public sealed class RoLineItemMediaConfiguration : IEntityTypeConfiguration<RoLineItemMedia>
{
    public void Configure(EntityTypeBuilder<RoLineItemMedia> builder)
    {
        builder.ToTable("ro_line_item_media");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MediaType).HasConversion<string>().HasMaxLength(15).IsRequired();
        builder.Property(x => x.ObjectKey).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Caption).HasMaxLength(250);
        builder.Property(x => x.UploadedAt).IsRequired();

        builder.HasOne(x => x.RoLineItem)
            .WithMany(li => li.Media)
            .HasForeignKey(x => x.RoLineItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
