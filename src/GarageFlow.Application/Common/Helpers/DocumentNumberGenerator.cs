using GarageFlow.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Common.Helpers;

public static class DocumentNumberGenerator
{
    public static async Task<string> NextRepairOrderNumberAsync(
        IApplicationDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string prefix = $"RO-{now:yyyyMM}-";
        int seq = await db.RepairOrders.CountAsync(r => r.RoNumber.StartsWith(prefix), cancellationToken) + 1;
        string candidate = $"{prefix}{seq:D4}";

        while (await db.RepairOrders.AnyAsync(r => r.RoNumber == candidate, cancellationToken))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }

    public static async Task<string> NextPurchaseReceiptNumberAsync(
        IApplicationDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string prefix = $"PNK-{now:yyyyMM}-";
        int seq = await db.StockPurchaseReceipts.CountAsync(r => r.ReceiptNumber.StartsWith(prefix), cancellationToken) + 1;
        string candidate = $"{prefix}{seq:D4}";

        while (await db.StockPurchaseReceipts.AnyAsync(r => r.ReceiptNumber == candidate, cancellationToken))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }

    public static async Task<string> NextPayableNumberAsync(
        IApplicationDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string prefix = $"AP-{now:yyyyMM}-";
        int seq = await db.AccountsPayables.CountAsync(p => p.ApNumber.StartsWith(prefix), cancellationToken) + 1;
        string candidate = $"{prefix}{seq:D4}";

        while (await db.AccountsPayables.AnyAsync(p => p.ApNumber == candidate, cancellationToken))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }

    public static async Task<string> NextInvoiceNumberAsync(
        IApplicationDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string prefix = $"INV-{now:yyyyMM}-";
        int seq = await db.Invoices.CountAsync(i => i.InvoiceNumber.StartsWith(prefix), cancellationToken) + 1;
        string candidate = $"{prefix}{seq:D4}";

        while (await db.Invoices.AnyAsync(i => i.InvoiceNumber == candidate, cancellationToken))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        return candidate;
    }

    public static async Task<string> NextReceivableNumberAsync(
        IApplicationDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        ISet<string>? inMemoryReserved = null)
    {
        string prefix = $"AR-{now:yyyyMM}-";
        int seq = await db.AccountsReceivables.CountAsync(a => a.ArNumber.StartsWith(prefix), cancellationToken) + 1;
        string candidate = $"{prefix}{seq:D4}";

        while ((inMemoryReserved is not null && inMemoryReserved.Contains(candidate)) ||
               await db.AccountsReceivables.AnyAsync(a => a.ArNumber == candidate, cancellationToken))
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }

        inMemoryReserved?.Add(candidate);
        return candidate;
    }
}
