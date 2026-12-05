using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Workshop.Dtos;

public sealed record KanbanServiceBayDto(
    Guid Id,
    string Code,
    string Name,
    BayType BayType,
    BayStatus Status,
    Guid? CurrentRepairOrderId,
    string? CurrentRoNumber,
    string? CurrentDisplayPlate,
    int SortOrder);

// AI-RULE-06: Separate Role-Masked Kanban Card DTOs
public sealed record AdminKanbanCardDto(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    string CustomerName,
    string CustomerPhone,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    Guid? ServiceBayId,
    string? ServiceBayName,
    int TotalApprovedTasks,
    int CompletedTasks,
    int PendingPartsCount,
    int ShortagePartsCount,
    bool HasPendingSupplementalQuote,
    string? DemoRawToken,
    decimal GrandTotalAmount,
    decimal NetProfitPreview,
    DateTimeOffset ReceivedAt);

public sealed record AdvisorKanbanCardDto(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    string CustomerName,
    string CustomerPhone,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    Guid? ServiceBayId,
    string? ServiceBayName,
    int TotalApprovedTasks,
    int CompletedTasks,
    int PendingPartsCount,
    int ShortagePartsCount,
    bool HasPendingSupplementalQuote,
    string? DemoRawToken,
    decimal GrandTotalAmount,
    DateTimeOffset ReceivedAt);

public sealed record WarehouseKanbanCardDto(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    Guid? ServiceBayId,
    string? ServiceBayName,
    int PendingPartsCount,
    int ShortagePartsCount,
    int PendingBuyInCount,
    bool HasPendingSupplementalQuote,
    DateTimeOffset ReceivedAt);

public sealed record KanbanColumnDto(
    string ColumnKey,
    string Title,
    int Count,
    IReadOnlyList<object> Cards);

public sealed record WorkshopKanbanBoardDto(
    IReadOnlyList<KanbanColumnDto> Columns,
    IReadOnlyList<KanbanServiceBayDto> ServiceBays);

// AI-RULE-06: Technician My-Tasks DTOs — ZERO monetary/currency fields
public sealed record TechnicianMyTaskItemDto(
    Guid LineItemId,
    Guid RepairOrderId,
    string RoNumber,
    RepairOrderStatus RepairOrderStatus,
    KanbanStage KanbanStage,
    string DisplayPlate,
    string Brand,
    string Model,
    int IntakeOdo,
    Guid? ServiceBayId,
    string? ServiceBayName,
    string ItemCode,
    string ItemName,
    DviRiskLevel DviRiskLevel,
    string? DviFindingNote,
    string? QcNote,
    bool IsWarrantyRework,
    Guid? TechnicianId,
    string? TechnicianName,
    LaborTaskStatus LaborTaskStatus,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<RoLineItemMediaDto> Media,
    IReadOnlyList<TechnicianRoPartItemDto> PartsToInstall);

public sealed record TechnicianTaskActionResultDto(
    Guid LineItemId,
    Guid RepairOrderId,
    string RoNumber,
    string ItemCode,
    string ItemName,
    LaborTaskStatus LaborTaskStatus,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    KanbanStage KanbanStage);
