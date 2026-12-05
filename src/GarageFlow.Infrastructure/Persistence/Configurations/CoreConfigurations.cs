using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageFlow.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Username).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(120);
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.DefaultCommissionPercent).HasPrecision(5, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.Specialty).HasMaxLength(80);
        builder.Property(x => x.IsDemoAccount).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => x.Username).IsUnique().HasDatabaseName("ux_users_username");
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();

        builder.Property(x => x.ActorName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ActorRole).HasMaxLength(40).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(45);
        builder.Property(x => x.Action).HasMaxLength(80).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(80).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.OldValues).HasColumnType("jsonb");
        builder.Property(x => x.NewValues).HasColumnType("jsonb");
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.EntityName, x.EntityId }).HasDatabaseName("ix_audit_logs_entity");
        builder.HasIndex(x => x.CreatedAt).IsDescending().HasDatabaseName("ix_audit_logs_created_at");
    }
}

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", t =>
        {
            t.HasCheckConstraint("ck_customers_credit_limit", "credit_limit >= 0");
            t.HasCheckConstraint("ck_customers_receivable_balance", "current_receivable_balance >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Code).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CustomerType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(120);
        builder.Property(x => x.Address).HasMaxLength(300);
        builder.Property(x => x.TaxCode).HasMaxLength(30);
        builder.Property(x => x.CreditLimit).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.PaymentTermDays).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.CurrentReceivableBalance).HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ux_customers_code");
        builder.HasIndex(x => x.Phone).HasDatabaseName("ix_customers_phone");
        builder.HasIndex(x => x.CustomerType).HasDatabaseName("ix_customers_type");
    }
}

public sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("vehicles", t =>
        {
            t.HasCheckConstraint("ck_vehicles_latest_odo", "latest_odo >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.LicensePlate).HasMaxLength(20).IsRequired();
        builder.Property(x => x.DisplayPlate).HasMaxLength(25).IsRequired();
        builder.Property(x => x.Vin).HasMaxLength(30);
        builder.Property(x => x.Brand).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Model).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Color).HasMaxLength(40);
        builder.Property(x => x.EngineNumber).HasMaxLength(50);
        builder.Property(x => x.LatestOdo).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasOne(x => x.Customer)
            .WithMany(c => c.Vehicles)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.LicensePlate).IsUnique().HasDatabaseName("ux_vehicles_license_plate");
        builder.HasIndex(x => x.Vin).IsUnique().HasFilter("vin IS NOT NULL").HasDatabaseName("ux_vehicles_vin");
        builder.HasIndex(x => x.CustomerId).HasDatabaseName("ix_vehicles_customer_id");
        builder.HasIndex(x => x.NextMaintenanceDueDate).HasDatabaseName("ix_vehicles_next_maint");
    }
}

public sealed class VehicleOdoHistoryConfiguration : IEntityTypeConfiguration<VehicleOdoHistory>
{
    public void Configure(EntityTypeBuilder<VehicleOdoHistory> builder)
    {
        builder.ToTable("vehicle_odo_histories", t =>
        {
            t.HasCheckConstraint("ck_odo_histories_reading", "odo_reading >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.IsMeterResetOverride).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.RecordedAt).IsRequired();

        builder.HasOne(x => x.Vehicle)
            .WithMany(v => v.OdoHistories)
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.RepairOrder)
            .WithMany()
            .HasForeignKey(x => x.RepairOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.VehicleId, x.RecordedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_odo_histories_vehicle");
    }
}

public sealed class ServiceBayConfiguration : IEntityTypeConfiguration<ServiceBay>
{
    public void Configure(EntityTypeBuilder<ServiceBay> builder)
    {
        builder.ToTable("service_bays");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Code).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(80).IsRequired();
        builder.Property(x => x.BayType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SortOrder).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ux_service_bays_code");
    }
}
