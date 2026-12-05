using System.Text.Json;
using FluentValidation;
using GarageFlow.Application.Common.Helpers;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.RepairOrders.Commands;

// Shared line-item request input for Quote Draft & Supplemental Quotes
public sealed record QuoteLineItemInput(
    LineItemType LineItemType,
    DviRiskLevel DviRiskLevel,
    bool IsMandatory,
    bool IsWarrantyRework,
    Guid? PartId,
    Guid? SupplierId,
    Guid? TechnicianId,
    string? ItemCode,
    string? ItemName,
    string? DviFindingNote,
    string? Unit,
    decimal Quantity,
    decimal? EstimatedUnitCost,
    decimal? UnitPrice,
    decimal DiscountPercent,
    decimal? VatRate,
    decimal? CommissionPercent,
    int? WarrantyMonths,
    int? WarrantyKm);

internal sealed record QuoteLineLookups(
    IReadOnlyDictionary<Guid, Part> Parts,
    IReadOnlyDictionary<Guid, Supplier> Suppliers,
    IReadOnlyDictionary<Guid, User> Technicians);

internal static class QuoteLineItemInputBuilder
{
    public static async Task<QuoteLineLookups> LoadLookupsAsync(
        IApplicationDbContext db,
        IReadOnlyList<QuoteLineItemInput> inputs,
        CancellationToken cancellationToken)
    {
        var partIds = inputs
            .Where(i => i.LineItemType == LineItemType.StockPart && i.PartId.HasValue)
            .Select(i => i.PartId!.Value)
            .Distinct()
            .ToList();

        var supplierIds = inputs
            .Where(i => i.LineItemType == LineItemType.BuyInPart && i.SupplierId.HasValue)
            .Select(i => i.SupplierId!.Value)
            .Distinct()
            .ToList();

        var techIds = inputs
            .Where(i => i.LineItemType == LineItemType.Labor && i.TechnicianId.HasValue)
            .Select(i => i.TechnicianId!.Value)
            .Distinct()
            .ToList();

        var parts = partIds.Count == 0
            ? new Dictionary<Guid, Part>()
            : await db.Parts.AsNoTracking().Where(p => partIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);

        var suppliers = supplierIds.Count == 0
            ? new Dictionary<Guid, Supplier>()
            : await db.Suppliers.AsNoTracking().Where(s => supplierIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);

        var technicians = techIds.Count == 0
            ? new Dictionary<Guid, User>()
            : await db.Users.AsNoTracking().Where(u => techIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, cancellationToken);

        return new QuoteLineLookups(parts, suppliers, technicians);
    }

    public static IReadOnlyList<RoLineItem> BuildLines(
        QuoteLineLookups lookups,
        Guid repairOrderId,
        Guid quoteRevisionId,
        IReadOnlyList<QuoteLineItemInput> inputs,
        UserRole actorRole,
        DateTimeOffset now)
    {
        var parts = lookups.Parts;
        var suppliers = lookups.Suppliers;
        var technicians = lookups.Technicians;

        var result = new List<RoLineItem>(inputs.Count);

        foreach (var input in inputs)
        {
            switch (input.LineItemType)
            {
                case LineItemType.StockPart:
                {
                    if (!input.PartId.HasValue || !parts.TryGetValue(input.PartId.Value, out var part))
                    {
                        throw DomainException.NotFound($"Không tìm thấy phụ tùng '{input.PartId}'.");
                    }

                    if (!part.IsActive)
                    {
                        throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Phụ tùng '{part.Sku}' đã ngừng kinh doanh.");
                    }

                    result.Add(RoLineItem.CreateStockPart(
                        repairOrderId,
                        quoteRevisionId,
                        part.Id,
                        part.Sku,
                        string.IsNullOrWhiteSpace(input.ItemName) ? part.Name : input.ItemName,
                        string.IsNullOrWhiteSpace(input.Unit) ? part.Unit : input.Unit,
                        input.Quantity,
                        part.WeightedAvgCost, // AI-RULE-05: Only EstimatedUnitCost at quote time
                        input.UnitPrice ?? part.DefaultSellPrice,
                        input.DiscountPercent,
                        input.VatRate ?? part.DefaultVatRate,
                        input.DviRiskLevel,
                        input.IsMandatory,
                        input.WarrantyMonths ?? part.DefaultWarrantyMonths,
                        input.WarrantyKm ?? part.DefaultWarrantyKm,
                        input.DviFindingNote,
                        now));
                    break;
                }

                case LineItemType.BuyInPart:
                {
                    if (!input.SupplierId.HasValue || !suppliers.TryGetValue(input.SupplierId.Value, out var supplier))
                    {
                        throw DomainException.NotFound($"Không tìm thấy nhà cung cấp '{input.SupplierId}'.");
                    }

                    if (!supplier.IsActive)
                    {
                        throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Nhà cung cấp '{supplier.Name}' đang ngừng hoạt động.");
                    }

                    result.Add(RoLineItem.CreateBuyInPart(
                        repairOrderId,
                        quoteRevisionId,
                        supplier.Id,
                        string.IsNullOrWhiteSpace(input.ItemCode) ? $"BUYIN-{supplier.Code}" : input.ItemCode,
                        input.ItemName ?? throw new DomainException(ErrorCodes.ValidationError, "Tên phụ tùng mua ngoài không được để trống.", 400),
                        string.IsNullOrWhiteSpace(input.Unit) ? "Cái" : input.Unit,
                        input.Quantity,
                        input.EstimatedUnitCost ?? 0m,
                        input.UnitPrice ?? 0m,
                        input.DiscountPercent,
                        input.VatRate ?? 10m,
                        input.DviRiskLevel,
                        input.IsMandatory,
                        input.WarrantyMonths ?? 0,
                        input.WarrantyKm ?? 0,
                        input.DviFindingNote,
                        now));
                    break;
                }

                case LineItemType.Labor:
                {
                    User? tech = null;
                    if (input.TechnicianId.HasValue)
                    {
                        if (!technicians.TryGetValue(input.TechnicianId.Value, out tech) || tech.Role != UserRole.Technician)
                        {
                            throw DomainException.NotFound($"Không tìm thấy kỹ thuật viên '{input.TechnicianId}'.");
                        }
                    }

                    decimal defaultComm = tech?.DefaultCommissionPercent ?? 0m;
                    decimal effectiveComm = input.CommissionPercent ?? defaultComm;

                    if (actorRole != UserRole.Admin && input.CommissionPercent.HasValue && effectiveComm != defaultComm)
                    {
                        throw DomainException.Forbidden("Chỉ Admin mới có quyền chỉnh sửa % hoa hồng kỹ thuật viên.");
                    }

                    result.Add(RoLineItem.CreateLabor(
                        repairOrderId,
                        quoteRevisionId,
                        tech?.Id,
                        string.IsNullOrWhiteSpace(input.ItemCode) ? "DV-CONG" : input.ItemCode,
                        input.ItemName ?? throw new DomainException(ErrorCodes.ValidationError, "Tên công việc kỹ thuật không được để trống.", 400),
                        string.IsNullOrWhiteSpace(input.Unit) ? "Công" : input.Unit,
                        input.Quantity,
                        input.UnitPrice ?? 0m,
                        input.DiscountPercent,
                        input.VatRate ?? 8m,
                        effectiveComm,
                        input.DviRiskLevel,
                        input.IsMandatory,
                        input.IsWarrantyRework,
                        input.DviFindingNote,
                        now));
                    break;
                }
            }
        }

        return result;
    }

    public static void ConfigureItemValidator(AbstractValidator<QuoteLineItemInput> v)
    {
        v.RuleFor(i => i.LineItemType).IsInEnum();
        v.RuleFor(i => i.DviRiskLevel).IsInEnum();
        v.RuleFor(i => i.Quantity).GreaterThan(0m);
        v.RuleFor(i => i.DiscountPercent).InclusiveBetween(0m, 100m);
        v.RuleFor(i => i.VatRate).Must(r => !r.HasValue || r.Value is 0m or 8m or 10m)
            .WithMessage("Thuế suất VAT chỉ hỗ trợ 0%, 8% hoặc 10%.");
        v.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0m).When(i => i.UnitPrice.HasValue);
        v.RuleFor(i => i.EstimatedUnitCost).GreaterThanOrEqualTo(0m).When(i => i.EstimatedUnitCost.HasValue);
        v.RuleFor(i => i.CommissionPercent).InclusiveBetween(0m, 100m).When(i => i.CommissionPercent.HasValue);
        v.RuleFor(i => i.PartId).NotEmpty().When(i => i.LineItemType == LineItemType.StockPart);
        v.RuleFor(i => i.SupplierId).NotEmpty().When(i => i.LineItemType == LineItemType.BuyInPart);
        v.RuleFor(i => i.ItemName).NotEmpty().MaximumLength(250).When(i => i.LineItemType != LineItemType.StockPart);
    }
}

// 1. Create Repair Order (Intake -> Received + VehicleOdoHistory)
public sealed record CreateRepairOrderCommand(
    Guid VehicleId,
    int IntakeOdo,
    short FuelLevelPercent,
    string CustomerSymptoms,
    string? ExteriorConditionNote,
    string? PersonalBelongingsNote,
    bool IsMeterResetOverride = false) : IRequest<object>;

public sealed class CreateRepairOrderCommandValidator : AbstractValidator<CreateRepairOrderCommand>
{
    public CreateRepairOrderCommandValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.IntakeOdo).GreaterThanOrEqualTo(0);
        RuleFor(x => x.FuelLevelPercent).InclusiveBetween((short)0, (short)100);
        RuleFor(x => x.CustomerSymptoms).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.ExteriorConditionNote).MaximumLength(500);
        RuleFor(x => x.PersonalBelongingsNote).MaximumLength(500);
    }
}

public sealed class CreateRepairOrderCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<CreateRepairOrderCommand, object>
{
    public async Task<object> Handle(CreateRepairOrderCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người tiếp nhận xe.");

        if (request.IsMeterResetOverride && currentUser.RoleEnum != UserRole.Admin)
        {
            throw DomainException.Forbidden("Chỉ Admin mới có quyền xác nhận thay/tua đồng hồ ODO khi chỉ số ODO lùi.");
        }

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var vehicle = await db.Vehicles
            .FirstOrDefaultAsync(v => v.Id == request.VehicleId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy xe '{request.VehicleId}'.");

        int previousOdo = vehicle.LatestOdo;
        vehicle.RecordOdo(request.IntakeOdo, request.IsMeterResetOverride);

        string roNumber = await DocumentNumberGenerator.NextRepairOrderNumberAsync(db, now, cancellationToken);
        var ro = RepairOrder.CreateReceived(
            roNumber,
            vehicle.Id,
            vehicle.CustomerId,
            actorId,
            request.IntakeOdo,
            request.FuelLevelPercent,
            request.CustomerSymptoms,
            now,
            request.ExteriorConditionNote,
            request.PersonalBelongingsNote);

        db.RepairOrders.Add(ro);
        db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(
            vehicle.Id,
            ro.Id,
            request.IntakeOdo,
            actorId,
            request.IsMeterResetOverride,
            now));

        if (request.IsMeterResetOverride)
        {
            db.AuditLogs.Add(AuditLog.Create(
                actorId,
                currentUser.FullName ?? currentUser.Username ?? "Admin",
                currentUser.Role ?? "Admin",
                currentUser.IpAddress,
                "ODO_RESET_OVERRIDE",
                nameof(Vehicle),
                vehicle.Id.ToString(),
                JsonSerializer.Serialize(new { LatestOdo = previousOdo }),
                JsonSerializer.Serialize(new { LatestOdo = request.IntakeOdo, RoNumber = roNumber }),
                "Admin xác nhận thay/reset đồng hồ công-tơ-mét khi tiếp nhận xe",
                now));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                vehicle.DisplayPlate,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                null,
                "RO_CREATED",
                now),
            cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 2. Save Quote Draft
public sealed record SaveQuoteDraftCommand(
    Guid RepairOrderId,
    string? DiagnosticSummary,
    decimal OrderDiscountPercent,
    IReadOnlyList<QuoteLineItemInput> Items) : IRequest<object>;

public sealed class SaveQuoteDraftCommandValidator : AbstractValidator<SaveQuoteDraftCommand>
{
    public SaveQuoteDraftCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.DiagnosticSummary).MaximumLength(1500);
        RuleFor(x => x.OrderDiscountPercent).InclusiveBetween(0m, 100m);
        RuleFor(x => x.Items).NotNull();
        RuleForEach(x => x.Items).ChildRules(QuoteLineItemInputBuilder.ConfigureItemValidator);
    }
}

public sealed class SaveQuoteDraftCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    TimeProvider timeProvider)
    : IRequestHandler<SaveQuoteDraftCommand, object>
{
    public async Task<object> Handle(SaveQuoteDraftCommand request, CancellationToken cancellationToken)
    {
        var role = currentUser.RoleEnum ?? UserRole.ServiceAdvisor;
        var now = timeProvider.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status is not (RepairOrderStatus.Received or RepairOrderStatus.Expired))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể lập hoặc cập nhật nháp báo giá khi RO ở trạng thái Received hoặc Expired (hiện tại: {ro.Status}).");
        }

        var lookups = await QuoteLineItemInputBuilder.LoadLookupsAsync(db, request.Items, cancellationToken);

        IReadOnlyList<RoLineItem> resolvedLines = [];
        var (draftRev, isNewRevision, removedLines) = ro.SaveQuoteDraft(
            request.DiagnosticSummary,
            request.OrderDiscountPercent,
            revId =>
            {
                resolvedLines = QuoteLineItemInputBuilder.BuildLines(
                    lookups, ro.Id, revId, request.Items, role, now);
                return resolvedLines;
            },
            now);

        if (isNewRevision)
        {
            db.RoQuoteRevisions.Add(draftRev);
        }

        if (removedLines.Count > 0)
        {
            db.RoLineItems.RemoveRange(removedLines);
        }

        if (resolvedLines.Count > 0)
        {
            db.RoLineItems.AddRange(resolvedLines);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 3. Approve Discount Override (AdminOnly)
public sealed record ApproveDiscountOverrideCommand(
    Guid RepairOrderId,
    string Reason) : IRequest<object>;

public sealed class ApproveDiscountOverrideCommandValidator : AbstractValidator<ApproveDiscountOverrideCommand>
{
    public ApproveDiscountOverrideCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
    }
}

public sealed class ApproveDiscountOverrideCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    TimeProvider timeProvider)
    : IRequestHandler<ApproveDiscountOverrideCommand, object>
{
    public async Task<object> Handle(ApproveDiscountOverrideCommand request, CancellationToken cancellationToken)
    {
        Guid adminId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được Admin phê duyệt.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        Guid? oldAdminId = ro.DiscountApprovedByAdminId;
        ro.ApproveDiscountOverride(adminId);

        db.AuditLogs.Add(AuditLog.Create(
            adminId,
            currentUser.FullName ?? currentUser.Username ?? "Admin",
            currentUser.Role ?? "Admin",
            currentUser.IpAddress,
            "DISCOUNT_OVERRIDE",
            nameof(RepairOrder),
            ro.Id.ToString(),
            JsonSerializer.Serialize(new { DiscountApprovedByAdminId = oldAdminId, EffectiveDiscountPercent = ro.GetEffectiveDiscountPercent() }),
            JsonSerializer.Serialize(new { DiscountApprovedByAdminId = adminId, EffectiveDiscountPercent = ro.GetEffectiveDiscountPercent() }),
            request.Reason.Trim(),
            now));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 4. Send Initial Quote (Generate 256-bit Base64Url rawToken, store SHA-256 hex in DB, 7-day expiry)
public sealed record SendQuoteCommand(Guid RepairOrderId) : IRequest<SendQuoteResponseDto>;

public sealed class SendQuoteCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<SendQuoteCommand, SendQuoteResponseDto>
{
    public async Task<SendQuoteResponseDto> Handle(SendQuoteCommand request, CancellationToken cancellationToken)
    {
        var role = currentUser.RoleEnum ?? UserRole.ServiceAdvisor;
        var now = timeProvider.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        (string rawToken, string tokenHash) = MagicLinkTokenGenerator.Generate();
        var sentRevision = ro.SendInitialQuote(role, tokenHash, now);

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
                "QUOTE_SENT",
                now),
            cancellationToken);

        return new SendQuoteResponseDto(
            ro.Id,
            ro.RoNumber,
            sentRevision.Id,
            sentRevision.RevisionNumber,
            sentRevision.IsSupplemental,
            ro.Status,
            ro.KanbanStage,
            rawToken,
            $"/quote/{rawToken}",
            sentRevision.SentAt!.Value,
            sentRevision.ExpiresAt!.Value,
            ro.GrandTotalAmount,
            ro.GetEffectiveDiscountPercent());
    }
}

// 5. Create & Send Supplemental Quote v2+ while InProgress
public sealed record CreateSupplementalQuoteCommand(
    Guid RepairOrderId,
    IReadOnlyList<QuoteLineItemInput> Items) : IRequest<SendQuoteResponseDto>;

public sealed class CreateSupplementalQuoteCommandValidator : AbstractValidator<CreateSupplementalQuoteCommand>
{
    public CreateSupplementalQuoteCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty().WithMessage("Báo giá phát sinh phải có ít nhất 1 hạng mục.");
        RuleForEach(x => x.Items).ChildRules(QuoteLineItemInputBuilder.ConfigureItemValidator);
    }
}

public sealed class CreateSupplementalQuoteCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<CreateSupplementalQuoteCommand, SendQuoteResponseDto>
{
    public async Task<SendQuoteResponseDto> Handle(CreateSupplementalQuoteCommand request, CancellationToken cancellationToken)
    {
        var role = currentUser.RoleEnum ?? UserRole.ServiceAdvisor;
        var now = timeProvider.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        if (ro.Status != RepairOrderStatus.InProgress)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể lập báo giá phát sinh (Supplemental Quote) khi RO đang ở trạng thái InProgress (hiện tại: {ro.Status}).");
        }

        var lookups = await QuoteLineItemInputBuilder.LoadLookupsAsync(db, request.Items, cancellationToken);
        (string rawToken, string tokenHash) = MagicLinkTokenGenerator.Generate();

        var (revision, addedLines) = ro.CreateAndSendSupplementalQuote(
            role,
            revId => QuoteLineItemInputBuilder.BuildLines(
                lookups, ro.Id, revId, request.Items, role, now),
            tokenHash,
            now);

        db.RoQuoteRevisions.Add(revision);
        db.RoLineItems.AddRange(addedLines);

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
                "SUPPLEMENTAL_QUOTE_SENT",
                now),
            cancellationToken);

        return new SendQuoteResponseDto(
            ro.Id,
            ro.RoNumber,
            revision.Id,
            revision.RevisionNumber,
            revision.IsSupplemental,
            ro.Status,
            ro.KanbanStage,
            rawToken,
            $"/quote/{rawToken}",
            revision.SentAt!.Value,
            revision.ExpiresAt!.Value,
            ro.GrandTotalAmount,
            ro.GetEffectiveDiscountPercent());
    }
}

// 6. Approve (or Decline) by Advisor (internal testing / phone approval before Phase 3 DVI Portal)
public sealed record ApproveByAdvisorCommand(
    Guid RepairOrderId,
    string AdvisorNote,
    Guid? QuoteRevisionId = null,
    IReadOnlyList<Guid>? SelectedLineItemIds = null,
    bool DeclineAll = false) : IRequest<object>;

public sealed class ApproveByAdvisorCommandValidator : AbstractValidator<ApproveByAdvisorCommand>
{
    public ApproveByAdvisorCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.AdvisorNote).NotEmpty().MinimumLength(3).MaximumLength(500);
    }
}

public sealed class ApproveByAdvisorCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<ApproveByAdvisorCommand, object>
{
    public async Task<object> Handle(ApproveByAdvisorCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được Cố vấn thực hiện duyệt hộ.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        var targetRevision = request.QuoteRevisionId.HasValue
            ? ro.QuoteRevisions.FirstOrDefault(r => r.Id == request.QuoteRevisionId.Value)
                ?? throw DomainException.NotFound($"Không tìm thấy phiên bản báo giá '{request.QuoteRevisionId}'.")
            : ro.QuoteRevisions
                .Where(r => r.Status == QuoteRevisionStatus.Sent)
                .OrderByDescending(r => r.RevisionNumber)
                .FirstOrDefault()
                ?? throw DomainException.BusinessRule(ErrorCodes.RoInvalidStateTransition, "Không có phiên bản báo giá nào đang ở trạng thái Sent để duyệt.");

        var shortages = new List<ShortagePartPayload>();
        int approvedLineCount = 0;

        if (request.DeclineAll)
        {
            ro.DeclineQuoteRevision(
                targetRevision.Id,
                now,
                request.AdvisorNote,
                null,
                currentUser.IpAddress,
                null,
                null);

            db.AuditLogs.Add(AuditLog.Create(
                actorId,
                currentUser.FullName ?? currentUser.Username ?? "ServiceAdvisor",
                currentUser.Role ?? "ServiceAdvisor",
                currentUser.IpAddress,
                "QUOTE_DECLINED_BY_ADVISOR",
                nameof(RepairOrder),
                ro.Id.ToString(),
                JsonSerializer.Serialize(new { RevisionId = targetRevision.Id, targetRevision.RevisionNumber }),
                JsonSerializer.Serialize(new { RoStatus = ro.Status.ToString(), RevisionStatus = targetRevision.Status.ToString() }),
                request.AdvisorNote.Trim(),
                now));
        }
        else
        {
            var selectedIds = request.SelectedLineItemIds is { Count: > 0 }
                ? request.SelectedLineItemIds
                : ro.LineItems
                    .Where(li => li.QuoteRevisionId == targetRevision.Id && li.ApprovalStatus == ApprovalStatus.Pending)
                    .Select(li => li.Id)
                    .ToList();

            var selectedSet = selectedIds.ToHashSet();
            var stockPartIds = ro.LineItems
                .Where(li => li.QuoteRevisionId == targetRevision.Id &&
                             selectedSet.Contains(li.Id) &&
                             li.LineItemType == LineItemType.StockPart &&
                             li.PartId.HasValue)
                .Select(li => li.PartId!.Value)
                .Distinct()
                .OrderBy(id => id)
                .ToList();

            var parts = stockPartIds.Count == 0
                ? new Dictionary<Guid, Part>()
                : await db.Parts
                    .Where(p => stockPartIds.Contains(p.Id))
                    .OrderBy(p => p.Id)
                    .ToDictionaryAsync(p => p.Id, cancellationToken);

            ro.ApproveQuoteRevision(
                targetRevision.Id,
                selectedIds,
                line =>
                {
                    if (!line.PartId.HasValue || !parts.TryGetValue(line.PartId.Value, out var part))
                        throw DomainException.NotFound($"Không tìm thấy phụ tùng '{line.PartId}'.");

                    // Graceful shortage fallback: reserve up to AvailableQty; remainder becomes Shortage
                    decimal qtyToReserve = Math.Min(part.AvailableQty, line.Quantity);
                    if (qtyToReserve > 0m)
                    {
                        part.Reserve(qtyToReserve);

                        db.StockLedgers.Add(StockLedger.Create(
                            part.Id,
                            StockMovementType.ReserveForRO,
                            StockReferenceType.RepairOrder,
                            ro.Id,
                            ro.RoNumber,
                            line.Id,
                            0m,
                            qtyToReserve,
                            part.OnHandQty,
                            part.ReservedQty,
                            part.WeightedAvgCost,
                            actorId,
                            $"Giữ chỗ kho khi cố vấn duyệt hộ v{targetRevision.RevisionNumber}: {request.AdvisorNote.Trim()}",
                            now));
                    }

                    if (qtyToReserve < line.Quantity)
                    {
                        shortages.Add(new ShortagePartPayload(
                            line.Id,
                            part.Id,
                            part.Sku,
                            part.Name,
                            line.Quantity,
                            qtyToReserve,
                            line.Quantity - qtyToReserve));
                    }

                    return qtyToReserve;
                },
                now,
                null,
                currentUser.IpAddress,
                null,
                request.AdvisorNote,
                null);

            approvedLineCount = ro.LineItems.Count(li =>
                li.QuoteRevisionId == targetRevision.Id &&
                li.ApprovalStatus == ApprovalStatus.Approved);

            db.AuditLogs.Add(AuditLog.Create(
                actorId,
                currentUser.FullName ?? currentUser.Username ?? "ServiceAdvisor",
                currentUser.Role ?? "ServiceAdvisor",
                currentUser.IpAddress,
                "QUOTE_APPROVED_BY_ADVISOR",
                nameof(RepairOrder),
                ro.Id.ToString(),
                JsonSerializer.Serialize(new { RevisionId = targetRevision.Id, targetRevision.RevisionNumber }),
                JsonSerializer.Serialize(new { ro.Status, ro.KanbanStage, ApprovedLineCount = selectedIds.Count }),
                request.AdvisorNote.Trim(),
                now));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        string displayPlate = ro.Vehicle?.DisplayPlate ?? string.Empty;
        if (!request.DeclineAll)
        {
            await notifier.NotifyQuoteApprovedByCustomerAsync(
                new QuoteApprovedByCustomerEvent(
                    ro.Id,
                    ro.RoNumber,
                    displayPlate,
                    targetRevision.RevisionNumber,
                    targetRevision.IsSupplemental,
                    approvedLineCount,
                    shortages.Count,
                    ro.KanbanStage,
                    now),
                cancellationToken);

            if (shortages.Count > 0)
            {
                await notifier.NotifyPartShortageDetectedAsync(
                    new PartShortageDetectedEvent(
                        ro.Id,
                        ro.RoNumber,
                        displayPlate,
                        shortages,
                        now),
                    cancellationToken);
            }
        }

        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                displayPlate,
                ro.Status,
                ro.KanbanStage,
                ro.ServiceBayId,
                ro.ServiceBay?.Name,
                request.DeclineAll ? "QUOTE_DECLINED_BY_ADVISOR" : "QUOTE_APPROVED_BY_ADVISOR",
                now),
            cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 7. Assign Bay & Start (Approved -> InProgress, or InProgress with null ServiceBayId -> assign bay)
public sealed record AssignBayAndStartCommand(
    Guid RepairOrderId,
    Guid ServiceBayId) : IRequest<object>;

public sealed class AssignBayAndStartCommandValidator : AbstractValidator<AssignBayAndStartCommand>
{
    public AssignBayAndStartCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.ServiceBayId).NotEmpty();
    }
}

public sealed class AssignBayAndStartCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<AssignBayAndStartCommand, object>
{
    public async Task<object> Handle(AssignBayAndStartCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        var bay = await db.ServiceBays
            .FirstOrDefaultAsync(b => b.Id == request.ServiceBayId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy cầu nâng '{request.ServiceBayId}'.");

        ro.AssignBayAndStart(bay, now);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await notifier.NotifyKanbanUpdatedAsync(
            new KanbanUpdatedEvent(
                ro.Id,
                ro.RoNumber,
                ro.Vehicle?.DisplayPlate ?? string.Empty,
                ro.Status,
                ro.KanbanStage,
                bay.Id,
                bay.Name,
                "BAY_ASSIGNED",
                now),
            cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 8. Submit QC (InProgress -> QC)
public sealed record SubmitQcCommand(Guid RepairOrderId) : IRequest<object>;

public sealed class SubmitQcCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<SubmitQcCommand, object>
{
    public async Task<object> Handle(SubmitQcCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .Include(r => r.ServiceBay)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        ro.SubmitForQc(ro.ServiceBay, now);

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
                null,
                "QC_SUBMITTED",
                now),
            cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 9. QC Review (Pass: QC -> Completed | Fail: QC -> InProgress with optional rework ServiceBayId)
public sealed record QcReviewCommand(
    Guid RepairOrderId,
    bool Passed,
    string? QcNote = null,
    IReadOnlyList<Guid>? ReworkLaborLineItemIds = null,
    Guid? ServiceBayId = null) : IRequest<object>;

public sealed class QcReviewCommandValidator : AbstractValidator<QcReviewCommand>
{
    public QcReviewCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.QcNote).MaximumLength(500);
        RuleFor(x => x.QcNote)
            .NotEmpty()
            .When(x => !x.Passed)
            .WithMessage("Bắt buộc nhập ghi chú lỗi kỹ thuật khi đánh trượt QC.");
    }
}

public sealed class QcReviewCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<QcReviewCommand, object>
{
    public async Task<object> Handle(QcReviewCommand request, CancellationToken cancellationToken)
    {
        Guid inspectorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người nghiệm thu QC.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        ServiceBay? reworkBay = null;
        if (request.Passed)
        {
            ro.PassQc(inspectorId, request.QcNote, now);
        }
        else
        {
            if (request.ServiceBayId.HasValue)
            {
                reworkBay = await db.ServiceBays
                    .FirstOrDefaultAsync(b => b.Id == request.ServiceBayId.Value, cancellationToken)
                    ?? throw DomainException.NotFound($"Không tìm thấy cầu nâng '{request.ServiceBayId.Value}'.");
            }

            ro.FailQc(inspectorId, request.QcNote ?? string.Empty, request.ReworkLaborLineItemIds, reworkBay);
        }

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
                reworkBay?.Name,
                request.Passed ? "QC_PASSED" : "QC_FAILED",
                now),
            cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}

// 10. Cancel RO (Auto-releases ReservedQty + writes ReleaseReserve to StockLedger if Approved; hard-blocks InProgress/QC/Completed/Paid)
public sealed record CancelRepairOrderCommand(
    Guid RepairOrderId,
    string CancelReason) : IRequest<object>;

public sealed class CancelRepairOrderCommandValidator : AbstractValidator<CancelRepairOrderCommand>
{
    public CancelRepairOrderCommandValidator()
    {
        RuleFor(x => x.RepairOrderId).NotEmpty();
        RuleFor(x => x.CancelReason).NotEmpty().MinimumLength(5).MaximumLength(500);
    }
}

public sealed class CancelRepairOrderCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<CancelRepairOrderCommand, object>
{
    public async Task<object> Handle(CancelRepairOrderCommand request, CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người thực hiện hủy RO.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.Id == request.RepairOrderId, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lệnh sửa chữa '{request.RepairOrderId}'.");

        var oldStatus = ro.Status;
        var releases = ro.Cancel(request.CancelReason, now);

        if (releases.Count > 0)
        {
            var partIds = releases.Select(r => r.PartId).Distinct().OrderBy(id => id).ToList();
            var parts = await db.Parts
                .Where(p => partIds.Contains(p.Id))
                .OrderBy(p => p.Id)
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            foreach (var release in releases.OrderBy(r => r.PartId))
            {
                if (!parts.TryGetValue(release.PartId, out var part))
                    throw DomainException.NotFound($"Không tìm thấy phụ tùng '{release.PartId}'.");

                part.ReleaseReservation(release.ReleasedQty);

                db.StockLedgers.Add(StockLedger.Create(
                    part.Id,
                    StockMovementType.ReleaseReserve,
                    StockReferenceType.RepairOrder,
                    ro.Id,
                    ro.RoNumber,
                    release.RoLineItemId,
                    0m,
                    -release.ReleasedQty,
                    part.OnHandQty,
                    part.ReservedQty,
                    part.WeightedAvgCost,
                    actorId,
                    $"Giải phóng giữ chỗ do hủy {ro.RoNumber}: {request.CancelReason.Trim()}",
                    now));
            }
        }

        db.AuditLogs.Add(AuditLog.Create(
            actorId,
            currentUser.FullName ?? currentUser.Username ?? "ServiceAdvisor",
            currentUser.Role ?? "ServiceAdvisor",
            currentUser.IpAddress,
            "RO_CANCELLED",
            nameof(RepairOrder),
            ro.Id.ToString(),
            JsonSerializer.Serialize(new { Status = oldStatus.ToString() }),
            JsonSerializer.Serialize(new { Status = ro.Status.ToString(), ReleasedPartsCount = releases.Count }),
            request.CancelReason.Trim(),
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
                null,
                "RO_CANCELLED",
                now),
            cancellationToken);

        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db, objectStorage, ro.Id, currentUser.RoleEnum, currentUser.UserId, cancellationToken);
    }
}
