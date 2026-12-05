using System.Text.Json;
using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.DviPortal.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.DviPortal.Commands;

internal static class DviPortalPhoneHelper
{
    public static string ExtractDigits(string? input)
        => string.IsNullOrWhiteSpace(input)
            ? string.Empty
            : new string(input.Where(char.IsDigit).ToArray());

    public static bool HasExactlyFourDigits(string? input)
        => ExtractDigits(input).Length == 4;
}

public sealed record ApproveDviQuoteCommand(
    string Token,
    string PhoneLast4,
    IReadOnlyList<Guid> SelectedLineItemIds,
    string? CustomerFeedback,
    string? IdempotencyKey,
    string? ClientIp,
    string? ClientUserAgent) : IRequest<DviApproveResponseDto>;

public sealed class ApproveDviQuoteCommandValidator : AbstractValidator<ApproveDviQuoteCommand>
{
    public ApproveDviQuoteCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.PhoneLast4)
            .NotEmpty()
            .Must(DviPortalPhoneHelper.HasExactlyFourDigits)
            .WithMessage("Vui lòng nhập chính xác 4 chữ số cuối của số điện thoại chủ xe.");
        RuleFor(x => x.SelectedLineItemIds)
            .NotEmpty()
            .WithMessage("Vui lòng chọn ít nhất 1 hạng mục để xác nhận sửa chữa.");
        RuleFor(x => x.CustomerFeedback).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).MaximumLength(64);
    }
}

public sealed class ApproveDviQuoteCommandHandler(
    IApplicationDbContext db,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<ApproveDviQuoteCommand, DviApproveResponseDto>
{
    private const int MaxConcurrencyRetries = 3;

    public async Task<DviApproveResponseDto> Handle(ApproveDviQuoteCommand request, CancellationToken cancellationToken)
    {
        string tokenHash = MagicLinkTokenGenerator.ComputeSha256Hex(request.Token);
        string normalizedLast4 = DviPortalPhoneHelper.ExtractDigits(request.PhoneLast4);
        string? normalizedIdemKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();

        for (int attempt = 0; attempt <= MaxConcurrencyRetries; attempt++)
        {
            if (attempt > 0)
            {
                db.ClearChangeTracker();
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var revision = await db.RoQuoteRevisions
                .Include(r => r.RepairOrder!)
                    .ThenInclude(ro => ro.Customer)
                .Include(r => r.RepairOrder!)
                    .ThenInclude(ro => ro.Vehicle)
                .Include(r => r.RepairOrder!)
                    .ThenInclude(ro => ro.ServiceBay)
                .Include(r => r.RepairOrder!)
                    .ThenInclude(ro => ro.QuoteRevisions)
                .Include(r => r.RepairOrder!)
                    .ThenInclude(ro => ro.LineItems)
                .FirstOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken);

            if (revision?.RepairOrder is null || revision.RepairOrder.Customer is null)
            {
                throw DomainException.NotFound(
                    "Đường dẫn báo giá không tồn tại hoặc đã bị thu hồi.",
                    ErrorCodes.DviTokenInvalid);
            }

            var ro = revision.RepairOrder;
            var customer = ro.Customer;

            if (!customer.VerifyPhoneLast4(normalizedLast4))
            {
                throw DomainException.Forbidden(
                    "4 chữ số cuối số điện thoại không khớp với thông tin chủ xe.",
                    ErrorCodes.DviPhoneVerificationFailed);
            }

            // Idempotency replay guard: safe retry on flaky mobile 4G networks without double-reserving stock
            if (revision.Status == QuoteRevisionStatus.Approved)
            {
                if (normalizedIdemKey is not null &&
                    string.Equals(revision.IdempotencyKey, normalizedIdemKey, StringComparison.Ordinal))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return BuildResponse(ro, revision, isIdempotentReplay: true);
                }

                throw DomainException.BusinessRule(
                    ErrorCodes.RoInvalidStateTransition,
                    "Báo giá này đã được xác nhận trước đó.");
            }

            var now = timeProvider.GetUtcNow();
            var selectedSet = request.SelectedLineItemIds.ToHashSet();

            var stockPartIds = ro.LineItems
                .Where(li => li.QuoteRevisionId == revision.Id &&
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

            var shortages = new List<ShortagePartPayload>();

            ro.ApproveQuoteRevision(
                revision.Id,
                request.SelectedLineItemIds,
                line =>
                {
                    if (!line.PartId.HasValue || !parts.TryGetValue(line.PartId.Value, out var part))
                        throw DomainException.NotFound($"Không tìm thấy phụ tùng '{line.PartId}'.");

                    // AI-RULE-11: Graceful Shortage Fallback — reserve remaining AvailableQty if any, mark Shortage, still approve RO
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
                            null, // Customer action via DVI Portal
                            $"Giữ chỗ kho tự động khi khách duyệt DVI v{revision.RevisionNumber}",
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
                normalizedLast4,
                request.ClientIp,
                request.ClientUserAgent,
                request.CustomerFeedback,
                normalizedIdemKey);

            var revisionLines = ro.LineItems.Where(li => li.QuoteRevisionId == revision.Id).ToList();
            var approvedIds = revisionLines.Where(li => li.ApprovalStatus == ApprovalStatus.Approved).Select(li => li.Id).ToList();
            var declinedIds = revisionLines.Where(li => li.ApprovalStatus == ApprovalStatus.Declined).Select(li => li.Id).ToList();
            var shortageIds = revisionLines.Where(li => li.FulfillmentStatus == FulfillmentStatus.Shortage).Select(li => li.Id).ToList();

            db.AuditLogs.Add(AuditLog.Create(
                null,
                customer.FullName,
                "Customer",
                request.ClientIp,
                "DVI_APPROVED",
                nameof(RepairOrder),
                ro.Id.ToString(),
                JsonSerializer.Serialize(new
                {
                    RevisionId = revision.Id,
                    revision.RevisionNumber,
                    Status = QuoteRevisionStatus.Sent.ToString()
                }),
                JsonSerializer.Serialize(new
                {
                    RoStatus = ro.Status.ToString(),
                    KanbanStage = ro.KanbanStage.ToString(),
                    VerifiedPhoneLast4 = normalizedLast4,
                    ClientUserAgent = request.ClientUserAgent,
                    IdempotencyKey = normalizedIdemKey,
                    ApprovedLineItemIds = approvedIds,
                    DeclinedLineItemIds = declinedIds,
                    ShortageLineItemIds = shortageIds,
                    ro.GrandTotalAmount
                }),
                string.IsNullOrWhiteSpace(request.CustomerFeedback) ? "Khách hàng xác nhận duyệt báo giá qua DVI Portal" : request.CustomerFeedback.Trim(),
                now));

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyRetries)
            {
                await transaction.RollbackAsync(cancellationToken);
                await Task.Delay(Random.Shared.Next(15, 50), cancellationToken);
                continue;
            }

            // AI-RULE-07: Dispatch SignalR events strictly AFTER transaction.CommitAsync() succeeds
            string displayPlate = ro.Vehicle?.DisplayPlate ?? string.Empty;

            await notifier.NotifyQuoteApprovedByCustomerAsync(
                new QuoteApprovedByCustomerEvent(
                    ro.Id,
                    ro.RoNumber,
                    displayPlate,
                    revision.RevisionNumber,
                    revision.IsSupplemental,
                    approvedIds.Count,
                    shortages.Count,
                    ro.KanbanStage,
                    now),
                cancellationToken);

            await notifier.NotifyKanbanUpdatedAsync(
                new KanbanUpdatedEvent(
                    ro.Id,
                    ro.RoNumber,
                    displayPlate,
                    ro.Status,
                    ro.KanbanStage,
                    ro.ServiceBayId,
                    ro.ServiceBay?.Name,
                    "DVI_APPROVED",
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

            return BuildResponse(ro, revision, isIdempotentReplay: false);
        }

        throw DomainException.Conflict(
            ErrorCodes.ConcurrencyConflict,
            "Hệ thống đang xử lý nhiều yêu cầu đặt phụ tùng đồng thời. Vui lòng thử lại.");
    }

    private static DviApproveResponseDto BuildResponse(
        RepairOrder ro,
        RoQuoteRevision revision,
        bool isIdempotentReplay)
    {
        var lines = ro.LineItems
            .Where(li => li.QuoteRevisionId == revision.Id)
            .OrderBy(li => li.Id)
            .Select(li => new DviApprovedLineSummaryDto(
                li.Id,
                li.ItemCode,
                li.ItemName,
                li.ApprovalStatus,
                li.FulfillmentStatus,
                li.Quantity,
                li.ReservedQty,
                li.TotalAmount))
            .ToList();

        return new DviApproveResponseDto(
            ro.Id,
            ro.RoNumber,
            revision.Id,
            revision.RevisionNumber,
            revision.IsSupplemental,
            ro.Status,
            ro.KanbanStage,
            revision.Status,
            revision.RespondedAt ?? DateTimeOffset.UtcNow,
            isIdempotentReplay,
            ro.GrandTotalAmount,
            lines.Count(l => l.ApprovalStatus == ApprovalStatus.Approved),
            lines.Count(l => l.ApprovalStatus == ApprovalStatus.Declined),
            lines.Count(l => l.FulfillmentStatus == FulfillmentStatus.Shortage),
            lines);
    }
}

public sealed record DeclineDviQuoteCommand(
    string Token,
    string PhoneLast4,
    string? Reason,
    string? IdempotencyKey,
    string? ClientIp,
    string? ClientUserAgent) : IRequest<DviDeclineResponseDto>;

public sealed class DeclineDviQuoteCommandValidator : AbstractValidator<DeclineDviQuoteCommand>
{
    public DeclineDviQuoteCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.PhoneLast4)
            .NotEmpty()
            .Must(DviPortalPhoneHelper.HasExactlyFourDigits)
            .WithMessage("Vui lòng nhập chính xác 4 chữ số cuối của số điện thoại chủ xe.");
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).MaximumLength(64);
    }
}

public sealed class DeclineDviQuoteCommandHandler(
    IApplicationDbContext db,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<DeclineDviQuoteCommand, DviDeclineResponseDto>
{
    public async Task<DviDeclineResponseDto> Handle(DeclineDviQuoteCommand request, CancellationToken cancellationToken)
    {
        string tokenHash = MagicLinkTokenGenerator.ComputeSha256Hex(request.Token);
        string normalizedLast4 = DviPortalPhoneHelper.ExtractDigits(request.PhoneLast4);
        string? normalizedIdemKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var revision = await db.RoQuoteRevisions
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.Customer)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.Vehicle)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.ServiceBay)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.QuoteRevisions)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.LineItems)
            .FirstOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken);

        if (revision?.RepairOrder is null || revision.RepairOrder.Customer is null)
        {
            throw DomainException.NotFound(
                "Đường dẫn báo giá không tồn tại hoặc đã bị thu hồi.",
                ErrorCodes.DviTokenInvalid);
        }

        var ro = revision.RepairOrder;
        var customer = ro.Customer;

        if (!customer.VerifyPhoneLast4(normalizedLast4))
        {
            throw DomainException.Forbidden(
                "4 chữ số cuối số điện thoại không khớp với thông tin chủ xe.",
                ErrorCodes.DviPhoneVerificationFailed);
        }

        if (revision.Status == QuoteRevisionStatus.Declined &&
            normalizedIdemKey is not null &&
            string.Equals(revision.IdempotencyKey, normalizedIdemKey, StringComparison.Ordinal))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new DviDeclineResponseDto(
                ro.Id,
                ro.RoNumber,
                revision.Id,
                revision.RevisionNumber,
                revision.IsSupplemental,
                ro.Status,
                ro.KanbanStage,
                revision.Status,
                revision.RespondedAt ?? timeProvider.GetUtcNow(),
                IsIdempotentReplay: true);
        }

        var now = timeProvider.GetUtcNow();
        ro.DeclineQuoteRevision(
            revision.Id,
            now,
            request.Reason,
            normalizedLast4,
            request.ClientIp,
            request.ClientUserAgent,
            normalizedIdemKey);

        db.AuditLogs.Add(AuditLog.Create(
            null,
            customer.FullName,
            "Customer",
            request.ClientIp,
            "DVI_DECLINED",
            nameof(RepairOrder),
            ro.Id.ToString(),
            JsonSerializer.Serialize(new
            {
                RevisionId = revision.Id,
                revision.RevisionNumber,
                Status = QuoteRevisionStatus.Sent.ToString()
            }),
            JsonSerializer.Serialize(new
            {
                RoStatus = ro.Status.ToString(),
                KanbanStage = ro.KanbanStage.ToString(),
                VerifiedPhoneLast4 = normalizedLast4,
                ClientUserAgent = request.ClientUserAgent,
                IdempotencyKey = normalizedIdemKey
            }),
            string.IsNullOrWhiteSpace(request.Reason) ? "Khách hàng từ chối toàn bộ báo giá qua DVI Portal" : request.Reason.Trim(),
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
                "DVI_DECLINED",
                now),
            cancellationToken);

        return new DviDeclineResponseDto(
            ro.Id,
            ro.RoNumber,
            revision.Id,
            revision.RevisionNumber,
            revision.IsSupplemental,
            ro.Status,
            ro.KanbanStage,
            revision.Status,
            revision.RespondedAt ?? now,
            IsIdempotentReplay: false);
    }
}
