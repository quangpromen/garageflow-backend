using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Application.Features.Workshop.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Workshop.Queries;

public sealed record GetWorkshopKanbanQuery : IRequest<WorkshopKanbanBoardDto>;

public sealed class GetWorkshopKanbanQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetWorkshopKanbanQuery, WorkshopKanbanBoardDto>
{
    public async Task<WorkshopKanbanBoardDto> Handle(GetWorkshopKanbanQuery request, CancellationToken cancellationToken)
    {
        var activeOrders = await db.RepairOrders
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .Where(r => r.Status != RepairOrderStatus.Paid &&
                        r.Status != RepairOrderStatus.Cancelled &&
                        r.Status != RepairOrderStatus.Expired)
            .OrderBy(r => r.ReceivedAt)
            .ToListAsync(cancellationToken);

        var bays = await db.ServiceBays
            .AsNoTracking()
            .OrderBy(b => b.SortOrder)
            .ThenBy(b => b.Code)
            .ToListAsync(cancellationToken);

        var activeRoLookup = activeOrders.ToDictionary(r => r.Id);

        var bayDtos = bays.Select(b =>
        {
            RepairOrder? currentRo = b.CurrentRepairOrderId.HasValue && activeRoLookup.TryGetValue(b.CurrentRepairOrderId.Value, out var found)
                ? found
                : null;

            return new KanbanServiceBayDto(
                b.Id,
                b.Code,
                b.Name,
                b.BayType,
                b.Status,
                b.CurrentRepairOrderId,
                currentRo?.RoNumber,
                currentRo?.Vehicle?.DisplayPlate,
                b.SortOrder);
        }).ToList();

        var role = currentUser.RoleEnum;

        static string ResolveColumnKey(KanbanStage stage) => stage switch
        {
            KanbanStage.WaitingQuote or KanbanStage.WaitingApproval => "WaitingApproval",
            KanbanStage.WaitingParts => "WaitingParts",
            KanbanStage.OnBay => "OnBay",
            KanbanStage.QualityCheck => "QualityCheck",
            KanbanStage.ReadyForPickup => "ReadyForPickup",
            _ => "WaitingApproval"
        };

        var grouped = new Dictionary<string, List<object>>(StringComparer.Ordinal)
        {
            ["WaitingApproval"] = [],
            ["WaitingParts"] = [],
            ["OnBay"] = [],
            ["QualityCheck"] = [],
            ["ReadyForPickup"] = []
        };

        foreach (var ro in activeOrders)
        {
            string columnKey = ResolveColumnKey(ro.KanbanStage);
            grouped[columnKey].Add(MapKanbanCardForRole(ro, role));
        }

        var columns = new List<KanbanColumnDto>
        {
            new("WaitingApproval", "Chờ duyệt", grouped["WaitingApproval"].Count, grouped["WaitingApproval"]),
            new("WaitingParts", "Chờ phụ tùng", grouped["WaitingParts"].Count, grouped["WaitingParts"]),
            new("OnBay", "Đang trên cầu", grouped["OnBay"].Count, grouped["OnBay"]),
            new("QualityCheck", "Kiểm tra QC", grouped["QualityCheck"].Count, grouped["QualityCheck"]),
            new("ReadyForPickup", "Sẵn sàng giao", grouped["ReadyForPickup"].Count, grouped["ReadyForPickup"])
        };

        return new WorkshopKanbanBoardDto(columns, bayDtos);
    }

    private static object MapKanbanCardForRole(RepairOrder ro, UserRole? role)
    {
        string plate = ro.Vehicle?.DisplayPlate ?? string.Empty;
        string brandModel = ro.Vehicle is null ? string.Empty : $"{ro.Vehicle.Brand} {ro.Vehicle.Model}".Trim();
        string customerName = ro.Customer?.FullName ?? string.Empty;
        string customerPhone = ro.Customer?.Phone ?? string.Empty;
        string? bayName = ro.ServiceBay?.Name;

        int totalApprovedTasks = ro.LineItems.Count(li =>
            li.LineItemType == LineItemType.Labor &&
            li.ApprovalStatus == ApprovalStatus.Approved);

        int completedTasks = ro.LineItems.Count(li =>
            li.LineItemType == LineItemType.Labor &&
            li.ApprovalStatus == ApprovalStatus.Approved &&
            li.LaborTaskStatus is LaborTaskStatus.Completed or LaborTaskStatus.QcVerified);

        int pendingPartsCount = ro.LineItems.Count(li =>
            li.ApprovalStatus == ApprovalStatus.Approved &&
            li.FulfillmentStatus is FulfillmentStatus.Reserved
                or FulfillmentStatus.Shortage
                or FulfillmentStatus.OrderedBuyIn
                or FulfillmentStatus.ReturnPending);

        int shortagePartsCount = ro.LineItems.Count(li =>
            li.ApprovalStatus == ApprovalStatus.Approved &&
            li.FulfillmentStatus == FulfillmentStatus.Shortage);

        int pendingBuyInCount = ro.LineItems.Count(li =>
            li.ApprovalStatus == ApprovalStatus.Approved &&
            li.FulfillmentStatus == FulfillmentStatus.OrderedBuyIn);

        bool hasPendingSupplemental = ro.QuoteRevisions.Any(r => r.IsSupplemental && r.Status == QuoteRevisionStatus.Sent);

        string? demoRawToken = ro.QuoteRevisions
            .Where(r => r.Status == QuoteRevisionStatus.Sent && !string.IsNullOrWhiteSpace(r.DemoRawToken))
            .OrderByDescending(r => r.RevisionNumber)
            .Select(r => r.DemoRawToken)
            .FirstOrDefault();

        return role switch
        {
            UserRole.Admin => new AdminKanbanCardDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                customerName,
                customerPhone,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                bayName,
                totalApprovedTasks,
                completedTasks,
                pendingPartsCount,
                shortagePartsCount,
                hasPendingSupplemental,
                demoRawToken,
                ro.GrandTotalAmount,
                ro.CalculateNetProfitPreview(),
                ro.ReceivedAt),

            UserRole.WarehouseKeeper => new WarehouseKanbanCardDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                bayName,
                pendingPartsCount,
                shortagePartsCount,
                pendingBuyInCount,
                hasPendingSupplemental,
                ro.ReceivedAt),

            _ => new AdvisorKanbanCardDto(
                ro.Id,
                ro.RoNumber,
                plate,
                brandModel,
                customerName,
                customerPhone,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                bayName,
                totalApprovedTasks,
                completedTasks,
                pendingPartsCount,
                shortagePartsCount,
                hasPendingSupplemental,
                demoRawToken,
                ro.GrandTotalAmount,
                ro.ReceivedAt)
        };
    }
}

public sealed record GetTechnicianMyTasksQuery(Guid? TechnicianId = null)
    : IRequest<IReadOnlyList<TechnicianMyTaskItemDto>>;

public sealed class GetTechnicianMyTasksQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage)
    : IRequestHandler<GetTechnicianMyTasksQuery, IReadOnlyList<TechnicianMyTaskItemDto>>
{
    public async Task<IReadOnlyList<TechnicianMyTaskItemDto>> Handle(
        GetTechnicianMyTasksQuery request,
        CancellationToken cancellationToken)
    {
        Guid? targetTechnicianId;
        if (currentUser.RoleEnum == UserRole.Technician)
        {
            targetTechnicianId = currentUser.UserId
                ?? throw DomainException.Unauthorized("Không xác định được kỹ thuật viên.");
        }
        else
        {
            targetTechnicianId = request.TechnicianId;
        }

        var query = db.RepairOrders
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.LineItems)
                .ThenInclude(li => li.Part)
            .Include(r => r.LineItems)
                .ThenInclude(li => li.Media)
            .Where(r => r.Status == RepairOrderStatus.Approved ||
                        r.Status == RepairOrderStatus.InProgress ||
                        r.Status == RepairOrderStatus.QC);

        if (targetTechnicianId.HasValue)
        {
            Guid techId = targetTechnicianId.Value;
            query = query.Where(r => r.LineItems.Any(li =>
                li.LineItemType == LineItemType.Labor &&
                li.ApprovalStatus == ApprovalStatus.Approved &&
                li.TechnicianId == techId));
        }
        else
        {
            query = query.Where(r => r.LineItems.Any(li =>
                li.LineItemType == LineItemType.Labor &&
                li.ApprovalStatus == ApprovalStatus.Approved));
        }

        var orders = await query
            .OrderBy(r => r.ReceivedAt)
            .ToListAsync(cancellationToken);

        var techIds = orders
            .SelectMany(r => r.LineItems)
            .Where(li => li.TechnicianId.HasValue)
            .Select(li => li.TechnicianId!.Value)
            .Distinct()
            .ToList();

        var techNames = techIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Users
                .AsNoTracking()
                .Where(u => techIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var result = new List<TechnicianMyTaskItemDto>();

        foreach (var ro in orders)
        {
            string plate = ro.Vehicle?.DisplayPlate ?? string.Empty;
            string brand = ro.Vehicle?.Brand ?? string.Empty;
            string model = ro.Vehicle?.Model ?? string.Empty;
            string? bayName = ro.ServiceBay?.Name;

            var partsToInstall = ro.LineItems
                .Where(li => li.LineItemType is LineItemType.StockPart or LineItemType.BuyInPart &&
                             li.ApprovalStatus == ApprovalStatus.Approved)
                .OrderBy(li => li.Id)
                .Select(li => new TechnicianRoPartItemDto(
                    li.Id,
                    li.PartId,
                    li.ItemCode,
                    li.ItemName,
                    li.Part?.ShelfLocation,
                    li.Unit,
                    li.Quantity,
                    li.FulfillmentStatus,
                    li.Media
                        .OrderBy(m => m.UploadedAt)
                        .Select(m => new RoLineItemMediaDto(
                            m.Id,
                            m.MediaType,
                            m.ObjectKey,
                            objectStorage.GeneratePresignedReadUrl(m.ObjectKey),
                            m.ContentType,
                            m.Caption,
                            m.UploadedAt))
                        .ToList()))
                .ToList();

            var laborLines = ro.LineItems
                .Where(li => li.LineItemType == LineItemType.Labor &&
                             li.ApprovalStatus == ApprovalStatus.Approved &&
                             (!targetTechnicianId.HasValue || li.TechnicianId == targetTechnicianId.Value))
                .OrderBy(li => li.Id);

            foreach (var labor in laborLines)
            {
                string? techName = labor.TechnicianId.HasValue &&
                                   techNames.TryGetValue(labor.TechnicianId.Value, out string? name)
                    ? name
                    : null;

                var media = labor.Media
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

                result.Add(new TechnicianMyTaskItemDto(
                    labor.Id,
                    ro.Id,
                    ro.RoNumber,
                    ro.Status,
                    ro.KanbanStage,
                    plate,
                    brand,
                    model,
                    ro.IntakeOdo,
                    ro.ServiceBayId,
                    bayName,
                    labor.ItemCode,
                    labor.ItemName,
                    labor.DviRiskLevel,
                    labor.DviFindingNote,
                    ro.QcNote,
                    labor.IsWarrantyRework,
                    labor.TechnicianId,
                    techName,
                    labor.LaborTaskStatus,
                    labor.StartedAt,
                    labor.CompletedAt,
                    media,
                    partsToInstall));
            }
        }

        return result;
    }
}
