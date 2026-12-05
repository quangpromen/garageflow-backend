using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Inventory.Dtos;

public sealed record PurchaseReceiptDto(
    Guid Id,
    string ReceiptNumber,
    Guid SupplierId,
    string SupplierName,
    string? SupplierInvoiceNo,
    decimal TotalAmount,
    Guid ReceivedByUserId,
    DateTimeOffset ReceivedAt,
    string? Notes,
    Guid? AccountsPayableId,
    string? ApNumber,
    IReadOnlyList<PurchaseReceiptItemDto> Items);

public sealed record PurchaseReceiptItemDto(
    Guid Id,
    Guid PartId,
    string Sku,
    string PartName,
    decimal Quantity,
    decimal ImportUnitCost,
    decimal LineTotal,
    decimal NewOnHandQty,
    decimal NewWeightedAvgCost);

public sealed record IssuePartsResultDto(
    Guid RepairOrderId,
    string RoNumber,
    KanbanStage KanbanStage,
    IReadOnlyList<IssuedPartLineDto> IssuedLines);

public sealed record IssuedPartLineDto(
    Guid LineItemId,
    Guid PartId,
    string Sku,
    decimal IssuedQty,
    decimal UnitCostSnapshot,
    FulfillmentStatus FulfillmentStatus);

public sealed record ReceiveBuyInResultDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid LineItemId,
    string ItemName,
    Guid SupplierId,
    decimal Quantity,
    decimal UnitCostSnapshot,
    FulfillmentStatus FulfillmentStatus,
    KanbanStage KanbanStage,
    Guid? AccountsPayableId,
    string? ApNumber);

public sealed record RequestPartReturnResultDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid LineItemId,
    ApprovalStatus ApprovalStatus,
    FulfillmentStatus FulfillmentStatus,
    decimal ReleasedReservedQty,
    KanbanStage KanbanStage,
    decimal GrandTotalAmount);

public sealed record ConfirmPartReturnResultDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid LineItemId,
    Guid PartId,
    decimal ReturnedQty,
    decimal ReturnUnitCost,
    decimal NewOnHandQty,
    decimal NewWeightedAvgCost,
    ApprovalStatus ApprovalStatus,
    FulfillmentStatus FulfillmentStatus,
    KanbanStage KanbanStage,
    decimal GrandTotalAmount);

public sealed record StockLedgerDto(
    long Id,
    Guid PartId,
    StockMovementType MovementType,
    StockReferenceType ReferenceType,
    Guid ReferenceId,
    string ReferenceCode,
    Guid? RoLineItemId,
    decimal OnHandDelta,
    decimal ReservedDelta,
    decimal OnHandBalanceAfter,
    decimal ReservedBalanceAfter,
    decimal UnitCost,
    Guid? PerformedByUserId,
    string? PerformedByName,
    string? Notes,
    DateTimeOffset CreatedAt);
