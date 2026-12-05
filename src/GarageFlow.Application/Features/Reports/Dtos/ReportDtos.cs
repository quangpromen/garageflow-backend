using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Reports.Dtos;

public sealed record DashboardSummaryDto(
    DateTimeOffset FromDate,
    DateTimeOffset ToDate,
    int IssuedInvoiceCount,
    decimal GrossBilledInclVat,
    decimal ActualNetRevenueExclVat,
    decimal VatCollectedTotal,
    decimal ClaimAdjustmentTotal,
    decimal StockPartsCostTotal,
    decimal BuyInPartsCostTotal,
    decimal TechnicianCommissionTotal,
    decimal NetProfitTotal,
    decimal NetProfitMarginPercent);

public sealed record RevenueProfitPointDto(
    string PeriodKey,
    int InvoiceCount,
    decimal ActualNetRevenueExclVat,
    decimal NetProfitTotal,
    decimal VatCollectedTotal);

public sealed record TechnicianPerformanceDto(
    Guid? TechnicianId,
    string TechnicianName,
    string? Specialty,
    int CompletedTaskCount,
    int WarrantyReworkCount,
    decimal LaborRevenueExclVat,
    decimal CommissionEarnedTotal);

public sealed record LowStockPartDto(
    Guid PartId,
    string Sku,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal OnHandQty,
    decimal ReservedQty,
    decimal AvailableQty,
    decimal MinStock);

public sealed record DebtAgingSummaryDto(
    int OpenCount,
    decimal TotalRemainingAmount,
    int OverdueCount,
    decimal OverdueRemainingAmount);

public sealed record OverdueReceivableItemDto(
    Guid Id,
    string ArNumber,
    string CustomerName,
    CustomerType CustomerType,
    string RoNumber,
    decimal RemainingAmount,
    DateOnly DueDate,
    int DaysOverdue);

public sealed record OverduePayableItemDto(
    Guid Id,
    string ApNumber,
    string SupplierName,
    PayableSourceType SourceType,
    decimal RemainingAmount,
    DateOnly DueDate,
    int DaysOverdue);

public sealed record ExecutiveDashboardDto(
    DashboardSummaryDto Summary,
    IReadOnlyList<RevenueProfitPointDto> RevenueProfitSeries,
    IReadOnlyList<TechnicianPerformanceDto> TechnicianPerformance,
    IReadOnlyList<LowStockPartDto> LowStockParts,
    DebtAgingSummaryDto ReceivablesSummary,
    DebtAgingSummaryDto PayablesSummary,
    IReadOnlyList<OverdueReceivableItemDto> OverdueReceivables,
    IReadOnlyList<OverduePayableItemDto> OverduePayables);

public sealed record MaintenanceReminderDto(
    Guid Id,
    Guid VehicleId,
    string DisplayPlate,
    string VehicleBrandModel,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    Guid LastRepairOrderId,
    string LastRoNumber,
    DateTimeOffset? LastServicePaidAt,
    ReminderTriggerReason TriggerReason,
    DateOnly DueDate,
    ReminderStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt);

public sealed record AuditLogDto(
    long Id,
    Guid? UserId,
    string ActorName,
    string ActorRole,
    string? IpAddress,
    string Action,
    string EntityName,
    string EntityId,
    string? OldValues,
    string? NewValues,
    string? Reason,
    DateTimeOffset CreatedAt);
