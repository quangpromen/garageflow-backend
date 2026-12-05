using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Finance.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Finance.Queries;

internal static class InvoiceDtoMapper
{
    public static async Task<object> LoadInvoiceDtoForRoleAsync(
        IApplicationDbContext db,
        Guid invoiceId,
        UserRole? role,
        CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices
            .AsNoTracking()
            .Include(i => i.RepairOrder!)
                .ThenInclude(ro => ro.Vehicle)
            .Include(i => i.Customer)
            .Include(i => i.PaymentAllocations)
                .ThenInclude(a => a.PayerCustomer)
            .Include(i => i.PaymentAllocations)
                .ThenInclude(a => a.Receivable)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy hóa đơn '{invoiceId}'.");

        var issuedByName = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == invoice.IssuedByUserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return MapForRole(invoice, issuedByName, role);
    }

    public static object MapForRole(Invoice invoice, string issuedByName, UserRole? role)
    {
        var allocations = invoice.PaymentAllocations
            .OrderBy(a => a.PaidAt)
            .ThenBy(a => a.Id)
            .Select(a => new PaymentAllocationDto(
                a.Id,
                a.PayerType,
                a.PayerCustomerId,
                a.PayerCustomer?.FullName ?? string.Empty,
                a.PaymentMethod,
                a.Amount,
                a.TransactionRef,
                a.ReceivableId,
                a.Receivable?.ArNumber,
                a.PaidAt))
            .ToList();

        string roNumber = invoice.RepairOrder?.RoNumber ?? string.Empty;
        string customerName = invoice.Customer?.FullName ?? string.Empty;
        string displayPlate = invoice.RepairOrder?.Vehicle?.DisplayPlate ?? string.Empty;

        if (role == UserRole.Admin)
        {
            return new AdminInvoiceDto(
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.RepairOrderId,
                roNumber,
                invoice.CustomerId,
                customerName,
                displayPlate,
                invoice.Status,
                invoice.SubtotalExclVat,
                invoice.DiscountTotal,
                invoice.NetRevenueExclVat,
                invoice.VatTotal,
                invoice.GrandTotalInclVat,
                invoice.StockPartsCostTotal,
                invoice.BuyInPartsCostTotal,
                invoice.TechnicianCommissionTotal,
                invoice.ClaimAdjustmentAmount,
                invoice.NetProfitSnapshot,
                invoice.IssuedByUserId,
                issuedByName,
                invoice.IssuedAt,
                invoice.VoidedByAdminId,
                invoice.VoidedAt,
                invoice.VoidReason,
                allocations);
        }

        // AI-RULE-06: Physical DTO Masking — ServiceAdvisor never sees costs, commissions, or NetProfitSnapshot
        return new AdvisorInvoiceDto(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.RepairOrderId,
            roNumber,
            invoice.CustomerId,
            customerName,
            displayPlate,
            invoice.Status,
            invoice.SubtotalExclVat,
            invoice.DiscountTotal,
            invoice.NetRevenueExclVat,
            invoice.VatTotal,
            invoice.GrandTotalInclVat,
            invoice.ClaimAdjustmentAmount,
            invoice.IssuedByUserId,
            issuedByName,
            invoice.IssuedAt,
            invoice.VoidedByAdminId,
            invoice.VoidedAt,
            invoice.VoidReason,
            allocations);
    }
}

public sealed record GetInvoicesQuery(
    InvoiceStatus? Status = null,
    Guid? CustomerId = null,
    Guid? RepairOrderId = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<object>>;

public sealed class GetInvoicesQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetInvoicesQuery, PagedResult<object>>
{
    public async Task<PagedResult<object>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.Invoices
            .AsNoTracking()
            .Include(i => i.RepairOrder!)
                .ThenInclude(ro => ro.Vehicle)
            .Include(i => i.Customer)
            .Include(i => i.PaymentAllocations)
                .ThenInclude(a => a.PayerCustomer)
            .Include(i => i.PaymentAllocations)
                .ThenInclude(a => a.Receivable)
            .AsQueryable();

        if (request.Status.HasValue)
            query = query.Where(i => i.Status == request.Status.Value);

        if (request.CustomerId.HasValue)
            query = query.Where(i => i.CustomerId == request.CustomerId.Value);

        if (request.RepairOrderId.HasValue)
            query = query.Where(i => i.RepairOrderId == request.RepairOrderId.Value);

        if (request.FromDate.HasValue)
            query = query.Where(i => i.IssuedAt >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(i => i.IssuedAt <= request.ToDate.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.InvoiceNumber.ToLower().Contains(term) ||
                (i.RepairOrder != null && i.RepairOrder.RoNumber.ToLower().Contains(term)) ||
                (i.Customer != null && i.Customer.FullName.ToLower().Contains(term)) ||
                (i.RepairOrder != null && i.RepairOrder.Vehicle != null && i.RepairOrder.Vehicle.DisplayPlate.ToLower().Contains(term)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var invoices = await query
            .OrderByDescending(i => i.IssuedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var issuerIds = invoices.Select(i => i.IssuedByUserId).Distinct().ToList();
        var userNames = issuerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Users
                .AsNoTracking()
                .Where(u => issuerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var items = invoices
            .Select(inv => InvoiceDtoMapper.MapForRole(
                inv,
                userNames.GetValueOrDefault(inv.IssuedByUserId, string.Empty),
                currentUser.RoleEnum))
            .ToList();

        return new PagedResult<object>(items, totalCount, page, pageSize);
    }
}

public sealed record GetInvoiceByIdQuery(Guid Id) : IRequest<object>;

public sealed class GetInvoiceByIdQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetInvoiceByIdQuery, object>
{
    public Task<object> Handle(GetInvoiceByIdQuery request, CancellationToken cancellationToken)
        => InvoiceDtoMapper.LoadInvoiceDtoForRoleAsync(db, request.Id, currentUser.RoleEnum, cancellationToken);
}

public sealed record GetReceivablesQuery(
    Guid? CustomerId = null,
    DebtStatus? Status = null,
    bool OverdueOnly = false,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<AccountsReceivableDto>>;

public sealed class GetReceivablesQueryHandler(
    IApplicationDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetReceivablesQuery, PagedResult<AccountsReceivableDto>>
{
    public async Task<PagedResult<AccountsReceivableDto>> Handle(GetReceivablesQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);
        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var query = db.AccountsReceivables
            .AsNoTracking()
            .Include(ar => ar.Customer)
            .Include(ar => ar.RepairOrder)
            .Include(ar => ar.Invoice)
            .Where(ar => ar.Invoice != null && ar.Invoice.Status == InvoiceStatus.Issued);

        if (request.CustomerId.HasValue)
            query = query.Where(ar => ar.CustomerId == request.CustomerId.Value);

        if (request.Status.HasValue)
            query = query.Where(ar => ar.Status == request.Status.Value);

        if (request.OverdueOnly)
            query = query.Where(ar => ar.Status != DebtStatus.Paid && ar.RemainingAmount > 0m && ar.DueDate < today);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(ar =>
                ar.ArNumber.ToLower().Contains(term) ||
                (ar.Customer != null && (ar.Customer.FullName.ToLower().Contains(term) || ar.Customer.Code.ToLower().Contains(term))) ||
                (ar.RepairOrder != null && ar.RepairOrder.RoNumber.ToLower().Contains(term)) ||
                (ar.Invoice != null && ar.Invoice.InvoiceNumber.ToLower().Contains(term)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(ar => ar.Status == DebtStatus.Paid)
            .ThenBy(ar => ar.DueDate)
            .ThenByDescending(ar => ar.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(ar =>
        {
            bool isOverdue = ar.Status != DebtStatus.Paid && ar.RemainingAmount > 0m && ar.DueDate < today;
            int daysOverdue = isOverdue ? today.DayNumber - ar.DueDate.DayNumber : 0;

            return new AccountsReceivableDto(
                ar.Id,
                ar.ArNumber,
                ar.CustomerId,
                ar.Customer?.Code ?? string.Empty,
                ar.Customer?.FullName ?? string.Empty,
                ar.Customer?.CustomerType ?? CustomerType.Individual,
                ar.RepairOrderId,
                ar.RepairOrder?.RoNumber ?? string.Empty,
                ar.InvoiceId,
                ar.Invoice?.InvoiceNumber ?? string.Empty,
                ar.OriginalAmount,
                ar.PaidAmount,
                ar.WriteOffAmount,
                ar.RemainingAmount,
                ar.DueDate,
                ar.Status,
                isOverdue,
                daysOverdue,
                ar.CreatedAt);
        }).ToList();

        return new PagedResult<AccountsReceivableDto>(items, totalCount, page, pageSize);
    }
}

public sealed record GetPayablesQuery(
    Guid? SupplierId = null,
    PayableSourceType? SourceType = null,
    DebtStatus? Status = null,
    bool OverdueOnly = false,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<AccountsPayableDto>>;

public sealed class GetPayablesQueryHandler(
    IApplicationDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetPayablesQuery, PagedResult<AccountsPayableDto>>
{
    public async Task<PagedResult<AccountsPayableDto>> Handle(GetPayablesQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);
        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var query = db.AccountsPayables
            .AsNoTracking()
            .Include(ap => ap.Supplier)
            .Include(ap => ap.PurchaseReceipt)
            .Include(ap => ap.RepairOrder)
            .AsQueryable();

        if (request.SupplierId.HasValue)
            query = query.Where(ap => ap.SupplierId == request.SupplierId.Value);

        if (request.SourceType.HasValue)
            query = query.Where(ap => ap.SourceType == request.SourceType.Value);

        if (request.Status.HasValue)
            query = query.Where(ap => ap.Status == request.Status.Value);

        if (request.OverdueOnly)
            query = query.Where(ap => ap.Status != DebtStatus.Paid && ap.RemainingAmount > 0m && ap.DueDate < today);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(ap =>
                ap.ApNumber.ToLower().Contains(term) ||
                (ap.Supplier != null && (ap.Supplier.Name.ToLower().Contains(term) || ap.Supplier.Code.ToLower().Contains(term))) ||
                (ap.PurchaseReceipt != null && ap.PurchaseReceipt.ReceiptNumber.ToLower().Contains(term)) ||
                (ap.RepairOrder != null && ap.RepairOrder.RoNumber.ToLower().Contains(term)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(ap => ap.Status == DebtStatus.Paid)
            .ThenBy(ap => ap.DueDate)
            .ThenByDescending(ap => ap.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(ap =>
        {
            bool isOverdue = ap.Status != DebtStatus.Paid && ap.RemainingAmount > 0m && ap.DueDate < today;
            int daysOverdue = isOverdue ? today.DayNumber - ap.DueDate.DayNumber : 0;

            return new AccountsPayableDto(
                ap.Id,
                ap.ApNumber,
                ap.SupplierId,
                ap.Supplier?.Code ?? string.Empty,
                ap.Supplier?.Name ?? string.Empty,
                ap.SourceType,
                ap.PurchaseReceiptId,
                ap.PurchaseReceipt?.ReceiptNumber,
                ap.RepairOrderId,
                ap.RepairOrder?.RoNumber,
                ap.RoLineItemId,
                ap.OriginalAmount,
                ap.PaidAmount,
                ap.RemainingAmount,
                ap.DueDate,
                ap.Status,
                isOverdue,
                daysOverdue,
                ap.CreatedAt);
        }).ToList();

        return new PagedResult<AccountsPayableDto>(items, totalCount, page, pageSize);
    }
}
