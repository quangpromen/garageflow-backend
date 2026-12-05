using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Workshop.Dtos;

public sealed record ServiceBayDto(
    Guid Id,
    string Code,
    string Name,
    BayType BayType,
    BayStatus Status,
    Guid? CurrentRepairOrderId,
    int SortOrder)
{
    public static ServiceBayDto FromEntity(ServiceBay bay) => new(
        bay.Id,
        bay.Code,
        bay.Name,
        bay.BayType,
        bay.Status,
        bay.CurrentRepairOrderId,
        bay.SortOrder);
}
