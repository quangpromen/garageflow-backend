using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class RoLineItem : Entity
{
    private readonly List<RoLineItemMedia> _media = [];

    public Guid RepairOrderId { get; private set; }
    public Guid QuoteRevisionId { get; private set; }
    public LineItemType LineItemType { get; private set; }
    public DviRiskLevel DviRiskLevel { get; private set; }
    public bool IsMandatory { get; private set; }
    public bool IsWarrantyRework { get; private set; }
    public ApprovalStatus ApprovalStatus { get; private set; }
    public Guid? PartId { get; private set; }
    public Guid? SupplierId { get; private set; }
    public Guid? TechnicianId { get; private set; }
    public string ItemCode { get; private set; } = string.Empty;
    public string ItemName { get; private set; } = string.Empty;
    public string? DviFindingNote { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal ReservedQty { get; private set; }
    public decimal IssuedQty { get; private set; }
    public decimal EstimatedUnitCost { get; private set; }
    public decimal UnitCostSnapshot { get; private set; }
    public decimal UnitPriceSnapshot { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal NetAmount { get; private set; }
    public decimal VatRate { get; private set; }
    public decimal VatAmount { get; private set; }
    public decimal TotalAmount { get; private set; }
    public decimal CommissionPercentSnapshot { get; private set; }
    public decimal CommissionAmountSnapshot { get; private set; }
    public FulfillmentStatus FulfillmentStatus { get; private set; }
    public LaborTaskStatus LaborTaskStatus { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public int WarrantyMonths { get; private set; }
    public int WarrantyKm { get; private set; }
    public DateOnly? WarrantyExpiresAt { get; private set; }
    public uint Version { get; private set; }

    public RepairOrder? RepairOrder { get; private set; }
    public RoQuoteRevision? QuoteRevision { get; private set; }
    public Part? Part { get; private set; }
    public Supplier? Supplier { get; private set; }
    public IReadOnlyCollection<RoLineItemMedia> Media => _media.AsReadOnly();

    private RoLineItem() { }

    public static RoLineItem SeedHistoricalApprovedPart(
        Guid repairOrderId,
        Guid quoteRevisionId,
        Guid partId,
        string itemCode,
        string itemName,
        string unit,
        decimal quantity,
        decimal unitCostSnapshot,
        decimal unitPriceSnapshot,
        decimal vatRate,
        int warrantyMonths,
        int warrantyKm,
        DateOnly warrantyExpiresAt,
        DateTimeOffset completedAt)
    {
        decimal lineGross = Math.Round(quantity * unitPriceSnapshot, 0, MidpointRounding.AwayFromZero);
        decimal vatAmount = Math.Round(lineGross * (vatRate / 100m), 0, MidpointRounding.AwayFromZero);

        return new RoLineItem
        {
            Id = UuidV7.NewGuid(completedAt),
            RepairOrderId = repairOrderId,
            QuoteRevisionId = quoteRevisionId,
            LineItemType = LineItemType.StockPart,
            DviRiskLevel = DviRiskLevel.Yellow,
            IsMandatory = false,
            IsWarrantyRework = false,
            ApprovalStatus = ApprovalStatus.Approved,
            PartId = partId,
            ItemCode = itemCode,
            ItemName = itemName,
            Unit = unit,
            Quantity = quantity,
            IssuedQty = quantity,
            EstimatedUnitCost = unitCostSnapshot,
            UnitCostSnapshot = unitCostSnapshot,
            UnitPriceSnapshot = unitPriceSnapshot,
            DiscountPercent = 0m,
            DiscountAmount = 0m,
            NetAmount = lineGross,
            VatRate = vatRate,
            VatAmount = vatAmount,
            TotalAmount = lineGross + vatAmount,
            FulfillmentStatus = FulfillmentStatus.Issued,
            LaborTaskStatus = LaborTaskStatus.NotApplicable,
            CompletedAt = completedAt,
            WarrantyMonths = warrantyMonths,
            WarrantyKm = warrantyKm,
            WarrantyExpiresAt = warrantyExpiresAt
        };
    }
}
