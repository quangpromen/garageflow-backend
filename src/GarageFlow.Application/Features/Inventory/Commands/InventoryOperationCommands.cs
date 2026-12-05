using System.Text.Json;
using FluentValidation;
using GarageFlow.Application.Common.Helpers;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Inventory.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Inventory.Commands;

// 1. Purchase Receipt (Import stock from Supplier -> WAC 4 decimals + StockLedger PurchaseIn + AccountsPayable)
public sealed record CreatePurchaseReceiptItemInput(
    Guid PartId,
    decimal Quantity,
    decimal ImportUnitCost);

public sealed record CreatePurchaseReceiptCommand(
    Guid SupplierId,
    string? SupplierInvoiceNo,
    string? Notes,
    IReadOnlyList<CreatePurchaseReceiptItemInput> Items) : IRequest<PurchaseReceiptDto>;

public sealed class CreatePurchaseReceiptCommandValidator : AbstractValidator<CreatePurchaseReceiptCommand>
{
    public CreatePurchaseReceiptCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.SupplierInvoiceNo).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Items).NotEmpty().WithMessage("Phiếu nhập kho phải có ít nhất 1 phụ tùng.");
        RuleFor(x => x.Items)
            .Must(items => items.Select(i => i.PartId).Distinct().Count() == items.Count)
            .When(x => x.Items is { Count: > 0 })
            .WithMessage("Không được trùng lặp mã phụ tùng trong cùng một phiếu nhập.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.PartId).NotEmpty();
            item.RuleFor(i => i.Quantity).GreaterThan(0m);
            item.RuleFor(i => i.ImportUnitCost).GreaterThanOrEqualTo(0m);
        });
    }
}

public sealed class CreatePurchaseReceiptCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CreatePurchaseReceiptCommand, PurchaseReceiptDto>
{
    public async Task<PurchaseReceiptDto> Handle(CreatePurchaseReceiptCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người thực hiện nhập kho.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var supplier = await db.Suppliers
            .FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy nhà cung cấp '{request.SupplierId}'.");

        if (!supplier.IsActive)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Nhà cung cấp '{supplier.Name}' đang ngừng hoạt động.");
        }

        var partIds = request.Items.Select(i => i.PartId).Distinct().OrderBy(id => id).ToList();
        var parts = await db.Parts
            .Where(p => partIds.Contains(p.Id))
            .OrderBy(p => p.Id)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        if (parts.Count != partIds.Count)
        {
            Guid missingId = partIds.First(id => !parts.ContainsKey(id));
            throw DomainException.NotFound($"Không tìm thấy phụ tùng '{missingId}'.");
        }

        string receiptNumber = await DocumentNumberGenerator.NextPurchaseReceiptNumberAsync(db, now, cancellationToken);
        var receipt = StockPurchaseReceipt.Create(
            receiptNumber,
            supplier.Id,
            actorId,
            now,
            request.SupplierInvoiceNo,
            request.Notes);

        var itemDtos = new List<PurchaseReceiptItemDto>();

        foreach (var input in request.Items)
        {
            var part = parts[input.PartId];
            part.ReceivePurchase(input.Quantity, input.ImportUnitCost);
            receipt.AddItem(part.Id, input.Quantity, input.ImportUnitCost);

            var addedItem = receipt.Items.Last();

            // AI-RULE-03: Immutable StockLedger in same transaction
            db.StockLedgers.Add(StockLedger.Create(
                part.Id,
                StockMovementType.PurchaseIn,
                StockReferenceType.PurchaseReceipt,
                receipt.Id,
                receipt.ReceiptNumber,
                null,
                addedItem.Quantity,
                0m,
                part.OnHandQty,
                part.ReservedQty,
                addedItem.ImportUnitCost,
                actorId,
                request.Notes ?? $"Nhập kho từ NCC {supplier.Name}",
                now));

            itemDtos.Add(new PurchaseReceiptItemDto(
                addedItem.Id,
                part.Id,
                part.Sku,
                part.Name,
                addedItem.Quantity,
                addedItem.ImportUnitCost,
                addedItem.LineTotal,
                part.OnHandQty,
                part.WeightedAvgCost));
        }

        db.StockPurchaseReceipts.Add(receipt);

        Guid? apId = null;
        string? apNumber = null;
        if (receipt.TotalAmount > 0m)
        {
            apNumber = await DocumentNumberGenerator.NextPayableNumberAsync(db, now, cancellationToken);
            var dueDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(supplier.PaymentTermDays);

            var ap = AccountsPayable.Create(
                apNumber,
                supplier.Id,
                PayableSourceType.PurchaseReceipt,
                receipt.Id,
                null,
                null,
                receipt.TotalAmount,
                dueDate,
                now);

            supplier.AddPayable(receipt.TotalAmount);
            db.AccountsPayables.Add(ap);
            apId = ap.Id;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PurchaseReceiptDto(
            receipt.Id,
            receipt.ReceiptNumber,
            supplier.Id,
            supplier.Name,
            receipt.SupplierInvoiceNo,
            receipt.TotalAmount,
            receipt.ReceivedByUserId,
            receipt.ReceivedAt,
            receipt.Notes,
            apId,
            apNumber,
            itemDtos);
    }
}

// 2. Issue Stock Parts for RO (Approved / InProgress -> Lock UnitCostSnapshot = Part.WeightedAvgCost + StockLedger IssueToRO)
public sealed record IssuePartsForRoCommand(
    Guid RepairOrderId,
    IReadOnlyList<Guid>? LineItemIds = null,
    string? Notes = null) : IRequest<IssuePartsResultDto>;

public sealed class IssuePartsForRoCommandValidator : AbstractValidator<IssuePartsForRoCommand>
{
    public IssuePartsForRoCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class IssuePartsForRoCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<IssuePartsForRoCommand, IssuePartsResultDto>
{
    public async Task<IssuePartsResultDto> Handle(IssuePartsForRoCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được thủ kho thực hiện xuất kho.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status is not (RepairOrderStatus.Approved or RepairOrderStatus.InProgress))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ được xuất phụ tùng cho RO ở trạng thái Approved hoặc InProgress (hiện tại: {ro.Status}).");
        }

        var eligibleLines = ro.LineItems
            .Where(li =>
                li.LineItemType == LineItemType.StockPart &&
                li.ApprovalStatus == ApprovalStatus.Approved &&
                li.FulfillmentStatus is FulfillmentStatus.Reserved or FulfillmentStatus.Shortage &&
                li.IssuedQty < li.Quantity)
            .ToList();

        if (request.LineItemIds is { Count: > 0 })
        {
            var requestedSet = request.LineItemIds.ToHashSet();
            eligibleLines = eligibleLines.Where(li => requestedSet.Contains(li.Id)).ToList();
        }

        if (eligibleLines.Count == 0)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Không có dòng phụ tùng hợp lệ nào cần xuất kho trên lệnh sửa chữa này.");
        }

        var partIds = eligibleLines
            .Where(li => li.PartId.HasValue)
            .Select(li => li.PartId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        var parts = await db.Parts
            .Where(p => partIds.Contains(p.Id))
            .OrderBy(p => p.Id)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var issuedDtos = new List<IssuedPartLineDto>();

        foreach (var line in eligibleLines.OrderBy(l => l.PartId))
        {
            if (!line.PartId.HasValue || !parts.TryGetValue(line.PartId.Value, out var part))
            {
                throw DomainException.NotFound($"Không tìm thấy mã phụ tùng cho dòng '{line.ItemName}'.");
            }

            decimal issueQty = Math.Round(line.Quantity - line.IssuedQty, 2, MidpointRounding.AwayFromZero);
            decimal reservedToRelease = Math.Min(line.ReservedQty, issueQty);

            // AI-RULE-05: Lock UnitCostSnapshot = Part.WeightedAvgCost at exact IssueToRO transaction
            decimal lockedCost = part.Issue(issueQty, reservedToRelease);
            line.MarkIssued(issueQty, lockedCost);

            db.StockLedgers.Add(StockLedger.Create(
                part.Id,
                StockMovementType.IssueToRO,
                StockReferenceType.RepairOrder,
                ro.Id,
                ro.RoNumber,
                line.Id,
                -issueQty,
                -reservedToRelease,
                part.OnHandQty,
                part.ReservedQty,
                lockedCost,
                actorId,
                request.Notes ?? $"Xuất kho cho {ro.RoNumber}",
                now));

            issuedDtos.Add(new IssuedPartLineDto(
                line.Id,
                part.Id,
                part.Sku,
                line.IssuedQty,
                line.UnitCostSnapshot,
                line.FulfillmentStatus));
        }

        ro.RefreshKanbanStage();

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        string displayPlate = ro.Vehicle?.DisplayPlate ?? string.Empty;
        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                displayPlate,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                ro.ServiceBay?.Name,
                "PARTS_ISSUED",
                now),
            cancellationToken);

        await InventoryNotificationHelper.NotifyPartsReadyIfCompleteAsync(
            notifier, ro, displayPlate, now, cancellationToken);

        return new IssuePartsResultDto(ro.Id, ro.RoNumber, ro.KanbanStage, issuedDtos);
    }
}

// 3. Receive Buy-In Part (FR-INV-05: Does NOT touch parts table, locks UnitCostSnapshot, creates AccountsPayable SourceType = BuyInPart)
public sealed record ReceiveBuyInPartCommand(
    Guid RepairOrderId,
    Guid LineItemId,
    decimal? ActualUnitCost = null) : IRequest<ReceiveBuyInResultDto>;

public sealed class ReceiveBuyInPartCommandValidator : AbstractValidator<ReceiveBuyInPartCommand>
{
    public ReceiveBuyInPartCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.LineItemId).NotEmpty();
        RuleFor(x => x.ActualUnitCost).GreaterThanOrEqualTo(0m).When(x => x.ActualUnitCost.HasValue);
    }
}

public sealed class ReceiveBuyInPartCommandHandler(
    IApplicationDbContext db,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<ReceiveBuyInPartCommand, ReceiveBuyInResultDto>
{
    public async Task<ReceiveBuyInResultDto> Handle(ReceiveBuyInPartCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status is not (RepairOrderStatus.Approved or RepairOrderStatus.InProgress))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ được nhận phụ tùng mua ngoài khi RO ở trạng thái Approved hoặc InProgress (hiện tại: {ro.Status}).");
        }

        var line = ro.LineItems.FirstOrDefault(li => li.Id == request.LineItemId)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục '{request.LineItemId}' trên RO.");

        if (!line.SupplierId.HasValue)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Hạng mục mua ngoài chưa gắn nhà cung cấp.");
        }

        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == line.SupplierId.Value, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy nhà cung cấp '{line.SupplierId}'.");

        line.MarkBuyInReceived(request.ActualUnitCost);

        decimal apAmount = Math.Round(line.Quantity * line.UnitCostSnapshot, 0, MidpointRounding.AwayFromZero);
        Guid? apId = null;
        string? apNumber = null;

        if (apAmount > 0m)
        {
            apNumber = await DocumentNumberGenerator.NextPayableNumberAsync(db, now, cancellationToken);
            var dueDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(supplier.PaymentTermDays);

            var ap = AccountsPayable.Create(
                apNumber,
                supplier.Id,
                PayableSourceType.BuyInPart,
                null,
                ro.Id,
                line.Id,
                apAmount,
                dueDate,
                now);

            supplier.AddPayable(apAmount);
            db.AccountsPayables.Add(ap);
            apId = ap.Id;
        }

        ro.RefreshKanbanStage();

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        string displayPlate = ro.Vehicle?.DisplayPlate ?? string.Empty;
        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                displayPlate,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                ro.ServiceBay?.Name,
                "BUYIN_RECEIVED",
                now),
            cancellationToken);

        await InventoryNotificationHelper.NotifyPartsReadyIfCompleteAsync(
            notifier, ro, displayPlate, now, cancellationToken);

        return new ReceiveBuyInResultDto(
            ro.Id,
            ro.RoNumber,
            line.Id,
            line.ItemName,
            supplier.Id,
            line.Quantity,
            line.UnitCostSnapshot,
            line.FulfillmentStatus,
            ro.KanbanStage,
            apId,
            apNumber);
    }
}

// 4a. Partial Return Step 1 (FrontDesk): Cancel unissued immediately OR move Issued -> ReturnPending
public sealed record RequestPartReturnCommand(
    Guid RepairOrderId,
    Guid LineItemId,
    string Reason) : IRequest<RequestPartReturnResultDto>;

public sealed class RequestPartReturnCommandValidator : AbstractValidator<RequestPartReturnCommand>
{
    public RequestPartReturnCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.LineItemId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(500);
    }
}

public sealed class RequestPartReturnCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<RequestPartReturnCommand, RequestPartReturnResultDto>
{
    public async Task<RequestPartReturnResultDto> Handle(RequestPartReturnCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người yêu cầu hoàn kho.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status is not (RepairOrderStatus.Approved or RepairOrderStatus.InProgress))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ được hoàn trả phụ tùng khi RO đang ở trạng thái Approved hoặc InProgress (hiện tại: {ro.Status}).");
        }

        var line = ro.LineItems.FirstOrDefault(li => li.Id == request.LineItemId)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục '{request.LineItemId}' trên RO.");

        if (line.LineItemType != LineItemType.StockPart)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ áp dụng hoàn trả kho cho phụ tùng kho nội bộ (StockPart).");
        }

        decimal releasedQty = 0m;
        string auditAction;
        string oldValuesJson = JsonSerializer.Serialize(new
        {
            line.ApprovalStatus,
            line.FulfillmentStatus,
            line.ReservedQty,
            line.IssuedQty
        });

        if (line.IssuedQty == 0m && line.FulfillmentStatus is FulfillmentStatus.Reserved or FulfillmentStatus.Shortage)
        {
            releasedQty = line.CancelUnissuedPart();
            if (releasedQty > 0m && line.PartId.HasValue)
            {
                var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == line.PartId.Value, cancellationToken)
                    ?? throw DomainException.NotFound($"Không tìm thấy phụ tùng '{line.PartId}'.");

                part.ReleaseReservation(releasedQty);

                db.StockLedgers.Add(StockLedger.Create(
                    part.Id,
                    StockMovementType.ReleaseReserve,
                    StockReferenceType.RepairOrder,
                    ro.Id,
                    ro.RoNumber,
                    line.Id,
                    0m,
                    -releasedQty,
                    part.OnHandQty,
                    part.ReservedQty,
                    part.WeightedAvgCost,
                    actorId,
                    $"Hủy giữ chỗ dòng phụ tùng: {request.Reason.Trim()}",
                    now));
            }

            ro.RecalculateTotals();
            ro.RefreshKanbanStage();
            auditAction = "PART_UNISSUED_CANCELLED";
        }
        else
        {
            line.RequestReturn();
            ro.RefreshKanbanStage();
            auditAction = "PART_RETURN_REQUESTED";
        }

        db.AuditLogs.Add(AuditLog.Create(
            actorId,
            currentUser.FullName ?? currentUser.Username ?? "System",
            currentUser.Role ?? "ServiceAdvisor",
            currentUser.IpAddress,
            auditAction,
            nameof(RoLineItem),
            line.Id.ToString(),
            oldValuesJson,
            JsonSerializer.Serialize(new
            {
                line.ApprovalStatus,
                line.FulfillmentStatus,
                line.ReservedQty,
                line.IssuedQty,
                ReleasedQty = releasedQty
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
                auditAction,
                now),
            cancellationToken);

        return new RequestPartReturnResultDto(
            ro.Id,
            ro.RoNumber,
            line.Id,
            line.ApprovalStatus,
            line.FulfillmentStatus,
            releasedQty,
            ro.KanbanStage,
            ro.GrandTotalAmount);
    }
}

// 4b. Partial Return Step 2 (WarehouseOps): Confirm physical return -> OnHandQty += qty, recalc WAC by UnitCostSnapshot, StockLedger ReturnFromRO
public sealed record ConfirmPartReturnCommand(
    Guid RepairOrderId,
    Guid LineItemId,
    string? Notes = null) : IRequest<ConfirmPartReturnResultDto>;

public sealed class ConfirmPartReturnCommandValidator : AbstractValidator<ConfirmPartReturnCommand>
{
    public ConfirmPartReturnCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.LineItemId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class ConfirmPartReturnCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<ConfirmPartReturnCommand, ConfirmPartReturnResultDto>
{
    public async Task<ConfirmPartReturnResultDto> Handle(ConfirmPartReturnCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được thủ kho xác nhận hoàn nhập.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status is not (RepairOrderStatus.Approved or RepairOrderStatus.InProgress))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ được xác nhận hoàn nhập khi RO đang ở trạng thái Approved hoặc InProgress (hiện tại: {ro.Status}).");
        }

        var line = ro.LineItems.FirstOrDefault(li => li.Id == request.LineItemId)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục '{request.LineItemId}' trên RO.");

        if (!line.PartId.HasValue)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Hạng mục không có mã phụ tùng kho nội bộ.");
        }

        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == line.PartId.Value, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy phụ tùng '{line.PartId}'.");

        string oldValuesJson = JsonSerializer.Serialize(new
        {
            part.OnHandQty,
            part.WeightedAvgCost,
            line.FulfillmentStatus,
            line.IssuedQty
        });

        (decimal returnQty, decimal returnUnitCost) = line.ConfirmReturn();
        part.ReturnFromRo(returnQty, returnUnitCost);

        db.StockLedgers.Add(StockLedger.Create(
            part.Id,
            StockMovementType.ReturnFromRO,
            StockReferenceType.RepairOrder,
            ro.Id,
            ro.RoNumber,
            line.Id,
            returnQty,
            0m,
            part.OnHandQty,
            part.ReservedQty,
            returnUnitCost,
            actorId,
            request.Notes ?? $"Hoàn nhập kho từ {ro.RoNumber}",
            now));

        ro.RecalculateTotals();
        ro.RefreshKanbanStage();

        db.AuditLogs.Add(AuditLog.Create(
            actorId,
            currentUser.FullName ?? currentUser.Username ?? "WarehouseKeeper",
            currentUser.Role ?? "WarehouseKeeper",
            currentUser.IpAddress,
            "PART_RETURN_CONFIRMED",
            nameof(RoLineItem),
            line.Id.ToString(),
            oldValuesJson,
            JsonSerializer.Serialize(new
            {
                part.OnHandQty,
                part.WeightedAvgCost,
                line.FulfillmentStatus,
                line.ApprovalStatus,
                ReturnQty = returnQty,
                ReturnUnitCost = returnUnitCost
            }),
            request.Notes,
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
                "PART_RETURN_CONFIRMED",
                now),
            cancellationToken);

        return new ConfirmPartReturnResultDto(
            ro.Id,
            ro.RoNumber,
            line.Id,
            part.Id,
            returnQty,
            returnUnitCost,
            part.OnHandQty,
            part.WeightedAvgCost,
            line.ApprovalStatus,
            line.FulfillmentStatus,
            ro.KanbanStage,
            ro.GrandTotalAmount);
    }
}

// 5. Admin Stock Adjustment (AdminOnly -> StockLedger AdjustmentIn/AdjustmentOut + AuditLog STOCK_ADJUSTED)
public sealed record AdjustPartStockCommand(
    Guid PartId,
    decimal Delta,
    string Reason) : IRequest<AdminPartDto>;

public sealed class AdjustPartStockCommandValidator : AbstractValidator<AdjustPartStockCommand>
{
    public AdjustPartStockCommandValidator()
    {
        RuleFor(x => x.PartId).NotEmpty();
        RuleFor(x => x.Delta).NotEqual(0m).WithMessage("Số lượng điều chỉnh tồn kho phải khác 0.");
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
    }
}

public sealed class AdjustPartStockCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<AdjustPartStockCommand, AdminPartDto>
{
    public async Task<AdminPartDto> Handle(AdjustPartStockCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được Admin thực hiện điều chỉnh kho.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == request.PartId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy phụ tùng '{request.PartId}'.");

        string oldValuesJson = JsonSerializer.Serialize(new
        {
            part.OnHandQty,
            part.ReservedQty,
            part.WeightedAvgCost
        });

        part.AdjustStock(request.Delta);

        var movementType = request.Delta > 0m
            ? StockMovementType.AdjustmentIn
            : StockMovementType.AdjustmentOut;

        db.StockLedgers.Add(StockLedger.Create(
            part.Id,
            movementType,
            StockReferenceType.ManualAdjustment,
            part.Id,
            $"ADJ-{now:yyyyMMddHHmm}",
            null,
            request.Delta,
            0m,
            part.OnHandQty,
            part.ReservedQty,
            part.WeightedAvgCost,
            actorId,
            request.Reason.Trim(),
            now));

        db.AuditLogs.Add(AuditLog.Create(
            actorId,
            currentUser.FullName ?? currentUser.Username ?? "Admin",
            currentUser.Role ?? "Admin",
            currentUser.IpAddress,
            "STOCK_ADJUSTED",
            nameof(Part),
            part.Id.ToString(),
            oldValuesJson,
            JsonSerializer.Serialize(new
            {
                part.OnHandQty,
                part.ReservedQty,
                Delta = request.Delta
            }),
            request.Reason.Trim(),
            now));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return (AdminPartDto)PartDtoMapper.MapForRole(part, UserRole.Admin);
    }
}

internal static class InventoryNotificationHelper
{
    public static async Task NotifyPartsReadyIfCompleteAsync(
        IWorkshopNotifier notifier,
        RepairOrder ro,
        string displayPlate,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        bool anyPartLines = ro.LineItems.Any(li =>
            li.ApprovalStatus == ApprovalStatus.Approved &&
            li.LineItemType is LineItemType.StockPart or LineItemType.BuyInPart);

        if (!anyPartLines)
            return;

        bool anyPendingParts = ro.LineItems.Any(li =>
            li.ApprovalStatus == ApprovalStatus.Approved &&
            li.FulfillmentStatus is FulfillmentStatus.Reserved
                or FulfillmentStatus.Shortage
                or FulfillmentStatus.OrderedBuyIn
                or FulfillmentStatus.ReturnPending);

        if (anyPendingParts)
            return;

        var techIds = ro.LineItems
            .Where(li => li.LineItemType == LineItemType.Labor &&
                         li.ApprovalStatus == ApprovalStatus.Approved &&
                         li.TechnicianId.HasValue)
            .Select(li => li.TechnicianId!.Value)
            .Distinct()
            .ToList();

        await notifier.NotifyPartsReadyForBayAsync(
            new PartsReadyForBayEvent(
                ro.Id,
                ro.RoNumber,
                displayPlate,
                ro.ServiceBayId,
                ro.ServiceBay?.Name,
                now),
            techIds,
            cancellationToken);
    }
}
