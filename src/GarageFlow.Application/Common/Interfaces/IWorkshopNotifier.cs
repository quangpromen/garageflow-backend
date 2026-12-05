using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Common.Interfaces;

public sealed record ShortagePartPayload(
    Guid LineItemId,
    Guid PartId,
    string Sku,
    string PartName,
    decimal RequestedQty,
    decimal ReservedQty,
    decimal MissingQty);

public sealed record QuoteApprovedByCustomerEvent(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    int RevisionNumber,
    bool IsSupplemental,
    int ApprovedLineCount,
    int ShortageLineCount,
    KanbanStage KanbanStage,
    DateTimeOffset OccurredAt);

public sealed record PartShortageDetectedEvent(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    IReadOnlyList<ShortagePartPayload> ShortageParts,
    DateTimeOffset OccurredAt);

public sealed record KanbanUpdatedEvent(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    Guid? ServiceBayId,
    string? ServiceBayName,
    string TriggerAction,
    DateTimeOffset OccurredAt);

public sealed record PartsReadyForBayEvent(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    Guid? ServiceBayId,
    string? ServiceBayName,
    DateTimeOffset OccurredAt);

public sealed record TechnicianTaskChangedEvent(
    Guid RepairOrderId,
    string RoNumber,
    string DisplayPlate,
    Guid LineItemId,
    string ItemName,
    Guid? TechnicianId,
    string? TechnicianName,
    LaborTaskStatus LaborTaskStatus,
    DateTimeOffset OccurredAt);

public interface IWorkshopNotifier
{
    Task NotifyQuoteApprovedByCustomerAsync(
        QuoteApprovedByCustomerEvent payload,
        CancellationToken cancellationToken = default);

    Task NotifyPartShortageDetectedAsync(
        PartShortageDetectedEvent payload,
        CancellationToken cancellationToken = default);

    Task NotifyKanbanUpdatedAsync(
        KanbanUpdatedEvent payload,
        CancellationToken cancellationToken = default);

    Task NotifyPartsReadyForBayAsync(
        PartsReadyForBayEvent payload,
        IReadOnlyCollection<Guid> assignedTechnicianIds,
        CancellationToken cancellationToken = default);

    Task NotifyTechnicianTaskChangedAsync(
        TechnicianTaskChangedEvent payload,
        CancellationToken cancellationToken = default);
}
