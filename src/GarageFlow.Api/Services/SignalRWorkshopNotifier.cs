using GarageFlow.Api.Hubs;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Enums;
using Microsoft.AspNetCore.SignalR;

namespace GarageFlow.Api.Services;

public sealed class SignalRWorkshopNotifier(IHubContext<WorkshopHub> hubContext) : IWorkshopNotifier
{
    private static readonly string[] OperationsRoleGroups =
    [
        WorkshopHub.RoleGroup(nameof(UserRole.Admin)),
        WorkshopHub.RoleGroup(nameof(UserRole.ServiceAdvisor)),
        WorkshopHub.RoleGroup(nameof(UserRole.WarehouseKeeper))
    ];

    private static readonly string[] FrontDeskRoleGroups =
    [
        WorkshopHub.RoleGroup(nameof(UserRole.Admin)),
        WorkshopHub.RoleGroup(nameof(UserRole.ServiceAdvisor))
    ];

    public Task NotifyQuoteApprovedByCustomerAsync(
        QuoteApprovedByCustomerEvent payload,
        CancellationToken cancellationToken = default)
    {
        return hubContext.Clients
            .Groups(OperationsRoleGroups)
            .SendAsync("QuoteApprovedByCustomer", payload, cancellationToken);
    }

    public Task NotifyPartShortageDetectedAsync(
        PartShortageDetectedEvent payload,
        CancellationToken cancellationToken = default)
    {
        return hubContext.Clients
            .Groups(OperationsRoleGroups)
            .SendAsync("PartShortageDetected", payload, cancellationToken);
    }

    public Task NotifyKanbanUpdatedAsync(
        KanbanUpdatedEvent payload,
        CancellationToken cancellationToken = default)
    {
        return hubContext.Clients
            .Groups(OperationsRoleGroups)
            .SendAsync("KanbanUpdated", payload, cancellationToken);
    }

    public Task NotifyPartsReadyForBayAsync(
        PartsReadyForBayEvent payload,
        IReadOnlyCollection<Guid> assignedTechnicianIds,
        CancellationToken cancellationToken = default)
    {
        var groups = new List<string> { WorkshopHub.RoleGroup(nameof(UserRole.ServiceAdvisor)) };
        foreach (Guid techId in assignedTechnicianIds.Where(id => id != Guid.Empty).Distinct())
        {
            groups.Add(WorkshopHub.UserGroup(techId));
        }

        return hubContext.Clients
            .Groups(groups)
            .SendAsync("PartsReadyForBay", payload, cancellationToken);
    }

    public Task NotifyTechnicianTaskChangedAsync(
        TechnicianTaskChangedEvent payload,
        CancellationToken cancellationToken = default)
    {
        return hubContext.Clients
            .Groups(FrontDeskRoleGroups)
            .SendAsync("TechnicianTaskChanged", payload, cancellationToken);
    }
}
