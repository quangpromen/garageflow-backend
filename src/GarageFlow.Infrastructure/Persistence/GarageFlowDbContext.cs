using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Infrastructure.Persistence;

public sealed class GarageFlowDbContext(DbContextOptions<GarageFlowDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    internal bool SuppressAudit { get; set; }

    public DbSet<User> Users => Set<User>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleOdoHistory> VehicleOdoHistories => Set<VehicleOdoHistory>();
    public DbSet<ServiceBay> ServiceBays => Set<ServiceBay>();
    public DbSet<RepairOrder> RepairOrders => Set<RepairOrder>();
    public DbSet<RoIntakeMedia> RoIntakeMedia => Set<RoIntakeMedia>();
    public DbSet<RoQuoteRevision> RoQuoteRevisions => Set<RoQuoteRevision>();
    public DbSet<RoLineItem> RoLineItems => Set<RoLineItem>();
    public DbSet<RoLineItemMedia> RoLineItemMedia => Set<RoLineItemMedia>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<StockPurchaseReceipt> StockPurchaseReceipts => Set<StockPurchaseReceipt>();
    public DbSet<StockPurchaseReceiptItem> StockPurchaseReceiptItems => Set<StockPurchaseReceiptItem>();
    public DbSet<StockLedger> StockLedgers => Set<StockLedger>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<AccountsReceivable> AccountsReceivables => Set<AccountsReceivable>();
    public DbSet<AccountsPayable> AccountsPayables => Set<AccountsPayable>();
    public DbSet<DebtSettlement> DebtSettlements => Set<DebtSettlement>();
    public DbSet<MaintenanceReminder> MaintenanceReminders => Set<MaintenanceReminder>();

    public void ClearChangeTracker() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GarageFlowDbContext).Assembly);
    }
}
