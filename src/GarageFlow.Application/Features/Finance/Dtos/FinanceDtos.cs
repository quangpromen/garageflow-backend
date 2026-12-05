using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Finance.Dtos;

public sealed record PaymentAllocationDto(
    Guid Id,
    PayerType PayerType,
    Guid PayerCustomerId,
    string PayerCustomerName,
    PaymentMethod PaymentMethod,
    decimal Amount,
    string? TransactionRef,
    Guid? ReceivableId,
    string? ArNumber,
    DateTimeOffset PaidAt);

// AI-RULE-06: Physical DTO Masking — Admin sees costs, commission & NetProfitSnapshot
public sealed record AdminInvoiceDto(
    Guid Id,
    string InvoiceNumber,
    Guid RepairOrderId,
    string RoNumber,
    Guid CustomerId,
    string CustomerName,
    string DisplayPlate,
    InvoiceStatus Status,
    decimal SubtotalExclVat,
    decimal DiscountTotal,
    decimal NetRevenueExclVat,
    decimal VatTotal,
    decimal GrandTotalInclVat,
    decimal StockPartsCostTotal,
    decimal BuyInPartsCostTotal,
    decimal TechnicianCommissionTotal,
    decimal ClaimAdjustmentAmount,
    decimal NetProfitSnapshot,
    Guid IssuedByUserId,
    string IssuedByName,
    DateTimeOffset IssuedAt,
    Guid? VoidedByAdminId,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    IReadOnlyList<PaymentAllocationDto> PaymentAllocations);

// AI-RULE-06: Physical DTO Masking — ServiceAdvisor NEVER receives cost, commission, or NetProfitSnapshot
public sealed record AdvisorInvoiceDto(
    Guid Id,
    string InvoiceNumber,
    Guid RepairOrderId,
    string RoNumber,
    Guid CustomerId,
    string CustomerName,
    string DisplayPlate,
    InvoiceStatus Status,
    decimal SubtotalExclVat,
    decimal DiscountTotal,
    decimal NetRevenueExclVat,
    decimal VatTotal,
    decimal GrandTotalInclVat,
    decimal ClaimAdjustmentAmount,
    Guid IssuedByUserId,
    string IssuedByName,
    DateTimeOffset IssuedAt,
    Guid? VoidedByAdminId,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    IReadOnlyList<PaymentAllocationDto> PaymentAllocations);

public sealed record AccountsReceivableDto(
    Guid Id,
    string ArNumber,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    CustomerType CustomerType,
    Guid RepairOrderId,
    string RoNumber,
    Guid InvoiceId,
    string InvoiceNumber,
    decimal OriginalAmount,
    decimal PaidAmount,
    decimal WriteOffAmount,
    decimal RemainingAmount,
    DateOnly DueDate,
    DebtStatus Status,
    bool IsOverdue,
    int DaysOverdue,
    DateTimeOffset CreatedAt);

public sealed record ReceivableSettlementResultDto(
    Guid SettlementId,
    SettlementType SettlementType,
    Guid ReceivableId,
    string ArNumber,
    decimal SettledAmount,
    decimal PaidAmount,
    decimal WriteOffAmount,
    decimal RemainingAmount,
    DebtStatus Status,
    decimal CustomerCurrentReceivableBalance,
    DateTimeOffset ProcessedAt);

public sealed record WriteOffReceivableResultDto(
    Guid SettlementId,
    Guid ReceivableId,
    string ArNumber,
    Guid InvoiceId,
    string InvoiceNumber,
    decimal WriteOffAmountAdded,
    decimal ReceivableRemainingAmount,
    DebtStatus ReceivableStatus,
    decimal CustomerCurrentReceivableBalance,
    decimal InvoiceClaimAdjustmentAmount,
    decimal InvoiceNetProfitSnapshot,
    string Reason,
    DateTimeOffset ProcessedAt);

public sealed record AccountsPayableDto(
    Guid Id,
    string ApNumber,
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    PayableSourceType SourceType,
    Guid? PurchaseReceiptId,
    string? PurchaseReceiptNumber,
    Guid? RepairOrderId,
    string? RoNumber,
    Guid? RoLineItemId,
    decimal OriginalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateOnly DueDate,
    DebtStatus Status,
    bool IsOverdue,
    int DaysOverdue,
    DateTimeOffset CreatedAt);

public sealed record PayableSettlementResultDto(
    Guid SettlementId,
    Guid PayableId,
    string ApNumber,
    decimal SettledAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DebtStatus Status,
    decimal SupplierCurrentPayableBalance,
    DateTimeOffset ProcessedAt);
