using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.RepairOrders.Queries;

public sealed record GetRepairOrdersQuery(
    RepairOrderStatus? Status = null,
    KanbanStage? KanbanStage = null,
    string? Plate = null,
    Guid? CustomerId = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<object>>;

public sealed class GetRepairOrdersQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetRepairOrdersQuery, PagedResult<object>>
{
    public async Task<PagedResult<object>> Handle(GetRepairOrdersQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.RepairOrders
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Include(r => r.ServiceBay)
            .Include(r => r.LineItems)
            .AsQueryable();

        if (currentUser.RoleEnum == UserRole.Technician)
        {
            Guid techId = currentUser.UserId
                ?? throw DomainException.Unauthorized("Không xác định được kỹ thuật viên.");
            query = query.Where(r => r.LineItems.Any(li => li.TechnicianId == techId));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        if (request.KanbanStage.HasValue)
        {
            query = query.Where(r => r.KanbanStage == request.KanbanStage.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Plate))
        {
            string stripped = new string(request.Plate.Trim().Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            string rawLower = request.Plate.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.RoNumber.ToLower().Contains(rawLower) ||
                (r.Vehicle != null && (
                    (!string.IsNullOrEmpty(stripped) && r.Vehicle.LicensePlate.Contains(stripped)) ||
                    r.Vehicle.DisplayPlate.ToLower().Contains(rawLower))));
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(r => r.CustomerId == request.CustomerId.Value);
        }

        if (request.FromDate.HasValue)
        {
            query = query.Where(r => r.ReceivedAt >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            query = query.Where(r => r.ReceivedAt <= request.ToDate.Value);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var orders = await query
            .OrderByDescending(r => r.ReceivedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var role = currentUser.RoleEnum;
        var items = orders.Select(ro => RepairOrderDtoMapper.MapListItemForRole(ro, role, currentUser.UserId)).ToList();

        return new PagedResult<object>(items, totalCount, page, pageSize);
    }
}

public sealed record GetRepairOrderByIdQuery(Guid Id) : IRequest<object>;

public sealed class GetRepairOrderByIdQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IObjectStorageService objectStorage)
    : IRequestHandler<GetRepairOrderByIdQuery, object>
{
    public async Task<object> Handle(GetRepairOrderByIdQuery request, CancellationToken cancellationToken)
    {
        return await RepairOrderDtoMapper.LoadDetailForRoleAsync(
            db,
            objectStorage,
            request.Id,
            currentUser.RoleEnum,
            currentUser.UserId,
            cancellationToken);
    }
}
