using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.Entities;

public sealed class StockPurchaseReceipt : AggregateRoot
{
    private readonly List<StockPurchaseReceiptItem> _items = [];

    public string ReceiptNumber { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public string? SupplierInvoiceNo { get; private set; }
    public decimal TotalAmount { get; private set; }
    public Guid ReceivedByUserId { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public string? Notes { get; private set; }

    public Supplier? Supplier { get; private set; }
    public IReadOnlyCollection<StockPurchaseReceiptItem> Items => _items.AsReadOnly();

    private StockPurchaseReceipt() { }

    public static StockPurchaseReceipt Create(
        string receiptNumber,
        Guid supplierId,
        Guid receivedByUserId,
        DateTimeOffset receivedAt,
        string? supplierInvoiceNo = null,
        string? notes = null)
    {
        return new StockPurchaseReceipt
        {
            Id = UuidV7.NewGuid(receivedAt),
            ReceiptNumber = receiptNumber.Trim().ToUpperInvariant(),
            SupplierId = supplierId,
            SupplierInvoiceNo = string.IsNullOrWhiteSpace(supplierInvoiceNo) ? null : supplierInvoiceNo.Trim(),
            TotalAmount = 0m,
            ReceivedByUserId = receivedByUserId,
            ReceivedAt = receivedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void AddItem(Guid partId, decimal quantity, decimal importUnitCost)
    {
        var item = StockPurchaseReceiptItem.Create(Id, partId, quantity, importUnitCost);
        _items.Add(item);
        TotalAmount = Math.Round(TotalAmount + item.LineTotal, 2, MidpointRounding.AwayFromZero);
    }
}

public sealed class StockPurchaseReceiptItem : Entity
{
    public Guid ReceiptId { get; private set; }
    public Guid PartId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal ImportUnitCost { get; private set; }
    public decimal LineTotal { get; private set; }

    public StockPurchaseReceipt? Receipt { get; private set; }
    public Part? Part { get; private set; }

    private StockPurchaseReceiptItem() { }

    public static StockPurchaseReceiptItem Create(Guid receiptId, Guid partId, decimal quantity, decimal importUnitCost)
    {
        if (quantity <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng nhập phải lớn hơn 0.", 400);
        if (importUnitCost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Đơn giá nhập không được âm.", 400);

        return new StockPurchaseReceiptItem
        {
            Id = UuidV7.NewGuid(),
            ReceiptId = receiptId,
            PartId = partId,
            Quantity = Math.Round(quantity, 2, MidpointRounding.AwayFromZero),
            ImportUnitCost = Math.Round(importUnitCost, 4, MidpointRounding.AwayFromZero),
            LineTotal = Math.Round(quantity * importUnitCost, 2, MidpointRounding.AwayFromZero)
        };
    }
}
