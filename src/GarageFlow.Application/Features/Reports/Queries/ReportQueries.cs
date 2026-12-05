using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Reports.Dtos;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Reports.Queries;

public sealed record GetExecutiveDashboardQuery(
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    string GroupBy = "day") : IRequest<ExecutiveDashboardDto>;

public sealed class GetExecutiveDashboardQueryHandler(
    IApplicationDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetExecutiveDashboardQuery, ExecutiveDashboardDto>
{
    public async Task<ExecutiveDashboardDto> Handle(GetExecutiveDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var from = request.FromDate ?? now.AddDays(-30);
        var toInput = request.ToDate ?? now;
        var toExclusive = toInput.TimeOfDay == TimeSpan.Zero ? toInput.AddDays(1) : toInput.AddTicks(1);
        bool groupByMonth = string.Equals(request.GroupBy?.Trim(), "month", StringComparison.OrdinalIgnoreCase);

        var invoices = await db.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Issued &&
                        i.IssuedAt >= from &&
                        i.IssuedAt < toExclusive)
            .OrderBy(i => i.IssuedAt)
            .ToListAsync(cancellationToken);

        decimal grossBilled = invoices.Sum(i => i.GrandTotalInclVat);
        decimal actualNetRevenue = invoices.Sum(i => i.NetRevenueExclVat - i.ClaimAdjustmentAmount);
        decimal vatTotal = invoices.Sum(i => i.VatTotal);
        decimal claimTotal = invoices.Sum(i => i.ClaimAdjustmentAmount);
        decimal stockCost = invoices.Sum(i => i.StockPartsCostTotal);
        decimal buyInCost = invoices.Sum(i => i.BuyInPartsCostTotal);
        decimal techCommTotal = invoices.Sum(i => i.TechnicianCommissionTotal);
        decimal netProfitTotal = invoices.Sum(i => i.NetProfitSnapshot);
        decimal marginPercent = actualNetRevenue == 0m
            ? 0m
            : Math.Round((netProfitTotal / actualNetRevenue) * 100m, 2, MidpointRounding.AwayFromZero);

        var summary = new DashboardSummaryDto(
            from,
            toInput,
            invoices.Count,
            grossBilled,
            actualNetRevenue,
            vatTotal,
            claimTotal,
            stockCost,
            buyInCost,
            techCommTotal,
            netProfitTotal,
            marginPercent);

        var series = invoices
            .GroupBy(i => groupByMonth
                ? i.IssuedAt.UtcDateTime.ToString("yyyy-MM")
                : i.IssuedAt.UtcDateTime.ToString("yyyy-MM-dd"))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new RevenueProfitPointDto(
                g.Key,
                g.Count(),
                g.Sum(i => i.NetRevenueExclVat - i.ClaimAdjustmentAmount),
                g.Sum(i => i.NetProfitSnapshot),
                g.Sum(i => i.VatTotal)))
            .ToList();

        var roIds = invoices.Select(i => i.RepairOrderId).Distinct().ToList();
        var verifiedLaborLines = roIds.Count == 0
            ? []
            : await db.RoLineItems
                .AsNoTracking()
                .Where(li => roIds.Contains(li.RepairOrderId) &&
                             li.LineItemType == LineItemType.Labor &&
                             li.ApprovalStatus == ApprovalStatus.Approved &&
                             li.LaborTaskStatus == LaborTaskStatus.QcVerified)
                .ToListAsync(cancellationToken);

        var techUsers = await db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Technician)
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var techPerformance = verifiedLaborLines
            .GroupBy(li => li.TechnicianId)
            .Select(g =>
            {
                User? user = g.Key.HasValue ? techUsers.GetValueOrDefault(g.Key.Value) : null;
                return new TechnicianPerformanceDto(
                    g.Key,
                    user?.FullName ?? "Chưa phân công",
                    user?.Specialty,
                    g.Count(),
                    g.Count(x => x.IsWarrantyRework),
                    g.Sum(x => x.NetAmount),
                    g.Sum(x => x.CommissionAmountSnapshot));
            })
            .OrderByDescending(t => t.CommissionEarnedTotal)
            .ThenByDescending(t => t.CompletedTaskCount)
            .ToList();

        var lowStockParts = await db.Parts
            .AsNoTracking()
            .Where(p => p.IsActive && (p.OnHandQty <= p.MinStock || (p.OnHandQty - p.ReservedQty) <= p.MinStock))
            .OrderBy(p => p.OnHandQty - p.ReservedQty)
            .ThenBy(p => p.Sku)
            .Select(p => new LowStockPartDto(
                p.Id,
                p.Sku,
                p.Name,
                p.Category,
                p.Unit,
                p.ShelfLocation,
                p.OnHandQty,
                p.ReservedQty,
                p.OnHandQty - p.ReservedQty,
                p.MinStock))
            .ToListAsync(cancellationToken);

        var openArs = await db.AccountsReceivables
            .AsNoTracking()
            .Include(ar => ar.Customer)
            .Include(ar => ar.RepairOrder)
            .Include(ar => ar.Invoice)
            .Where(ar => ar.Status != DebtStatus.Paid &&
                         ar.RemainingAmount > 0m &&
                         ar.Invoice != null &&
                         ar.Invoice.Status == InvoiceStatus.Issued)
            .ToListAsync(cancellationToken);

        var overdueArList = openArs
            .Where(ar => ar.DueDate < today)
            .OrderBy(ar => ar.DueDate)
            .ToList();

        var arSummary = new DebtAgingSummaryDto(
            openArs.Count,
            openArs.Sum(ar => ar.RemainingAmount),
            overdueArList.Count,
            overdueArList.Sum(ar => ar.RemainingAmount));

        var overdueArItems = overdueArList
            .Take(20)
            .Select(ar => new OverdueReceivableItemDto(
                ar.Id,
                ar.ArNumber,
                ar.Customer?.FullName ?? string.Empty,
                ar.Customer?.CustomerType ?? CustomerType.Individual,
                ar.RepairOrder?.RoNumber ?? string.Empty,
                ar.RemainingAmount,
                ar.DueDate,
                today.DayNumber - ar.DueDate.DayNumber))
            .ToList();

        var openAps = await db.AccountsPayables
            .AsNoTracking()
            .Include(ap => ap.Supplier)
            .Where(ap => ap.Status != DebtStatus.Paid && ap.RemainingAmount > 0m)
            .ToListAsync(cancellationToken);

        var overdueApList = openAps
            .Where(ap => ap.DueDate < today)
            .OrderBy(ap => ap.DueDate)
            .ToList();

        var apSummary = new DebtAgingSummaryDto(
            openAps.Count,
            openAps.Sum(ap => ap.RemainingAmount),
            overdueApList.Count,
            overdueApList.Sum(ap => ap.RemainingAmount));

        var overdueApItems = overdueApList
            .Take(20)
            .Select(ap => new OverduePayableItemDto(
                ap.Id,
                ap.ApNumber,
                ap.Supplier?.Name ?? string.Empty,
                ap.SourceType,
                ap.RemainingAmount,
                ap.DueDate,
                today.DayNumber - ap.DueDate.DayNumber))
            .ToList();

        return new ExecutiveDashboardDto(
            summary,
            series,
            techPerformance,
            lowStockParts,
            arSummary,
            apSummary,
            overdueArItems,
            overdueApItems);
    }
}

public sealed record GetMaintenanceRemindersQuery(
    ReminderStatus? Status = null,
    Guid? VehicleId = null,
    Guid? CustomerId = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<MaintenanceReminderDto>>;

public sealed class GetMaintenanceRemindersQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetMaintenanceRemindersQuery, PagedResult<MaintenanceReminderDto>>
{
    public async Task<PagedResult<MaintenanceReminderDto>> Handle(
        GetMaintenanceRemindersQuery request,
        CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.MaintenanceReminders
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.LastRepairOrder)
            .AsQueryable();

        if (request.Status.HasValue)
            query = query.Where(r => r.Status == request.Status.Value);

        if (request.VehicleId.HasValue)
            query = query.Where(r => r.VehicleId == request.VehicleId.Value);

        if (request.CustomerId.HasValue)
            query = query.Where(r => r.CustomerId == request.CustomerId.Value);

        int totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(r => r.Status != ReminderStatus.Pending)
            .ThenBy(r => r.DueDate)
            .ThenByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new MaintenanceReminderDto(
            r.Id,
            r.VehicleId,
            r.Vehicle?.DisplayPlate ?? string.Empty,
            r.Vehicle is null ? string.Empty : $"{r.Vehicle.Brand} {r.Vehicle.Model}",
            r.CustomerId,
            r.Customer?.FullName ?? string.Empty,
            r.Customer?.Phone ?? string.Empty,
            r.LastRepairOrderId,
            r.LastRepairOrder?.RoNumber ?? string.Empty,
            r.LastRepairOrder?.PaidAt,
            r.TriggerReason,
            r.DueDate,
            r.Status,
            r.CreatedAt,
            r.SentAt)).ToList();

        return new PagedResult<MaintenanceReminderDto>(items, totalCount, page, pageSize);
    }
}

public sealed record GetAuditLogsQuery(
    Guid? UserId = null,
    string? Action = null,
    string? EntityName = null,
    string? EntityId = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<AuditLogDto>>;

public sealed class GetAuditLogsQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
{
    public async Task<PagedResult<AuditLogDto>> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (request.UserId.HasValue)
            query = query.Where(a => a.UserId == request.UserId.Value);

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            string actionTerm = request.Action.Trim().ToLowerInvariant();
            query = query.Where(a => a.Action.ToLower().Contains(actionTerm));
        }

        if (!string.IsNullOrWhiteSpace(request.EntityName))
        {
            string entityTerm = request.EntityName.Trim().ToLowerInvariant();
            query = query.Where(a => a.EntityName.ToLower() == entityTerm);
        }

        if (!string.IsNullOrWhiteSpace(request.EntityId))
        {
            string idTerm = request.EntityId.Trim();
            query = query.Where(a => a.EntityId == idTerm);
        }

        if (request.FromDate.HasValue)
            query = query.Where(a => a.CreatedAt >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(a => a.CreatedAt <= request.ToDate.Value);

        int totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto(
                a.Id,
                a.UserId,
                a.ActorName,
                a.ActorRole,
                a.IpAddress,
                a.Action,
                a.EntityName,
                a.EntityId,
                a.OldValues,
                a.NewValues,
                a.Reason,
                a.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogDto>(items, totalCount, page, pageSize);
    }
}
