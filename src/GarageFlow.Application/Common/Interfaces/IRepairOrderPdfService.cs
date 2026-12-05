using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Common.Interfaces;

public sealed record PdfDocumentResult(
    byte[] Content,
    string FileName,
    string ContentType = "application/pdf");

// Mẫu 1: Báo giá Khám xe & Sửa chữa (DVI color-coded + giá/VAT + QR Magic Link)
public sealed record QuotePdfLineItemModel(
    DviRiskLevel DviRiskLevel,
    LineItemType LineItemType,
    bool IsMandatory,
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
    int WarrantyKm);

public sealed record QuotePdfModel(
    string RoNumber,
    int RevisionNumber,
    bool IsSupplemental,
    DateTimeOffset GeneratedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? ExpiresAt,
    string DisplayPlate,
    string VehicleBrandModel,
    int? ModelYear,
    string? Vin,
    int IntakeOdo,
    short FuelLevelPercent,
    string CustomerName,
    string CustomerPhone,
    string? CustomerAddress,
    string ServiceAdvisorName,
    string CustomerSymptoms,
    string? DiagnosticSummary,
    decimal SubtotalAmount,
    decimal OrderDiscountPercent,
    decimal OrderDiscountAmount,
    decimal TotalDiscountAmount,
    decimal VatAmount,
    decimal GrandTotalAmount,
    string MagicLinkPath,
    IReadOnlyList<QuotePdfLineItemModel> Lines);

// Mẫu 2: Phiếu Giao việc cho Thợ (AI-RULE-06: CẤM TUYỆT ĐỐI mọi cột/số tiền đơn giá, chiết khấu, VAT, thành tiền, giá vốn)
public sealed record JobCardPartPickItemModel(
    string ItemCode,
    string ItemName,
    string? ShelfLocation,
    string Unit,
    decimal Quantity,
    decimal IssuedQty,
    FulfillmentStatus FulfillmentStatus);

public sealed record JobCardLaborTaskModel(
    string ItemCode,
    string ItemName,
    DviRiskLevel DviRiskLevel,
    string? DviFindingNote,
    string? TechnicianName,
    LaborTaskStatus LaborTaskStatus,
    bool IsWarrantyRework);

public sealed record JobCardPdfModel(
    string RoNumber,
    DateTimeOffset GeneratedAt,
    string DisplayPlate,
    string VehicleBrandModel,
    int? ModelYear,
    string? Color,
    string? Vin,
    int IntakeOdo,
    short FuelLevelPercent,
    string? ServiceBayName,
    string ServiceAdvisorName,
    string CustomerSymptoms,
    string? ExteriorConditionNote,
    string? PersonalBelongingsNote,
    string? DiagnosticSummary,
    IReadOnlyList<JobCardPartPickItemModel> PartsToPick,
    IReadOnlyList<JobCardLaborTaskModel> LaborTasks);

// Mẫu 3: Hóa đơn Quyết toán & Phiếu Bảo hành (Split Payment + Bảo hành; không lộ giá vốn/lãi nội bộ)
public sealed record InvoicePdfLineItemModel(
    LineItemType LineItemType,
    string ItemCode,
    string ItemName,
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
    DateOnly? WarrantyExpiresAt);

public sealed record InvoicePdfPaymentAllocationModel(
    PayerType PayerType,
    string PayerName,
    PaymentMethod PaymentMethod,
    decimal Amount,
    string? TransactionRef,
    string? ArNumber,
    DateOnly? ArDueDate,
    DateTimeOffset PaidAt);

public sealed record InvoicePdfModel(
    string InvoiceNumber,
    string RoNumber,
    DateTimeOffset IssuedAt,
    string IssuedByName,
    string DisplayPlate,
    string VehicleBrandModel,
    string? Vin,
    int IntakeOdo,
    string CustomerName,
    string CustomerPhone,
    string? CustomerAddress,
    string? CustomerTaxCode,
    decimal SubtotalExclVat,
    decimal DiscountTotal,
    decimal NetRevenueExclVat,
    decimal VatTotal,
    decimal ClaimAdjustmentAmount,
    decimal GrandTotalInclVat,
    DateOnly? NextMaintenanceDueDate,
    int? NextMaintenanceOdo,
    IReadOnlyList<InvoicePdfLineItemModel> Lines,
    IReadOnlyList<InvoicePdfPaymentAllocationModel> PaymentAllocations);

public interface IRepairOrderPdfService
{
    PdfDocumentResult GenerateQuotePdf(QuotePdfModel model);
    PdfDocumentResult GenerateJobCardPdf(JobCardPdfModel model);
    PdfDocumentResult GenerateInvoicePdf(InvoicePdfModel model);
}
