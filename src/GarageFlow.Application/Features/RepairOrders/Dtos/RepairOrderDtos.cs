using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.RepairOrders.Dtos;

public sealed record RoIntakeMediaDto(
    Guid Id,
    IntakeMediaSlot Slot,
    string ObjectKey,
    string Url,
    string ContentType,
    long FileSizeBytes,
    string? Caption,
    DateTimeOffset UploadedAt);

public sealed record RoLineItemMediaDto(
    Guid Id,
    MediaType MediaType,
    string ObjectKey,
    string Url,
    string ContentType,
    string? Caption,
    DateTimeOffset UploadedAt);

public sealed record RoQuoteRevisionSummaryDto(
    Guid Id,
    int RevisionNumber,
    bool IsSupplemental,
    QuoteRevisionStatus Status,
    DateTimeOffset? SentAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? RespondedAt,
    string? VerifiedPhoneLast4,
    string? CustomerFeedback,
    string? DemoMagicLinkPath = null);

public sealed record SendQuoteResponseDto(
    Guid RepairOrderId,
    string RoNumber,
    Guid QuoteRevisionId,
    int RevisionNumber,
    bool IsSupplemental,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    string RawToken,
    string MagicLinkPath,
    DateTimeOffset SentAt,
    DateTimeOffset ExpiresAt,
    decimal GrandTotalAmount,
    decimal EffectiveDiscountPercent);

// =========================================================================
// AI-RULE-06: Physical DTO Masking — 4 Completely Separate Role DTO Classes
// =========================================================================

// 1. ADMIN DTOs (Full visibility including cost, commission & net profit)
public sealed record AdminRoLineItemDto(
    Guid Id,
    Guid QuoteRevisionId,
    LineItemType LineItemType,
    DviRiskLevel DviRiskLevel,
    bool IsMandatory,
    bool IsWarrantyRework,
    ApprovalStatus ApprovalStatus,
    Guid? PartId,
    Guid? SupplierId,
    string? SupplierName,
    Guid? TechnicianId,
    string? TechnicianName,
    string ItemCode,
    string ItemName,
    string? DviFindingNote,
    string Unit,
    decimal Quantity,
    decimal ReservedQty,
    decimal IssuedQty,
    decimal EstimatedUnitCost,
    decimal UnitCostSnapshot,
    decimal UnitPriceSnapshot,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal VatRate,
    decimal VatAmount,
    decimal TotalAmount,
    decimal CommissionPercentSnapshot,
    decimal CommissionAmountSnapshot,
    FulfillmentStatus FulfillmentStatus,
    LaborTaskStatus LaborTaskStatus,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int WarrantyMonths,
    int WarrantyKm,
    DateOnly? WarrantyExpiresAt,
    IReadOnlyList<RoLineItemMediaDto> Media);

public sealed record AdminRoDetailDto(
    Guid Id,
    string RoNumber,
    Guid VehicleId,
    string DisplayPlate,
    string VehicleBrandModel,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    CustomerType CustomerType,
    Guid ServiceAdvisorId,
    string ServiceAdvisorName,
    Guid? QcInspectorId,
    Guid? ServiceBayId,
    string? ServiceBayName,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    int IntakeOdo,
    short FuelLevelPercent,
    string CustomerSymptoms,
    string? ExteriorConditionNote,
    string? PersonalBelongingsNote,
    string? DiagnosticSummary,
    string? QcNote,
    decimal SubtotalAmount,
    decimal OrderDiscountPercent,
    decimal OrderDiscountAmount,
    decimal TotalDiscountAmount,
    decimal EffectiveDiscountPercent,
    Guid? DiscountApprovedByAdminId,
    decimal VatAmount,
    decimal GrandTotalAmount,
    decimal NetProfitPreview,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? QuotedAt,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? InProgressAt,
    DateTimeOffset? QcSubmittedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? ExpiredAt,
    string? CancelReason,
    IReadOnlyList<RoIntakeMediaDto> IntakeMedia,
    IReadOnlyList<RoQuoteRevisionSummaryDto> QuoteRevisions,
    IReadOnlyList<AdminRoLineItemDto> LineItems);

public sealed record AdminRoListItemDto(
    Guid Id,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    string CustomerName,
    string CustomerPhone,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    int IntakeOdo,
    decimal GrandTotalAmount,
    decimal NetProfitPreview,
    DateTimeOffset ReceivedAt);

// 2. SERVICE ADVISOR DTOs (Sales figures only — NO cost, NO net profit, NO commission)
public sealed record AdvisorRoLineItemDto(
    Guid Id,
    Guid QuoteRevisionId,
    LineItemType LineItemType,
    DviRiskLevel DviRiskLevel,
    bool IsMandatory,
    bool IsWarrantyRework,
    ApprovalStatus ApprovalStatus,
    Guid? PartId,
    Guid? SupplierId,
    string? SupplierName,
    Guid? TechnicianId,
    string? TechnicianName,
    string ItemCode,
    string ItemName,
    string? DviFindingNote,
    string Unit,
    decimal Quantity,
    decimal ReservedQty,
    decimal IssuedQty,
    decimal UnitPriceSnapshot,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal VatRate,
    decimal VatAmount,
    decimal TotalAmount,
    FulfillmentStatus FulfillmentStatus,
    LaborTaskStatus LaborTaskStatus,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int WarrantyMonths,
    int WarrantyKm,
    DateOnly? WarrantyExpiresAt,
    IReadOnlyList<RoLineItemMediaDto> Media);

public sealed record AdvisorRoDetailDto(
    Guid Id,
    string RoNumber,
    Guid VehicleId,
    string DisplayPlate,
    string VehicleBrandModel,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    CustomerType CustomerType,
    Guid ServiceAdvisorId,
    string ServiceAdvisorName,
    Guid? QcInspectorId,
    Guid? ServiceBayId,
    string? ServiceBayName,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    int IntakeOdo,
    short FuelLevelPercent,
    string CustomerSymptoms,
    string? ExteriorConditionNote,
    string? PersonalBelongingsNote,
    string? DiagnosticSummary,
    string? QcNote,
    decimal SubtotalAmount,
    decimal OrderDiscountPercent,
    decimal OrderDiscountAmount,
    decimal TotalDiscountAmount,
    decimal EffectiveDiscountPercent,
    Guid? DiscountApprovedByAdminId,
    decimal VatAmount,
    decimal GrandTotalAmount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? QuotedAt,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? InProgressAt,
    DateTimeOffset? QcSubmittedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? ExpiredAt,
    string? CancelReason,
    IReadOnlyList<RoIntakeMediaDto> IntakeMedia,
    IReadOnlyList<RoQuoteRevisionSummaryDto> QuoteRevisions,
    IReadOnlyList<AdvisorRoLineItemDto> LineItems);

public sealed record AdvisorRoListItemDto(
    Guid Id,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    string CustomerName,
    string CustomerPhone,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    int IntakeOdo,
    decimal GrandTotalAmount,
    DateTimeOffset ReceivedAt);

// 3. WAREHOUSE KEEPER DTOs (NO customer sell prices, NO discounts, NO VAT, NO totals, NO RO costs)
public sealed record WarehouseRoPartItemDto(
    Guid Id,
    Guid QuoteRevisionId,
    LineItemType LineItemType,
    ApprovalStatus ApprovalStatus,
    Guid? PartId,
    string Sku,
    string ItemName,
    string? ShelfLocation,
    string Unit,
    decimal Quantity,
    decimal ReservedQty,
    decimal IssuedQty,
    Guid? SupplierId,
    string? SupplierName,
    FulfillmentStatus FulfillmentStatus);

public sealed record WarehouseRoDetailDto(
    Guid Id,
    string RoNumber,
    Guid VehicleId,
    string DisplayPlate,
    string VehicleBrandModel,
    Guid ServiceAdvisorId,
    string ServiceAdvisorName,
    Guid? ServiceBayId,
    string? ServiceBayName,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? ApprovedAt,
    IReadOnlyList<WarehouseRoPartItemDto> Parts);

public sealed record WarehouseRoListItemDto(
    Guid Id,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    string? ServiceBayName,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    int PendingPartsCount,
    DateTimeOffset ReceivedAt);

// 4. TECHNICIAN DTOs (ZERO monetary/currency fields anywhere)
public sealed record TechnicianTaskDto(
    Guid Id,
    string ItemCode,
    string ItemName,
    DviRiskLevel DviRiskLevel,
    string? DviFindingNote,
    bool IsWarrantyRework,
    Guid? TechnicianId,
    string? TechnicianName,
    LaborTaskStatus LaborTaskStatus,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<RoLineItemMediaDto> Media);

public sealed record TechnicianRoPartItemDto(
    Guid Id,
    Guid? PartId,
    string Sku,
    string ItemName,
    string? ShelfLocation,
    string Unit,
    decimal Quantity,
    FulfillmentStatus FulfillmentStatus,
    IReadOnlyList<RoLineItemMediaDto> Media);

public sealed record TechnicianRoDetailDto(
    Guid Id,
    string RoNumber,
    string DisplayPlate,
    string Brand,
    string Model,
    int IntakeOdo,
    Guid? ServiceBayId,
    string? ServiceBayName,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    string CustomerSymptoms,
    string? DiagnosticSummary,
    string? QcNote,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? InProgressAt,
    IReadOnlyList<RoIntakeMediaDto> IntakeMedia,
    IReadOnlyList<TechnicianTaskDto> LaborTasks,
    IReadOnlyList<TechnicianRoPartItemDto> PartsToInstall);

public sealed record TechnicianRoListItemDto(
    Guid Id,
    string RoNumber,
    string DisplayPlate,
    string VehicleBrandModel,
    string? ServiceBayName,
    RepairOrderStatus Status,
    KanbanStage KanbanStage,
    int LaborTaskCount,
    DateTimeOffset ReceivedAt);

public static class RepairOrderDtoMapper
{
    public static async Task<object> LoadDetailForRoleAsync(
        IApplicationDbContext db,
        IObjectStorageService objectStorage,
        Guid repairOrderId,
        UserRole? role,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default)
    {
        var ro = await db.RepairOrders
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.ServiceBay)
            .Include(r => r.IntakeMedia)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
                .ThenInclude(li => li.Part)
            .Include(r => r.LineItems)
                .ThenInclude(li => li.Supplier)
            .Include(r => r.LineItems)
                .ThenInclude(li => li.Media)
            .FirstOrDefaultAsync(r => r.Id == repairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{repairOrderId}'.");

        if (role == UserRole.Technician &&
            (!currentUserId.HasValue || !ro.LineItems.Any(li => li.TechnicianId == currentUserId.Value)))
        {
            throw DomainException.Forbidden("Kỹ thuật viên chỉ được xem các lệnh sửa chữa có phân công hạng mục cho mình.");
        }

        var userIds = new HashSet<Guid> { ro.ServiceAdvisorId };
        foreach (var li in ro.LineItems)
        {
            if (li.TechnicianId.HasValue)
            {
                userIds.Add(li.TechnicianId.Value);
            }
        }

        var userNames = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return MapDetailForRole(ro, role, userNames, objectStorage, currentUserId);
    }

    public static object MapDetailForRole(
        RepairOrder ro,
        UserRole? role,
        IReadOnlyDictionary<Guid, string> userNames,
        IObjectStorageService objectStorage,
        Guid? currentUserId = null)
    {
        string plate = ro.Vehicle?.DisplayPlate ?? string.Empty;
        string brand = ro.Vehicle?.Brand ?? string.Empty;
        string model = ro.Vehicle?.Model ?? string.Empty;
        string brandModel = string.IsNullOrWhiteSpace(brand) ? model : $"{brand} {model}".Trim();
        string customerName = ro.Customer?.FullName ?? string.Empty;
        string customerPhone = ro.Customer?.Phone ?? string.Empty;
        CustomerType customerType = ro.Customer?.CustomerType ?? CustomerType.Individual;
        string advisorName = userNames.TryGetValue(ro.ServiceAdvisorId, out string? adv) ? adv : string.Empty;
        string? bayName = ro.ServiceBay?.Name;

        var intakeMedia = ro.IntakeMedia
            .OrderBy(m => m.UploadedAt)
            .Select(m => new RoIntakeMediaDto(
                m.Id,
                m.Slot,
                m.ObjectKey,
                objectStorage.GeneratePresignedReadUrl(m.ObjectKey),
                m.ContentType,
                m.FileSizeBytes,
                m.Caption,
                m.UploadedAt))
            .ToList();

        bool canSeeDemoMagicLink = role is UserRole.Admin or UserRole.ServiceAdvisor;

        var revisions = ro.QuoteRevisions
            .OrderBy(r => r.RevisionNumber)
            .Select(r => new RoQuoteRevisionSummaryDto(
                r.Id,
                r.RevisionNumber,
                r.IsSupplemental,
                r.Status,
                r.SentAt,
                r.ExpiresAt,
                r.RespondedAt,
                r.VerifiedPhoneLast4,
                r.CustomerFeedback,
                canSeeDemoMagicLink && !string.IsNullOrWhiteSpace(r.DemoRawToken)
                    ? $"/quote/{r.DemoRawToken}"
                    : null))
            .ToList();

        var orderedLines = ro.LineItems.OrderBy(li => li.Id).ToList();

        List<RoLineItemMediaDto> MapLineMedia(RoLineItem li) => li.Media
            .OrderBy(m => m.UploadedAt)
            .Select(m => new RoLineItemMediaDto(
                m.Id,
                m.MediaType,
                m.ObjectKey,
                objectStorage.GeneratePresignedReadUrl(m.ObjectKey),
                m.ContentType,
                m.Caption,
                m.UploadedAt))
            .ToList();

        return role switch
        {
            UserRole.Admin => new AdminRoDetailDto(
                ro.Id,
                ro.RoNumber,
                ro.VehicleId,
                plate,
                brandModel,
                ro.CustomerId,
                customerName,
                customerPhone,
                customerType,
                ro.ServiceAdvisorId,
                advisorName,
                ro.QcInspectorId,
                ro.ServiceBayId,
                bayName,
                ro.Status,
                ro.KanbanStage,
                ro.IntakeOdo,
                ro.FuelLevelPercent,
                ro.CustomerSymptoms,
                ro.ExteriorConditionNote,
                ro.PersonalBelongingsNote,
                ro.DiagnosticSummary,
                ro.QcNote,
                ro.SubtotalAmount,
                ro.OrderDiscountPercent,
                ro.OrderDiscountAmount,
                ro.TotalDiscountAmount,
                ro.GetEffectiveDiscountPercent(),
                ro.DiscountApprovedByAdminId,
                ro.VatAmount,
                ro.GrandTotalAmount,
                ro.CalculateNetProfitPreview(),
                ro.ReceivedAt,
                ro.QuotedAt,
                ro.ApprovedAt,
                ro.InProgressAt,
                ro.QcSubmittedAt,
                ro.CompletedAt,
                ro.PaidAt,
                ro.CancelledAt,
                ro.ExpiredAt,
                ro.CancelReason,
                intakeMedia,
                revisions,
                orderedLines.Select(li => new AdminRoLineItemDto(
                    li.Id,
                    li.QuoteRevisionId,
                    li.LineItemType,
                    li.DviRiskLevel,
                    li.IsMandatory,
                    li.IsWarrantyRework,
                    li.ApprovalStatus,
                    li.PartId,
                    li.SupplierId,
                    li.Supplier?.Name,
                    li.TechnicianId,
                    li.TechnicianId.HasValue && userNames.TryGetValue(li.TechnicianId.Value, out string? tech) ? tech : null,
                    li.ItemCode,
                    li.ItemName,
                    li.DviFindingNote,
                    li.Unit,
                    li.Quantity,
                    li.ReservedQty,
                    li.IssuedQty,
                    li.EstimatedUnitCost,
                    li.UnitCostSnapshot,
                    li.UnitPriceSnapshot,
                    li.DiscountPercent,
                    li.DiscountAmount,
                    li.NetAmount,
                    li.VatRate,
                    li.VatAmount,
                    li.TotalAmount,
                    li.CommissionPercentSnapshot,
                    li.CommissionAmountSnapshot,
                    li.FulfillmentStatus,
                    li.LaborTaskStatus,
                    li.StartedAt,
                    li.CompletedAt,
                    li.WarrantyMonths,
                    li.WarrantyKm,
                    li.WarrantyExpiresAt,
                    MapLineMedia(li))).ToList()),

            UserRole.WarehouseKeeper => new WarehouseRoDetailDto(
                ro.Id,
                ro.RoNumber,
                ro.VehicleId,
                plate,
                brandModel,
                ro.ServiceAdvisorId,
                advisorName,
                ro.ServiceBayId,
                bayName,
                ro.Status,
                ro.KanbanStage,
                ro.ReceivedAt,
                ro.ApprovedAt,
                orderedLines
                    .Where(li => li.LineItemType is LineItemType.StockPart or LineItemType.BuyInPart)
                    .Select(li => new WarehouseRoPartItemDto(
                        li.Id,
                        li.QuoteRevisionId,
                        li.LineItemType,
                        li.ApprovalStatus,
                        li.PartId,
                        li.ItemCode,
                        li.ItemName,
                        li.Part?.ShelfLocation,
                        li.Unit,
                        li.Quantity,
                        li.ReservedQty,
                        li.IssuedQty,
                        li.SupplierId,
                        li.Supplier?.Name,
                        li.FulfillmentStatus))
                    .ToList()),

            UserRole.Technician => new TechnicianRoDetailDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brand,
                model,
                ro.IntakeOdo,
                ro.ServiceBayId,
                bayName,
                ro.Status,
                ro.KanbanStage,
                ro.CustomerSymptoms,
                ro.DiagnosticSummary,
                ro.QcNote,
                ro.ReceivedAt,
                ro.InProgressAt,
                intakeMedia,
                orderedLines
                    .Where(li => li.LineItemType == LineItemType.Labor &&
                                 li.ApprovalStatus == ApprovalStatus.Approved &&
                                 (!currentUserId.HasValue || li.TechnicianId == currentUserId.Value))
                    .Select(li => new TechnicianTaskDto(
                        li.Id,
                        li.ItemCode,
                        li.ItemName,
                        li.DviRiskLevel,
                        li.DviFindingNote,
                        li.IsWarrantyRework,
                        li.TechnicianId,
                        li.TechnicianId.HasValue && userNames.TryGetValue(li.TechnicianId.Value, out string? tech) ? tech : null,
                        li.LaborTaskStatus,
                        li.StartedAt,
                        li.CompletedAt,
                        MapLineMedia(li)))
                    .ToList(),
                orderedLines
                    .Where(li => li.LineItemType is LineItemType.StockPart or LineItemType.BuyInPart && li.ApprovalStatus == ApprovalStatus.Approved)
                    .Select(li => new TechnicianRoPartItemDto(
                        li.Id,
                        li.PartId,
                        li.ItemCode,
                        li.ItemName,
                        li.Part?.ShelfLocation,
                        li.Unit,
                        li.Quantity,
                        li.FulfillmentStatus,
                        MapLineMedia(li)))
                    .ToList()),

            _ => new AdvisorRoDetailDto(
                ro.Id,
                ro.RoNumber,
                ro.VehicleId,
                plate,
                brandModel,
                ro.CustomerId,
                customerName,
                customerPhone,
                customerType,
                ro.ServiceAdvisorId,
                advisorName,
                ro.QcInspectorId,
                ro.ServiceBayId,
                bayName,
                ro.Status,
                ro.KanbanStage,
                ro.IntakeOdo,
                ro.FuelLevelPercent,
                ro.CustomerSymptoms,
                ro.ExteriorConditionNote,
                ro.PersonalBelongingsNote,
                ro.DiagnosticSummary,
                ro.QcNote,
                ro.SubtotalAmount,
                ro.OrderDiscountPercent,
                ro.OrderDiscountAmount,
                ro.TotalDiscountAmount,
                ro.GetEffectiveDiscountPercent(),
                ro.DiscountApprovedByAdminId,
                ro.VatAmount,
                ro.GrandTotalAmount,
                ro.ReceivedAt,
                ro.QuotedAt,
                ro.ApprovedAt,
                ro.InProgressAt,
                ro.QcSubmittedAt,
                ro.CompletedAt,
                ro.PaidAt,
                ro.CancelledAt,
                ro.ExpiredAt,
                ro.CancelReason,
                intakeMedia,
                revisions,
                orderedLines.Select(li => new AdvisorRoLineItemDto(
                    li.Id,
                    li.QuoteRevisionId,
                    li.LineItemType,
                    li.DviRiskLevel,
                    li.IsMandatory,
                    li.IsWarrantyRework,
                    li.ApprovalStatus,
                    li.PartId,
                    li.SupplierId,
                    li.Supplier?.Name,
                    li.TechnicianId,
                    li.TechnicianId.HasValue && userNames.TryGetValue(li.TechnicianId.Value, out string? tech) ? tech : null,
                    li.ItemCode,
                    li.ItemName,
                    li.DviFindingNote,
                    li.Unit,
                    li.Quantity,
                    li.ReservedQty,
                    li.IssuedQty,
                    li.UnitPriceSnapshot,
                    li.DiscountPercent,
                    li.DiscountAmount,
                    li.NetAmount,
                    li.VatRate,
                    li.VatAmount,
                    li.TotalAmount,
                    li.FulfillmentStatus,
                    li.LaborTaskStatus,
                    li.StartedAt,
                    li.CompletedAt,
                    li.WarrantyMonths,
                    li.WarrantyKm,
                    li.WarrantyExpiresAt,
                    MapLineMedia(li))).ToList())
        };
    }

    public static object MapListItemForRole(RepairOrder ro, UserRole? role, Guid? currentUserId = null)
    {
        string plate = ro.Vehicle?.DisplayPlate ?? string.Empty;
        string brandModel = ro.Vehicle is null ? string.Empty : $"{ro.Vehicle.Brand} {ro.Vehicle.Model}".Trim();
        string customerName = ro.Customer?.FullName ?? string.Empty;
        string customerPhone = ro.Customer?.Phone ?? string.Empty;
        string? bayName = ro.ServiceBay?.Name;

        return role switch
        {
            UserRole.Admin => new AdminRoListItemDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                customerName,
                customerPhone,
                ro.Status,
                ro.KanbanStage,
                ro.IntakeOdo,
                ro.GrandTotalAmount,
                ro.CalculateNetProfitPreview(),
                ro.ReceivedAt),

            UserRole.WarehouseKeeper => new WarehouseRoListItemDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                bayName,
                ro.Status,
                ro.KanbanStage,
                ro.LineItems.Count(li =>
                    li.ApprovalStatus == ApprovalStatus.Approved &&
                    li.FulfillmentStatus is FulfillmentStatus.Reserved
                        or FulfillmentStatus.Shortage
                        or FulfillmentStatus.OrderedBuyIn
                        or FulfillmentStatus.ReturnPending),
                ro.ReceivedAt),

            UserRole.Technician => new TechnicianRoListItemDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                bayName,
                ro.Status,
                ro.KanbanStage,
                ro.LineItems.Count(li =>
                    li.LineItemType == LineItemType.Labor &&
                    li.ApprovalStatus == ApprovalStatus.Approved &&
                    (!currentUserId.HasValue || li.TechnicianId == currentUserId.Value)),
                ro.ReceivedAt),

            _ => new AdvisorRoListItemDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                customerName,
                customerPhone,
                ro.Status,
                ro.KanbanStage,
                ro.IntakeOdo,
                ro.GrandTotalAmount,
                ro.ReceivedAt)
        };
    }
}
