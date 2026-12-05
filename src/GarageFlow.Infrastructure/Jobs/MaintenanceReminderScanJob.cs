using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GarageFlow.Infrastructure.Jobs;

/// <summary>
/// SRS 7.1 #2: Quét các xe có RO gần nhất ở trạng thái Paid đã đủ >= 180 ngày hoặc chạm NextMaintenanceDueDate
/// mà chưa phát sinh RO mới và chưa có bản ghi nhắc cho RO đó -> tạo MaintenanceReminder (Pending).
/// </summary>
public sealed class MaintenanceReminderScanJob(
    IApplicationDbContext db,
    TimeProvider timeProvider,
    ILogger<MaintenanceReminderScanJob> logger)
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var cutoff180 = now.AddDays(-180);

        var vehicles = await db.Vehicles
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (vehicles.Count == 0)
        {
            return 0;
        }

        var activeHistoryOrders = await db.RepairOrders
            .AsNoTracking()
            .Where(r => r.Status != RepairOrderStatus.Cancelled && r.Status != RepairOrderStatus.Expired)
            .Select(r => new
            {
                r.Id,
                r.VehicleId,
                r.CustomerId,
                r.Status,
                r.ReceivedAt,
                r.PaidAt
            })
            .ToListAsync(cancellationToken);

        var latestRoByVehicle = activeHistoryOrders
            .GroupBy(r => r.VehicleId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.ReceivedAt).First());

        var existingKeys = await db.MaintenanceReminders
            .AsNoTracking()
            .Select(m => new { m.VehicleId, m.LastRepairOrderId })
            .ToListAsync(cancellationToken);

        var existingSet = existingKeys
            .Select(k => (k.VehicleId, k.LastRepairOrderId))
            .ToHashSet();

        var newReminders = new List<MaintenanceReminder>();

        foreach (var vehicle in vehicles)
        {
            if (!latestRoByVehicle.TryGetValue(vehicle.Id, out var latestRo))
            {
                continue;
            }

            if (latestRo.Status != RepairOrderStatus.Paid || !latestRo.PaidAt.HasValue)
            {
                continue;
            }

            if (existingSet.Contains((vehicle.Id, latestRo.Id)))
            {
                continue;
            }

            bool sixMonthDue = latestRo.PaidAt.Value <= cutoff180 ||
                               (vehicle.NextMaintenanceDueDate.HasValue && vehicle.NextMaintenanceDueDate.Value <= today);
            bool mileageDue = vehicle.NextMaintenanceOdo.HasValue && vehicle.LatestOdo >= vehicle.NextMaintenanceOdo.Value;

            if (!sixMonthDue && !mileageDue)
            {
                continue;
            }

            var triggerReason = sixMonthDue
                ? ReminderTriggerReason.SixMonthCycle
                : ReminderTriggerReason.MileageDue;

            var dueDate = vehicle.NextMaintenanceDueDate
                ?? DateOnly.FromDateTime(latestRo.PaidAt.Value.AddDays(180).UtcDateTime);

            newReminders.Add(MaintenanceReminder.Create(
                vehicle.Id,
                latestRo.CustomerId,
                latestRo.Id,
                triggerReason,
                dueDate,
                now));
        }

        if (newReminders.Count == 0)
        {
            return 0;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.MaintenanceReminders.AddRange(newReminders);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("MaintenanceReminderScanJob created {Count} maintenance reminder(s).", newReminders.Count);
        return newReminders.Count;
    }
}
