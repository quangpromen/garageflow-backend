using System.Collections.Concurrent;
using GarageFlow.Api.Hubs;
using GarageFlow.Api.Services;
using GarageFlow.Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace GarageFlow.IntegrationTests.Infrastructure;

public sealed class RecordingWorkshopNotifier(IHubContext<WorkshopHub> hubContext) : IWorkshopNotifier
{
    private readonly SignalRWorkshopNotifier _inner = new(hubContext);

    public ConcurrentQueue<QuoteApprovedByCustomerEvent> QuoteApprovedEvents { get; } = new();
    public ConcurrentQueue<PartShortageDetectedEvent> PartShortageEvents { get; } = new();
    public ConcurrentQueue<KanbanUpdatedEvent> KanbanUpdatedEvents { get; } = new();
    public ConcurrentQueue<(PartsReadyForBayEvent Payload, IReadOnlyCollection<Guid> TechnicianIds)> PartsReadyEvents { get; } = new();
    public ConcurrentQueue<TechnicianTaskChangedEvent> TechnicianTaskEvents { get; } = new();

    public void Clear()
    {
        QuoteApprovedEvents.Clear();
        PartShortageEvents.Clear();
        KanbanUpdatedEvents.Clear();
        PartsReadyEvents.Clear();
        TechnicianTaskEvents.Clear();
    }

    public async Task NotifyQuoteApprovedByCustomerAsync(
        QuoteApprovedByCustomerEvent payload,
        CancellationToken cancellationToken = default)
    {
        QuoteApprovedEvents.Enqueue(payload);
        await _inner.NotifyQuoteApprovedByCustomerAsync(payload, cancellationToken);
    }

    public async Task NotifyPartShortageDetectedAsync(
        PartShortageDetectedEvent payload,
        CancellationToken cancellationToken = default)
    {
        PartShortageEvents.Enqueue(payload);
        await _inner.NotifyPartShortageDetectedAsync(payload, cancellationToken);
    }

    public async Task NotifyKanbanUpdatedAsync(
        KanbanUpdatedEvent payload,
        CancellationToken cancellationToken = default)
    {
        KanbanUpdatedEvents.Enqueue(payload);
        await _inner.NotifyKanbanUpdatedAsync(payload, cancellationToken);
    }

    public async Task NotifyPartsReadyForBayAsync(
        PartsReadyForBayEvent payload,
        IReadOnlyCollection<Guid> assignedTechnicianIds,
        CancellationToken cancellationToken = default)
    {
        PartsReadyEvents.Enqueue((payload, assignedTechnicianIds.ToList()));
        await _inner.NotifyPartsReadyForBayAsync(payload, assignedTechnicianIds, cancellationToken);
    }

    public async Task NotifyTechnicianTaskChangedAsync(
        TechnicianTaskChangedEvent payload,
        CancellationToken cancellationToken = default)
    {
        TechnicianTaskEvents.Enqueue(payload);
        await _inner.NotifyTechnicianTaskChangedAsync(payload, cancellationToken);
    }
}
