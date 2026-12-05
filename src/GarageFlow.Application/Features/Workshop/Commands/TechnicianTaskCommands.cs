using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Workshop.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Workshop.Commands;

public sealed record StartTechnicianTaskCommand(Guid LineItemId) : IRequest<TechnicianTaskActionResultDto>;

public sealed record CompleteTechnicianTaskCommand(Guid LineItemId) : IRequest<TechnicianTaskActionResultDto>;

public sealed class StartTechnicianTaskCommandValidator : AbstractValidator<StartTechnicianTaskCommand>
{
    public StartTechnicianTaskCommandValidator()
    {
        RuleFor(x => x.LineItemId).NotEmpty();
    }
}

public sealed class CompleteTechnicianTaskCommandValidator : AbstractValidator<CompleteTechnicianTaskCommand>
{
    public CompleteTechnicianTaskCommandValidator()
    {
        RuleFor(x => x.LineItemId).NotEmpty();
    }
}

internal static class TechnicianTaskCommandExecutor
{
    public static async Task<TechnicianTaskActionResultDto> ExecuteAsync(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IWorkshopNotifier notifier,
        TimeProvider timeProvider,
        Guid lineItemId,
        bool isStart,
        CancellationToken cancellationToken)
    {
        Guid actorId = currentUser.UserId
            ?? throw DomainException.Unauthorized("Không xác định được người thực hiện thao tác kỹ thuật.");

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var ro = await db.RepairOrders
            .Include(r => r.Vehicle)
            .Include(r => r.ServiceBay)
            .Include(r => r.QuoteRevisions)
            .Include(r => r.LineItems)
            .FirstOrDefaultAsync(r => r.LineItems.Any(li => li.Id == lineItemId), cancellationToken)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục công việc '{lineItemId}'.");

        var line = ro.LineItems.First(li => li.Id == lineItemId);

        if (currentUser.RoleEnum != UserRole.Admin && line.TechnicianId != actorId)
        {
            throw DomainException.Forbidden("Chỉ kỹ thuật viên được phân công hạng mục này hoặc Admin mới được thao tác.");
        }

        if (isStart)
        {
            ro.StartLaborTask(line.Id, now);
        }
        else
        {
            ro.CompleteLaborTask(line.Id, now);
        }

        string? techName = null;
        if (line.TechnicianId.HasValue)
        {
            techName = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == line.TechnicianId.Value)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        string displayPlate = ro.Vehicle?.DisplayPlate ?? string.Empty;

        // AI-RULE-07: Post-commit SignalR dispatch
        await notifier.NotifyTechnicianTaskChangedAsync(
            new TechnicianTaskChangedEvent(
                ro.Id,
                ro.RoNumber,
                displayPlate,
                line.Id,
                line.ItemName,
                line.TechnicianId,
                techName,
                line.LaborTaskStatus,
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
                isStart ? "TASK_STARTED" : "TASK_COMPLETED",
                now),
            cancellationToken);

        return new TechnicianTaskActionResultDto(
            line.Id,
            ro.Id,
            ro.RoNumber,
            line.ItemCode,
            line.ItemName,
            line.LaborTaskStatus,
            line.StartedAt,
            line.CompletedAt,
            ro.KanbanStage);
    }
}

public sealed class StartTechnicianTaskCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<StartTechnicianTaskCommand, TechnicianTaskActionResultDto>
{
    public Task<TechnicianTaskActionResultDto> Handle(StartTechnicianTaskCommand request, CancellationToken cancellationToken)
        => TechnicianTaskCommandExecutor.ExecuteAsync(
            db, currentUser, notifier, timeProvider, request.LineItemId, isStart: true, cancellationToken);
}

public sealed class CompleteTechnicianTaskCommandHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IWorkshopNotifier notifier,
    TimeProvider timeProvider)
    : IRequestHandler<CompleteTechnicianTaskCommand, TechnicianTaskActionResultDto>
{
    public Task<TechnicianTaskActionResultDto> Handle(CompleteTechnicianTaskCommand request, CancellationToken cancellationToken)
        => TechnicianTaskCommandExecutor.ExecuteAsync(
            db, currentUser, notifier, timeProvider, request.LineItemId, isStart: false, cancellationToken);
}
