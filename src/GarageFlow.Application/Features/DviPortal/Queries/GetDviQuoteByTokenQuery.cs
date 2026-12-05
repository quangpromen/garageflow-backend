using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.DviPortal.Dtos;
using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.DviPortal.Queries;

public sealed record GetDviQuoteByTokenQuery(string Token) : IRequest<DviQuoteViewDto>;

/// <summary>
/// AI-RULE-11: Strictly 100% read-only query. Never mutates DB state or invalidates token
/// so messaging app preview crawlers (Zalo/Messenger/iMessage) cannot break customer links.
/// </summary>
public sealed class GetDviQuoteByTokenQueryHandler(
    IApplicationDbContext db,
    IObjectStorageService objectStorage,
    TimeProvider timeProvider)
    : IRequestHandler<GetDviQuoteByTokenQuery, DviQuoteViewDto>
{
    public async Task<DviQuoteViewDto> Handle(GetDviQuoteByTokenQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            throw DomainException.NotFound("Đường dẫn báo giá không hợp lệ.", ErrorCodes.DviTokenInvalid);
        }

        string tokenHash = MagicLinkTokenGenerator.ComputeSha256Hex(request.Token);

        var revision = await db.RoQuoteRevisions
            .AsNoTracking()
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.Vehicle)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.Customer)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.IntakeMedia)
            .Include(r => r.RepairOrder!)
                .ThenInclude(ro => ro.LineItems)
                    .ThenInclude(li => li.Media)
            .FirstOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken);

        if (revision?.RepairOrder is null)
        {
            throw DomainException.NotFound(
                "Đường dẫn báo giá không tồn tại hoặc đã bị thu hồi.",
                ErrorCodes.DviTokenInvalid);
        }

        var ro = revision.RepairOrder;
        var now = timeProvider.GetUtcNow();
        bool isExpired = revision.Status == QuoteRevisionStatus.Expired ||
                         (revision.ExpiresAt.HasValue && now > revision.ExpiresAt.Value);

        bool canRespond = revision.Status == QuoteRevisionStatus.Sent && !isExpired;

        var intakeMedia = ro.IntakeMedia
            .OrderBy(m => m.UploadedAt)
            .Select(m => new RoIntakeMediaDto(
                m.Id,
                m.Slot,
                m.ObjectKey,
                objectStorage.GeneratePresignedReadUrl(m.ObjectKey),
                m.ContentType,
                m.FileSizeBytes,
                m.Caption,
                m.UploadedAt))
            .ToList();

        var revisionLines = ro.LineItems
            .Where(li => li.QuoteRevisionId == revision.Id)
            .OrderBy(li => li.DviRiskLevel)
            .ThenBy(li => li.Id)
            .Select(li => new DviQuoteLineItemDto(
                li.Id,
                li.LineItemType,
                li.DviRiskLevel,
                li.IsMandatory,
                li.ApprovalStatus,
                li.FulfillmentStatus,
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
                li.WarrantyKm,
                li.Media
                    .OrderBy(m => m.UploadedAt)
                    .Select(m => new RoLineItemMediaDto(
                        m.Id,
                        m.MediaType,
                        m.ObjectKey,
                        objectStorage.GeneratePresignedReadUrl(m.ObjectKey),
                        m.ContentType,
                        m.Caption,
                        m.UploadedAt))
                    .ToList()))
            .ToList();

        var groups = new DviRiskGroupsDto(
            revisionLines.Where(l => l.DviRiskLevel == DviRiskLevel.Red).ToList(),
            revisionLines.Where(l => l.DviRiskLevel == DviRiskLevel.Yellow).ToList(),
            revisionLines.Where(l => l.DviRiskLevel == DviRiskLevel.Green).ToList());

        return new DviQuoteViewDto(
            ro.Id,
            ro.RoNumber,
            revision.Id,
            revision.RevisionNumber,
            revision.IsSupplemental,
            ro.Status,
            revision.Status,
            isExpired,
            canRespond,
            revision.SentAt,
            revision.ExpiresAt,
            revision.RespondedAt,
            ro.Vehicle?.DisplayPlate ?? string.Empty,
            ro.Vehicle?.Brand ?? string.Empty,
            ro.Vehicle?.Model ?? string.Empty,
            ro.Vehicle?.ModelYear,
            ro.Vehicle?.Color,
            ro.IntakeOdo,
            ro.FuelLevelPercent,
            ro.Customer?.FullName ?? string.Empty,
            ro.Customer?.GetMaskedPhone() ?? "****",
            ro.CustomerSymptoms,
            ro.ExteriorConditionNote,
            ro.DiagnosticSummary,
            ro.SubtotalAmount,
            ro.OrderDiscountPercent,
            ro.OrderDiscountAmount,
            ro.TotalDiscountAmount,
            ro.VatAmount,
            ro.GrandTotalAmount,
            intakeMedia,
            groups,
            revisionLines);
    }
}
