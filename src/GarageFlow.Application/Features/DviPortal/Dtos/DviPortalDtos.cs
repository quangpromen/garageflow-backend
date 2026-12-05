using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.DviPortal.Dtos;

// AI-RULE-06: Customer DVI DTOs contain ZERO cost, ZERO commission, ZERO profit fields.
public sealed record DviQuoteLineItemDto(
    Guid Id,
    LineItemType LineItemType,
    DviRiskLevel DviRiskLevel,
    bool IsMandatory,
    ApprovalStatus ApprovalStatus,
    FulfillmentStatus FulfillmentStatus,
    string ItemCode,
    string ItemName,
    string? DviFindingNote,
    string Unit,
    decimal Quantity,
    decimal UnitPriceSnapshot,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal VatRate,
    decimal VatAmount,
    decimal TotalAmount,
    int WarrantyMonths,
    int WarrantyKm,
    IReadOnlyList<RoLineItemMediaDto> Media);

public sealed record DviRiskGroupsDto(
    IReadOnlyList<DviQuoteLineItemDto> Red,
    IReadOnlyList<DviQuoteLineItemDto> Yellow,
    IReadOnlyList<DviQuoteLineItemDto> Green);

public sealed record DviQuoteViewDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid QuoteRevisionId,
    int RevisionNumber,
    bool IsSupplemental,
    RepairOrderStatus RepairOrderStatus,
    QuoteRevisionStatus QuoteStatus,
    bool IsExpired,
    bool CanRespond,
    DateTimeOffset? SentAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? RespondedAt,
    string DisplayPlate,
    string Brand,
    string Model,
    int? ModelYear,
    string? Color,
    int IntakeOdo,
    short FuelLevelPercent,
    string CustomerName,
    string MaskedCustomerPhone,
    string CustomerSymptoms,
    string? ExteriorConditionNote,
    string? DiagnosticSummary,
    decimal SubtotalAmount,
    decimal OrderDiscountPercent,
    decimal OrderDiscountAmount,
    decimal TotalDiscountAmount,
    decimal VatAmount,
    decimal GrandTotalAmount,
    IReadOnlyList<RoIntakeMediaDto> IntakeMedia,
    DviRiskGroupsDto Groups,
    IReadOnlyList<DviQuoteLineItemDto> LineItems);

public sealed record DviApprovedLineSummaryDto(
    Guid Id,
    string ItemCode,
    string ItemName,
    ApprovalStatus ApprovalStatus,
    FulfillmentStatus FulfillmentStatus,
    decimal Quantity,
    decimal ReservedQty,
    decimal TotalAmount);

public sealed record DviApproveResponseDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid QuoteRevisionId,
    int RevisionNumber,
    bool IsSupplemental,
    RepairOrderStatus RepairOrderStatus,
    KanbanStage KanbanStage,
    QuoteRevisionStatus QuoteStatus,
    DateTimeOffset RespondedAt,
    bool IsIdempotentReplay,
    decimal GrandTotalAmount,
    int ApprovedLineCount,
    int DeclinedLineCount,
    int ShortageLineCount,
    IReadOnlyList<DviApprovedLineSummaryDto> Lines);

public sealed record DviDeclineResponseDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid QuoteRevisionId,
    int RevisionNumber,
    bool IsSupplemental,
    RepairOrderStatus RepairOrderStatus,
    KanbanStage KanbanStage,
    QuoteRevisionStatus QuoteStatus,
    DateTimeOffset RespondedAt,
    bool IsIdempotentReplay);
