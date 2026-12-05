using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Reports.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Reports.Commands;

public sealed record UpdateMaintenanceReminderStatusCommand(
    Guid Id,
    ReminderStatus Status) : IRequest<MaintenanceReminderDto>;

public sealed class UpdateMaintenanceReminderStatusCommandValidator
    : AbstractValidator<UpdateMaintenanceReminderStatusCommand>
{
    public UpdateMaintenanceReminderStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status)
            .IsInEnum()
            .NotEqual(ReminderStatus.Pending)
            .WithMessage("Trạng thái cập nhật lịch nhắc phải là Sent, ConvertedToRO hoặc Dismissed.");
    }
}

public sealed class UpdateMaintenanceReminderStatusCommandHandler(
    IApplicationDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<UpdateMaintenanceReminderStatusCommand, MaintenanceReminderDto>
{
    public async Task<MaintenanceReminderDto> Handle(
        UpdateMaintenanceReminderStatusCommand request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var reminder = await db.MaintenanceReminders
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.LastRepairOrder)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy lịch nhắc bảo dưỡng '{request.Id}'.");

        reminder.UpdateStatus(request.Status, now);
        await db.SaveChangesAsync(cancellationToken);

        return new MaintenanceReminderDto(
            reminder.Id,
            reminder.VehicleId,
            reminder.Vehicle?.DisplayPlate ?? string.Empty,
            reminder.Vehicle is null ? string.Empty : $"{reminder.Vehicle.Brand} {reminder.Vehicle.Model}",
            reminder.CustomerId,
            reminder.Customer?.FullName ?? string.Empty,
            reminder.Customer?.Phone ?? string.Empty,
            reminder.LastRepairOrderId,
            reminder.LastRepairOrder?.RoNumber ?? string.Empty,
            reminder.LastRepairOrder?.PaidAt,
            reminder.TriggerReason,
            reminder.DueDate,
            reminder.Status,
            reminder.CreatedAt,
            reminder.SentAt);
    }
}
