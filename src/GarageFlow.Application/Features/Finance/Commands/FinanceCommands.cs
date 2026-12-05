using System.Text.Json;
using FluentValidation;
using GarageFlow.Application.Common.Helpers;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Finance.Dtos;
using GarageFlow.Application.Features.Finance.Queries;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Finance.Commands;

// 1. Split Payment Checkout (Completed -> Paid, creates Invoice + PaymentAllocations + ARs, locks NetProfitSnapshot)
public sealed record PaymentAllocationInput(
    PayerType PayerType,
    Guid? PayerCustomerId,
    PaymentMethod PaymentMethod,
    decimal Amount,
    string? TransactionRef = null);

public sealed record CheckoutRoCommand(
    Guid RepairOrderId,
    IReadOnlyList<PaymentAllocationInput> Allocations) : IRequest<object>;

public sealed class CheckoutRoCommandValidator : AbstractValidator<CheckoutRoCommand>
{
    public CheckoutRoCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.Allocations).NotEmpty().WithMessage("Phải có ít nhất 1 nguồn thanh toán khi quyết toán.");
        RuleForEach(x => x.Allocations).ChildRules(alloc =>
        {
            alloc.RuleFor(a => a.PayerType).IsInEnum();
            alloc.RuleFor(a => a.PaymentMethod).IsInEnum();
            alloc.RuleFor(a => a.Amount).GreaterThan(0m);
            alloc.RuleFor(a => a.TransactionRef).MaximumLength(80);
        });
    }
}

public sealed class CheckoutRoCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<CheckoutRoCommand, object>
{
    public async Task<object> Handle(CheckoutRoCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được nhân viên thực hiện quyết toán.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.ServiceBay)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status != RepairOrderStatus.Completed)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể quyết toán khi RO đang ở trạng thái Completed (hiện tại: {ro.Status}).");
        }

        bool hasActiveInvoice = await db.Invoices
            .AnyAsync(i => i.RepairOrderId == ro.Id && i.Status == InvoiceStatus.Issued, cancellationToken);
        if (hasActiveInvoice)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Lệnh sửa chữa này đã có hóa đơn đang phát hành.");
        }

        string invoiceNumber = await DocumentNumberGenerator.NextInvoiceNumberAsync(db, now, cancellationToken);
        var invoice = ro.CheckoutAndCreateInvoice(invoiceNumber, actorId, now);

        decimal allocatedSum = request.Allocations.Sum(a => Math.Round(a.Amount, 2, MidpointRounding.AwayFromZero));
        if (allocatedSum != invoice.GrandTotalInclVat)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                $"Tổng tiền phân bổ ({allocatedSum:N0} VNĐ) phải khớp chính xác 100% với tổng thanh toán hóa đơn ({invoice.GrandTotalInclVat:N0} VNĐ).");
        }

        var payerCustomerIds = request.Allocations
            .Select(a => a.PayerCustomerId ?? ro.CustomerId)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        var payers = await db.Customers
            .Where(c => payerCustomerIds.Contains(c.Id))
            .OrderBy(c => c.Id)
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        foreach (Guid payerId in payerCustomerIds)
        {
            if (!payers.ContainsKey(payerId))
            {
                throw DomainException.NotFound($"Không tìm thấy khách hàng/đơn vị thanh toán '{payerId}'.");
            }
        }

        var reservedArNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var input in request.Allocations)
        {
            Guid payerId = input.PayerCustomerId ?? ro.CustomerId;
            var payer = payers[payerId];
            decimal roundedAmount = Math.Round(input.Amount, 2, MidpointRounding.AwayFromZero);

            Guid? receivableId = null;
            if (input.PaymentMethod == PaymentMethod.ReceivableCredit)
            {
                // Enforces CreditLimit: CurrentReceivableBalance + amount <= CreditLimit (422 CREDIT_LIMIT_EXCEEDED)
                payer.AddReceivable(roundedAmount);

                string arNumber = await DocumentNumberGenerator.NextReceivableNumberAsync(
                    db, now, cancellationToken, reservedArNumbers);
                var dueDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(payer.PaymentTermDays);

                var ar = AccountsReceivable.Create(
                    arNumber,
                    payer.Id,
                    ro.Id,
                    invoice.Id,
                    roundedAmount,
                    dueDate,
                    now);

                db.AccountsReceivables.Add(ar);
                receivableId = ar.Id;
            }

            var allocation = PaymentAllocation.Create(
                invoice.Id,
                input.PayerType,
                payer.Id,
                input.PaymentMethod,
                roundedAmount,
                actorId,
                now,
                input.TransactionRef,
                receivableId);

            invoice.AddAllocation(allocation);
            db.PaymentAllocations.Add(allocation);
        }

        invoice.EnsureAllocationsBalanced();
        db.Invoices.Add(invoice);

        // Update vehicle maintenance schedule (+180 days / +5000 km)
        if (ro.Vehicle is not null)
        {
            var nextMaintDate = DateOnly.FromDateTime(now.AddDays(180).UtcDateTime);
            ro.Vehicle.UpdateMaintenanceSchedule(now, nextMaintDate, ro.IntakeOdo + 5_000);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // AI-RULE-07: Post-commit SignalR notification
        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                ro.Vehicle?.DisplayPlate ?? string.Empty,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                ro.ServiceBay?.Name,
                "RO_PAID",
                now),
            cancellationToken);

        return await InvoiceDtoMapper.LoadInvoiceDtoForRoleAsync(
            db, invoice.Id, currentUser.RoleEnum, cancellationToken);
    }
}

// 2. Void Invoice (AdminOnly -> Reverses untouched ARs, voids Invoice, reopens RO Paid -> Completed, writes INVOICE_VOIDED AuditLog)
public sealed record VoidInvoiceCommand(
    Guid InvoiceId,
    string Reason) : IRequest<AdminInvoiceDto>;

public sealed class VoidInvoiceCommandValidator : AbstractValidator<VoidInvoiceCommand>
{
    public VoidInvoiceCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
    }
}

public sealed class VoidInvoiceCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<VoidInvoiceCommand, AdminInvoiceDto>
{
    public async Task<AdminInvoiceDto> Handle(VoidInvoiceCommand request, CancellationToken cancellationToken)
    {
        Guid adminId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được Admin hủy hóa đơn.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var invoice = await db.Invoices
            .Include(i => i.RepairOrder!)
                .ThenInclude(ro => ro.Vehicle)
            .Include(i => i.RepairOrder!)
                .ThenInclude(ro => ro.ServiceBay)
            .Include(i => i.Customer)
            .Include(i => i.PaymentAllocations)
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy hóa đơn '{request.InvoiceId}'.");

        if (invoice.Status != InvoiceStatus.Issued)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                $"Chỉ có thể hủy hóa đơn đang ở trạng thái phát hành (hiện tại: {invoice.Status}).");
        }

        var ro = invoice.RepairOrder
            ?? throw DomainException.NotFound("Không tìm thấy Lệnh sửa chữa gắn với hóa đơn.");

        var receivables = await db.AccountsReceivables
            .Include(ar => ar.Customer)
            .Where(ar => ar.InvoiceId == invoice.Id)
            .ToListAsync(cancellationToken);

        var arIds = receivables.Select(ar => ar.Id).ToList();
        bool hasSettlements = arIds.Count > 0 && await db.DebtSettlements
            .AnyAsync(ds => ds.ReceivableId.HasValue && arIds.Contains(ds.ReceivableId.Value), cancellationToken);

        if (receivables.Any(ar => ar.PaidAmount > 0m || ar.WriteOffAmount > 0m) || hasSettlements)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Không thể hủy hóa đơn vì khoản công nợ phải thu phát sinh đã có giao dịch thu nợ hoặc giảm trừ chế tài.");
        }

        string oldValuesJson = JsonSerializer.Serialize(new
        {
            InvoiceStatus = invoice.Status.ToString(),
            invoice.GrandTotalInclVat,
            invoice.NetProfitSnapshot,
            RoStatus = ro.Status.ToString(),
            ReversedReceivables = receivables.Select(ar => new { ar.ArNumber, ar.CustomerId, ar.RemainingAmount })
        });

        // Reverse untouched AR balances and detach allocation FKs before removing AR records
        foreach (var ar in receivables)
        {
            ar.Customer?.ReduceReceivable(ar.RemainingAmount);
            foreach (var alloc in invoice.PaymentAllocations.Where(a => a.ReceivableId == ar.Id))
            {
                alloc.DetachReceivableForVoid();
            }
            db.AccountsReceivables.Remove(ar);
        }

        invoice.Void(adminId, request.Reason, now);
        ro.ReopenFromVoidedInvoice();

        // Restore previous maintenance schedule on vehicle if any earlier Paid RO exists
        if (ro.Vehicle is not null)
        {
            var previousPaidRo = await db.RepairOrders
                .AsNoTracking()
                .Where(r => r.VehicleId == ro.VehicleId &&
                            r.Id != ro.Id &&
                            r.Status == RepairOrderStatus.Paid &&
                            r.PaidAt != null)
                .OrderByDescending(r => r.PaidAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (previousPaidRo?.PaidAt is DateTimeOffset prevPaidAt)
            {
                ro.Vehicle.UpdateMaintenanceSchedule(
                    prevPaidAt,
                    DateOnly.FromDateTime(prevPaidAt.AddDays(180).UtcDateTime),
                    previousPaidRo.IntakeOdo + 5_000);
            }
            else
            {
                ro.Vehicle.ClearMaintenanceSchedule();
            }
        }

        db.AuditLogs.Add(AuditLog.Create(
            adminId,
            currentUser.FullName ?? currentUser.Username ?? "Admin",
            currentUser.Role ?? "Admin",
            currentUser.IpAddress,
            "INVOICE_VOIDED",
            nameof(Invoice),
            invoice.Id.ToString(),
            oldValuesJson,
            JsonSerializer.Serialize(new
            {
                InvoiceStatus = invoice.Status.ToString(),
                RoStatus = ro.Status.ToString(),
                KanbanStage = ro.KanbanStage.ToString(),
                VoidedAt = invoice.VoidedAt
            }),
            request.Reason.Trim(),
            now));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                ro.Vehicle?.DisplayPlate ?? string.Empty,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                ro.ServiceBay?.Name,
                "INVOICE_VOIDED",
                now),
            cancellationToken);

        var dto = await InvoiceDtoMapper.LoadInvoiceDtoForRoleAsync(
            db, invoice.Id, UserRole.Admin, cancellationToken);
        return (AdminInvoiceDto)dto;
    }
}

// 3. Collect Receivable (FrontDesk -> Partial / Paid + DebtSettlement AR_Collection + reduce Customer.CurrentReceivableBalance)
public sealed record CollectReceivableCommand(
    Guid ReceivableId,
    decimal Amount,
    PaymentMethod PaymentMethod,
    string? ReferenceNo = null,
    string? Notes = null) : IRequest<ReceivableSettlementResultDto>;

public sealed class CollectReceivableCommandValidator : AbstractValidator<CollectReceivableCommand>
{
    public CollectReceivableCommandValidator()
    {
        RuleFor(x => x.ReceivableId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.PaymentMethod)
            .IsInEnum()
            .NotEqual(PaymentMethod.ReceivableCredit)
            .WithMessage("Thu nợ phải thu không được chọn phương thức ghi nợ ReceivableCredit.");
        RuleFor(x => x.ReferenceNo).MaximumLength(80);
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class CollectReceivableCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CollectReceivableCommand, ReceivableSettlementResultDto>
{
    public async Task<ReceivableSettlementResultDto> Handle(CollectReceivableCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được nhân viên thực hiện thu nợ.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ar = await db.AccountsReceivables
            .Include(x => x.Customer)
            .Include(x => x.Invoice)
            .FirstOrDefaultAsync(x => x.Id == request.ReceivableId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy khoản công nợ phải thu '{request.ReceivableId}'.");

        if (ar.Invoice is null || ar.Invoice.Status != InvoiceStatus.Issued)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Không thể thu nợ cho hóa đơn đã bị hủy.");
        }

        var customer = ar.Customer
            ?? throw DomainException.NotFound("Không tìm thấy khách hàng của khoản công nợ.");

        decimal roundedAmount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        ar.RecordCollection(roundedAmount);
        customer.ReduceReceivable(roundedAmount);

        var settlement = DebtSettlement.Create(
            SettlementType.AR_Collection,
            ar.Id,
            null,
            roundedAmount,
            request.PaymentMethod,
            actorId,
            now,
            request.ReferenceNo,
            request.Notes);

        db.DebtSettlements.Add(settlement);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ReceivableSettlementResultDto(
            settlement.Id,
            settlement.SettlementType,
            ar.Id,
            ar.ArNumber,
            settlement.Amount,
            ar.PaidAmount,
            ar.WriteOffAmount,
            ar.RemainingAmount,
            ar.Status,
            customer.CurrentReceivableBalance,
            settlement.ProcessedAt);
    }
}

// 4. Write-off Receivable Claim (AdminOnly -> AR_ClaimWriteOff + Invoice.ApplyClaimWriteOff -> reduces NetProfitSnapshot + AuditLog AR_WRITEOFF)
public sealed record WriteOffReceivableCommand(
    Guid ReceivableId,
    decimal Amount,
    string Reason,
    string? ReferenceNo = null) : IRequest<WriteOffReceivableResultDto>;

public sealed class WriteOffReceivableCommandValidator : AbstractValidator<WriteOffReceivableCommand>
{
    public WriteOffReceivableCommandValidator()
    {
        RuleFor(x => x.ReceivableId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
        RuleFor(x => x.ReferenceNo).MaximumLength(80);
    }
}

public sealed class WriteOffReceivableCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<WriteOffReceivableCommand, WriteOffReceivableResultDto>
{
    public async Task<WriteOffReceivableResultDto> Handle(WriteOffReceivableCommand request, CancellationToken cancellationToken)
    {
        Guid adminId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được Admin duyệt chế tài bảo hiểm.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ar = await db.AccountsReceivables
            .Include(x => x.Customer)
            .Include(x => x.Invoice)
            .Include(x => x.RepairOrder)
            .FirstOrDefaultAsync(x => x.Id == request.ReceivableId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy khoản công nợ phải thu '{request.ReceivableId}'.");

        var invoice = ar.Invoice
            ?? throw DomainException.NotFound("Không tìm thấy hóa đơn gắn với công nợ.");

        if (invoice.Status != InvoiceStatus.Issued)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Không thể ghi giảm trừ chế tài cho hóa đơn đã bị hủy.");
        }

        var customer = ar.Customer
            ?? throw DomainException.NotFound("Không tìm thấy khách hàng/bảo hiểm của khoản công nợ.");

        string oldValuesJson = JsonSerializer.Serialize(new
        {
            ar.WriteOffAmount,
            ar.RemainingAmount,
            ArStatus = ar.Status.ToString(),
            CustomerReceivableBalance = customer.CurrentReceivableBalance,
            invoice.ClaimAdjustmentAmount,
            invoice.NetProfitSnapshot
        });

        decimal roundedAmount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        ar.RecordClaimWriteOff(roundedAmount);
        customer.ReduceReceivable(roundedAmount);
        invoice.ApplyClaimWriteOff(roundedAmount);

        var settlement = DebtSettlement.Create(
            SettlementType.AR_ClaimWriteOff,
            ar.Id,
            null,
            roundedAmount,
            PaymentMethod.ReceivableCredit,
            adminId,
            now,
            request.ReferenceNo,
            request.Reason.Trim());

        db.DebtSettlements.Add(settlement);

        db.AuditLogs.Add(AuditLog.Create(
            adminId,
            currentUser.FullName ?? currentUser.Username ?? "Admin",
            currentUser.Role ?? "Admin",
            currentUser.IpAddress,
            "AR_WRITEOFF",
            nameof(AccountsReceivable),
            ar.Id.ToString(),
            oldValuesJson,
            JsonSerializer.Serialize(new
            {
                ar.WriteOffAmount,
                ar.RemainingAmount,
                ArStatus = ar.Status.ToString(),
                CustomerReceivableBalance = customer.CurrentReceivableBalance,
                invoice.ClaimAdjustmentAmount,
                invoice.NetProfitSnapshot
            }),
            request.Reason.Trim(),
            now));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new WriteOffReceivableResultDto(
            settlement.Id,
            ar.Id,
            ar.ArNumber,
            invoice.Id,
            invoice.InvoiceNumber,
            roundedAmount,
            ar.RemainingAmount,
            ar.Status,
            customer.CurrentReceivableBalance,
            invoice.ClaimAdjustmentAmount,
            invoice.NetProfitSnapshot,
            request.Reason.Trim(),
            settlement.ProcessedAt);
    }
}

// 5. Pay Accounts Payable (AP_Payment + reduce Supplier.CurrentPayableBalance)
public sealed record PayPayableCommand(
    Guid PayableId,
    decimal Amount,
    PaymentMethod PaymentMethod,
    string? ReferenceNo = null,
    string? Notes = null) : IRequest<PayableSettlementResultDto>;

public sealed class PayPayableCommandValidator : AbstractValidator<PayPayableCommand>
{
    public PayPayableCommandValidator()
    {
        RuleFor(x => x.PayableId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.PaymentMethod)
            .IsInEnum()
            .NotEqual(PaymentMethod.ReceivableCredit)
            .WithMessage("Thanh toán công nợ NCC không được chọn phương thức ReceivableCredit.");
        RuleFor(x => x.ReferenceNo).MaximumLength(80);
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class PayPayableCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<PayPayableCommand, PayableSettlementResultDto>
{
    public async Task<PayableSettlementResultDto> Handle(PayPayableCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người thực hiện thanh toán công nợ NCC.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ap = await db.AccountsPayables
            .Include(x => x.Supplier)
            .FirstOrDefaultAsync(x => x.Id == request.PayableId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy khoản công nợ phải trả '{request.PayableId}'.");

        var supplier = ap.Supplier
            ?? throw DomainException.NotFound("Không tìm thấy nhà cung cấp của khoản công nợ.");

        decimal roundedAmount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        ap.RecordPayment(roundedAmount);
        supplier.ReducePayable(roundedAmount);

        var settlement = DebtSettlement.Create(
            SettlementType.AP_Payment,
            null,
            ap.Id,
            roundedAmount,
            request.PaymentMethod,
            actorId,
            now,
            request.ReferenceNo,
            request.Notes);

        db.DebtSettlements.Add(settlement);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PayableSettlementResultDto(
            settlement.Id,
            ap.Id,
            ap.ApNumber,
            settlement.Amount,
            ap.PaidAmount,
            ap.RemainingAmount,
            ap.Status,
            supplier.CurrentPayableBalance,
            settlement.ProcessedAt);
    }
}
