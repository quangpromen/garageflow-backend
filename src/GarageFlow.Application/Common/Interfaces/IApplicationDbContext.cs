using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<Customer> Customers { get; }
    DbSet<Vehicle> Vehicles { get; }
    DbSet<VehicleOdoHistory> VehicleOdoHistories { get; }
    DbSet<ServiceBay> ServiceBays { get; }
    DbSet<RepairOrder> RepairOrders { get; }
    DbSet<RoIntakeMedia> RoIntakeMedia { get; }
    DbSet<RoQuoteRevision> RoQuoteRevisions { get; }
    DbSet<RoLineItem> RoLineItems { get; }
    DbSet<RoLineItemMedia> RoLineItemMedia { get; }
    DbSet<Supplier> Suppliers { get; }
    DbSet<Part> Parts { get; }
    DbSet<StockPurchaseReceipt> StockPurchaseReceipts { get; }
    DbSet<StockPurchaseReceiptItem> StockPurchaseReceiptItems { get; }
    DbSet<StockLedger> StockLedgers { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<PaymentAllocation> PaymentAllocations { get; }
    DbSet<AccountsReceivable> AccountsReceivables { get; }
    DbSet<AccountsPayable> AccountsPayables { get; }
    DbSet<DebtSettlement> DebtSettlements { get; }
    DbSet<MaintenanceReminder> MaintenanceReminders { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
