using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Workshop.Dtos;
using GarageFlow.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Workshop.Queries;

public sealed record GetServiceBaysQuery : IRequest<IReadOnlyList<ServiceBayDto>>;

public sealed class GetServiceBaysQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetServiceBaysQuery, IReadOnlyList<ServiceBayDto>>
{
    public async Task<IReadOnlyList<ServiceBayDto>> Handle(GetServiceBaysQuery request, CancellationToken cancellationToken)
    {
        return await db.ServiceBays
            .AsNoTracking()
            .OrderBy(b => b.SortOrder)
            .ThenBy(b => b.Code)
            .Select(b => new ServiceBayDto(
                b.Id,
                b.Code,
                b.Name,
                b.BayType,
                b.Status,
                b.CurrentRepairOrderId,
                b.SortOrder))
            .ToListAsync(cancellationToken);
    }
}

public sealed record GetServiceBayByIdQuery(Guid Id) : IRequest<ServiceBayDto>;

public sealed class GetServiceBayByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetServiceBayByIdQuery, ServiceBayDto>
{
    public async Task<ServiceBayDto> Handle(GetServiceBayByIdQuery request, CancellationToken cancellationToken)
    {
        var bay = await db.ServiceBays
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);

        if (bay is null)
        {
            throw DomainException.NotFound($"Không tìm thấy cầu nâng '{request.Id}'.");
        }

        return ServiceBayDto.FromEntity(bay);
    }
}
