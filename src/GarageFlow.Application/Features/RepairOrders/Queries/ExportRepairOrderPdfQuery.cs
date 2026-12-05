using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.RepairOrders.Queries;

public sealed record ExportRepairOrderPdfQuery(
    Guid RepairOrderId,
    string DocumentType,
    string? QuoteToken = null,
    Guid? QuoteRevisionId = null) : IRequest<PdfDocumentResult>;

public sealed class ExportRepairOrderPdfQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IRepairOrderPdfService pdfService,
    TimeProvider timeProvider)
    : IRequestHandler<ExportRepairOrderPdfQuery, PdfDocumentResult>
{
    public async Task<PdfDocumentResult> Handle(ExportRepairOrderPdfQuery request, CancellationToken cancellationToken)
    {
        string normalizedType = (request.DocumentType ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedType is not ("quote" or "job-card" or "invoice"))
        {
            throw new DomainException(
                ErrorCodes.ValidationError,
                "Loại chứng từ PDF không hợp lệ. Chỉ hỗ trợ: 'quote', 'job-card', 'invoice'.",
                400);
        }

        var role = currentUser.RoleEnum
            ?? throw DomainException.Unauthorized("Không xác định được vai trò người dùng.");

        if (normalizedType is "quote" or "invoice" && role is not (UserRole.Admin or UserRole.ServiceAdvisor))
        {
            throw DomainException.Forbidden("Chỉ Quản trị viên hoặc Cố vấn Dịch vụ được phép xuất báo giá hoặc hóa đơn PDF.");
        }

        var ro = await db.RepairOrders
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
                .ThenInclude(li => li.Part)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        var userIds = new HashSet<Guid> { ro.ServiceAdvisorId };
        if (ro.QcInspectorId.HasValue)
            userIds.Add(ro.QcInspectorId.Value);
        foreach (var techId in ro.LineItems.Where(li => li.TechnicianId.HasValue).Select(li => li.TechnicianId!.Value))
            userIds.Add(techId);

        var users = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var now = timeProvider.GetUtcNow();
        string vehicleBrandModel = ro.Vehicle is null ? string.Empty : $"{ro.Vehicle.Brand} {ro.Vehicle.Model}";

        return normalizedType switch
        {
            "quote" => BuildAndRenderQuotePdf(ro, vehicleBrandModel, users, request.QuoteToken, request.QuoteRevisionId, now),
            "job-card" => BuildAndRenderJobCardPdf(ro, vehicleBrandModel, users, now),
            "invoice" => await BuildAndRenderInvoicePdfAsync(ro, vehicleBrandModel, cancellationToken),
            _ => throw new InvalidOperationException()
        };
    }

    private PdfDocumentResult BuildAndRenderQuotePdf(
        RepairOrder ro,
        string vehicleBrandModel,
        IReadOnlyDictionary<Guid, string> users,
        string? quoteToken,
        Guid? quoteRevisionId,
        DateTimeOffset now)
    {
        RoQuoteRevision? revision = quoteRevisionId.HasValue
            ? ro.QuoteRevisions.FirstOrDefault(r => r.Id == quoteRevisionId.Value)
                ?? throw DomainException.NotFound($"Không tìm thấy phiên bản báo giá '{quoteRevisionId}'.")
            : ro.QuoteRevisions
                .Where(r => r.Status != QuoteRevisionStatus.Withdrawn)
                .OrderByDescending(r => r.RevisionNumber)
                .FirstOrDefault();

        var linesQuery = revision is not null && revision.IsSupplemental
            ? ro.LineItems.Where(li => li.QuoteRevisionId == revision.Id && li.ApprovalStatus != ApprovalStatus.Cancelled)
            : ro.LineItems.Where(li => li.ApprovalStatus is ApprovalStatus.Pending or ApprovalStatus.Approved);

        var quoteLines = linesQuery
            .OrderBy(li => li.DviRiskLevel)
            .ThenBy(li => li.Id)
            .Select(li => new QuotePdfLineItemModel(
                li.DviRiskLevel,
                li.LineItemType,
                li.IsMandatory,
                li.ItemCode,
                li.ItemName,
                li.DviFindingNote,
                li.Unit,
                li.Quantity,
                li.UnitPriceSnapshot,
                li.DiscountPercent,
                li.DiscountAmount,
                li.NetAmount,
                li.VatRate,
                li.VatAmount,
                li.TotalAmount,
                li.WarrantyMonths,
                li.WarrantyKm))
            .ToList();

        decimal subtotal = ro.SubtotalAmount;
        decimal orderDiscount = ro.OrderDiscountAmount;
        decimal totalDiscount = ro.TotalDiscountAmount;
        decimal vatAmount = ro.VatAmount;
        decimal grandTotal = ro.GrandTotalAmount;

        if (revision is not null && revision.IsSupplemental)
        {
            var activeRevLines = ro.LineItems
                .Where(li => li.QuoteRevisionId == revision.Id && li.ApprovalStatus is ApprovalStatus.Pending or ApprovalStatus.Approved)
                .ToList();

            subtotal = activeRevLines.Sum(x => x.GetGrossAmount());
            decimal lineDiscounts = activeRevLines.Sum(x => x.DiscountAmount);
            decimal remaining = subtotal - lineDiscounts;
            orderDiscount = Math.Round(remaining * (ro.OrderDiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
            totalDiscount = lineDiscounts + orderDiscount;

            if (ro.OrderDiscountPercent == 0m)
            {
                vatAmount = activeRevLines.Sum(x => x.VatAmount);
            }
            else
            {
                vatAmount = activeRevLines.Sum(line =>
                {
                    decimal lineOrderDisc = Math.Round(line.NetAmount * (ro.OrderDiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
                    decimal netAfter = Math.Max(0m, line.NetAmount - lineOrderDisc);
                    return Math.Round(netAfter * (line.VatRate / 100m), 0, MidpointRounding.AwayFromZero);
                });
            }

            grandTotal = (remaining - orderDiscount) + vatAmount;
        }

        string magicLinkPath = $"/app/repair-orders/{ro.Id}";
        if (!string.IsNullOrWhiteSpace(quoteToken) &&
            revision?.TokenHash is not null &&
            string.Equals(MagicLinkTokenGenerator.ComputeSha256Hex(quoteToken), revision.TokenHash, StringComparison.OrdinalIgnoreCase))
        {
            magicLinkPath = $"/quote/{quoteToken.Trim()}";
        }
        else if (!string.IsNullOrWhiteSpace(revision?.DemoRawToken))
        {
            magicLinkPath = $"/quote/{revision.DemoRawToken}";
        }

        var model = new QuotePdfModel(
            ro.RoNumber,
            revision?.RevisionNumber ?? 1,
            revision?.IsSupplemental ?? false,
            now,
            revision?.SentAt,
            revision?.ExpiresAt,
            ro.Vehicle?.DisplayPlate ?? string.Empty,
            vehicleBrandModel,
            ro.Vehicle?.ModelYear,
            ro.Vehicle?.Vin,
            ro.IntakeOdo,
            ro.FuelLevelPercent,
            ro.Customer?.FullName ?? string.Empty,
            ro.Customer?.Phone ?? string.Empty,
            ro.Customer?.Address,
            users.GetValueOrDefault(ro.ServiceAdvisorId, string.Empty),
            ro.CustomerSymptoms,
            ro.DiagnosticSummary,
            subtotal,
            ro.OrderDiscountPercent,
            orderDiscount,
            totalDiscount,
            vatAmount,
            grandTotal,
            magicLinkPath,
            quoteLines);

        return pdfService.GenerateQuotePdf(model);
    }

    private PdfDocumentResult BuildAndRenderJobCardPdf(
        RepairOrder ro,
        string vehicleBrandModel,
        IReadOnlyDictionary<Guid, string> users,
        DateTimeOffset now)
    {
        var activeLines = ro.LineItems
            .Where(li => li.ApprovalStatus is ApprovalStatus.Approved or ApprovalStatus.Pending)
            .ToList();

        var approvedParts = activeLines
            .Where(li => li.LineItemType is LineItemType.StockPart or LineItemType.BuyInPart &&
                         li.ApprovalStatus == ApprovalStatus.Approved)
            .OrderBy(li => li.Part?.ShelfLocation)
            .ThenBy(li => li.ItemCode)
            .Select(li => new JobCardPartPickItemModel(
                li.ItemCode,
                li.ItemName,
                li.LineItemType == LineItemType.BuyInPart ? "Mua ngoài (Buy-In)" : (li.Part?.ShelfLocation ?? "Chưa gán kệ"),
                li.Unit,
                li.Quantity,
                li.IssuedQty,
                li.FulfillmentStatus))
            .ToList();

        var laborTasks = activeLines
            .Where(li => li.LineItemType == LineItemType.Labor && li.ApprovalStatus == ApprovalStatus.Approved)
            .OrderBy(li => li.DviRiskLevel)
            .ThenBy(li => li.Id)
            .Select(li => new JobCardLaborTaskModel(
                li.ItemCode,
                li.ItemName,
                li.DviRiskLevel,
                li.DviFindingNote,
                li.TechnicianId.HasValue ? users.GetValueOrDefault(li.TechnicianId.Value) : null,
                li.LaborTaskStatus,
                li.IsWarrantyRework))
            .ToList();

        // AI-RULE-06: JobCardPdfModel contains ZERO price/discount/VAT/total/cost fields
        var model = new JobCardPdfModel(
            ro.RoNumber,
            now,
            ro.Vehicle?.DisplayPlate ?? string.Empty,
            vehicleBrandModel,
            ro.Vehicle?.ModelYear,
            ro.Vehicle?.Color,
            ro.Vehicle?.Vin,
            ro.IntakeOdo,
            ro.FuelLevelPercent,
            ro.ServiceBay?.Name,
            users.GetValueOrDefault(ro.ServiceAdvisorId, string.Empty),
            ro.CustomerSymptoms,
            ro.ExteriorConditionNote,
            ro.PersonalBelongingsNote,
            ro.DiagnosticSummary,
            approvedParts,
            laborTasks);

        return pdfService.GenerateJobCardPdf(model);
    }

    private async Task<PdfDocumentResult> BuildAndRenderInvoicePdfAsync(
        RepairOrder ro,
        string vehicleBrandModel,
        CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices
            .AsNoTracking()
            .Include(i => i.PaymentAllocations)
                .ThenInclude(a => a.PayerCustomer)
            .Include(i => i.PaymentAllocations)
                .ThenInclude(a => a.Receivable)
            .FirstOrDefaultAsync(i => i.RepairOrderId == ro.Id && i.Status == InvoiceStatus.Issued, cancellationToken)
            ?? throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Lệnh sửa chữa chưa có hóa đơn quyết toán đang phát hành để xuất PDF.");

        string issuedByName = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == invoice.IssuedByUserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var approvedLines = ro.LineItems
            .Where(li => li.ApprovalStatus == ApprovalStatus.Approved)
            .OrderBy(li => li.LineItemType)
            .ThenBy(li => li.Id)
            .Select(li => new InvoicePdfLineItemModel(
                li.LineItemType,
                li.ItemCode,
                li.ItemName,
                li.Unit,
                li.Quantity,
                li.UnitPriceSnapshot,
                li.DiscountPercent,
                li.DiscountAmount,
                li.NetAmount,
                li.VatRate,
                li.VatAmount,
                li.TotalAmount,
                li.WarrantyMonths,
                li.WarrantyKm,
                li.WarrantyExpiresAt))
            .ToList();

        var allocations = invoice.PaymentAllocations
            .OrderBy(a => a.PaidAt)
            .ThenBy(a => a.Id)
            .Select(a => new InvoicePdfPaymentAllocationModel(
                a.PayerType,
                a.PayerCustomer?.FullName ?? string.Empty,
                a.PaymentMethod,
                a.Amount,
                a.TransactionRef,
                a.Receivable?.ArNumber,
                a.Receivable?.DueDate,
                a.PaidAt))
            .ToList();

        var model = new InvoicePdfModel(
            invoice.InvoiceNumber,
            ro.RoNumber,
            invoice.IssuedAt,
            issuedByName,
            ro.Vehicle?.DisplayPlate ?? string.Empty,
            vehicleBrandModel,
            ro.Vehicle?.Vin,
            ro.IntakeOdo,
            ro.Customer?.FullName ?? string.Empty,
            ro.Customer?.Phone ?? string.Empty,
            ro.Customer?.Address,
            ro.Customer?.TaxCode,
            invoice.SubtotalExclVat,
            invoice.DiscountTotal,
            invoice.NetRevenueExclVat,
            invoice.VatTotal,
            invoice.ClaimAdjustmentAmount,
            invoice.GrandTotalInclVat,
            ro.Vehicle?.NextMaintenanceDueDate,
            ro.Vehicle?.NextMaintenanceOdo,
            approvedLines,
            allocations);

        return pdfService.GenerateInvoicePdf(model);
    }
}
