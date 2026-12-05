using System.Text.Json;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GarageFlow.Infrastructure.Jobs;

/// <summary>
/// SRS 7.1 #1: Quét các báo giá đang Sent có ExpiresAt < TimeProvider.GetUtcNow() -> Expired.
/// </summary>
public sealed class ExpireStaleQuotesJob(
    IApplicationDbContext db,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider,
    ILogger<ExpireStaleQuotesJob> logger)
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();

        var staleRevisions = await db.RoQuoteRevisions
            .AsNoTracking()
            .Where(r => r.Status == QuoteRevisionStatus.Sent &&
                        r.ExpiresAt != null &&
                        r.ExpiresAt < now)
            .Select(r => new { r.Id, r.RepairOrderId })
            .ToListAsync(cancellationToken);

        if (staleRevisions.Count == 0)
        {
            return 0;
        }

        int expiredCount = 0;
        var groupedByRo = staleRevisions.GroupBy(x => x.RepairOrderId);

        foreach (var roGroup in groupedByRo)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var ro = await db.RepairOrders
                .Include(r => r.Vehicle)
                .Include(r => r.ServiceBay)
                .Include(r => r.QuoteRevisions)
                .Include(r => r.LineItems)
                .FirstOrDefaultAsync(r => r.Id == roGroup.Key, cancellationToken);

            if (ro is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }

            string oldRoStatus = ro.Status.ToString();
            int roExpiredCount = 0;

            foreach (var item in roGroup)
            {
                var targetRev = ro.QuoteRevisions.FirstOrDefault(r => r.Id == item.Id);
                if (targetRev is null || targetRev.Status != QuoteRevisionStatus.Sent ||
                    !targetRev.ExpiresAt.HasValue || targetRev.ExpiresAt.Value >= now)
                {
                    continue;
                }

                var expiredRev = ro.ExpireQuoteRevision(targetRev.Id, now);
                roExpiredCount++;
                expiredCount++;

                db.AuditLogs.Add(AuditLog.Create(
                    null,
                    "Hangfire Job",
                    "System",
                    null,
                    "QUOTE_EXPIRED",
                    nameof(RepairOrder),
                    ro.Id.ToString(),
                    JsonSerializer.Serialize(new
                    {
                        RevisionId = expiredRev.Id,
                        expiredRev.RevisionNumber,
                        expiredRev.IsSupplemental,
                        RoStatus = oldRoStatus
                    }),
                    JsonSerializer.Serialize(new
                    {
                        RevisionStatus = expiredRev.Status.ToString(),
                        RoStatus = ro.Status.ToString(),
                        KanbanStage = ro.KanbanStage.ToString()
                    }),
                    $"Báo giá v{expiredRev.RevisionNumber} tự động hết hạn sau 7 ngày không phản hồi",
                    now));
            }

            if (roExpiredCount == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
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
                    "QUOTE_EXPIRED",
                    now),
                cancellationToken);
        }

        logger.LogInformation("ExpireStaleQuotesJob completed: expired {Count} quote revision(s).", expiredCount);
        return expiredCount;
    }
}
