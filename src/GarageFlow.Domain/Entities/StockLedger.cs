using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class StockLedger
{
    public long Id { get; private set; }
    public Guid PartId { get; private set; }
    public StockMovementType MovementType { get; private set; }
    public StockReferenceType ReferenceType { get; private set; }
    public Guid ReferenceId { get; private set; }
    public string ReferenceCode { get; private set; } = string.Empty;
    public Guid? RoLineItemId { get; private set; }
    public decimal OnHandDelta { get; private set; }
    public decimal ReservedDelta { get; private set; }
    public decimal OnHandBalanceAfter { get; private set; }
    public decimal ReservedBalanceAfter { get; private set; }
    public decimal UnitCost { get; private set; }
    public Guid? PerformedByUserId { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public Part? Part { get; private set; }

    private StockLedger() { }

    public static StockLedger Create(
        Guid partId,
        StockMovementType movementType,
        StockReferenceType referenceType,
        Guid referenceId,
        string referenceCode,
        Guid? roLineItemId,
        decimal onHandDelta,
        decimal reservedDelta,
        decimal onHandBalanceAfter,
        decimal reservedBalanceAfter,
        decimal unitCost,
        Guid? performedByUserId,
        string? notes,
        DateTimeOffset createdAt)
    {
        return new StockLedger
        {
            PartId = partId,
            MovementType = movementType,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            ReferenceCode = referenceCode,
            RoLineItemId = roLineItemId,
            OnHandDelta = onHandDelta,
            ReservedDelta = reservedDelta,
            OnHandBalanceAfter = onHandBalanceAfter,
            ReservedBalanceAfter = reservedBalanceAfter,
            UnitCost = Math.Round(unitCost, 4, MidpointRounding.AwayFromZero),
            PerformedByUserId = performedByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = createdAt
        };
    }
}
