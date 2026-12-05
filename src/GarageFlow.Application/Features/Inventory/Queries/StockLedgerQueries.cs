using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Inventory.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Inventory.Queries;

public sealed record GetPartStockLedgerQuery(
    Guid PartId,
    StockMovementType? MovementType = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<StockLedgerDto>>;

public sealed class GetPartStockLedgerQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetPartStockLedgerQuery, PagedResult<StockLedgerDto>>
{
    public async Task<PagedResult<StockLedgerDto>> Handle(GetPartStockLedgerQuery request, CancellationToken cancellationToken)
    {
        bool partExists = await db.Parts.AsNoTracking().AnyAsync(p => p.Id == request.PartId, cancellationToken);
        if (!partExists)
        {
            throw DomainException.NotFound($"Không tìm thấy phụ tùng '{request.PartId}'.");
        }

        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.StockLedgers
            .AsNoTracking()
            .Where(l => l.PartId == request.PartId);

        if (request.MovementType.HasValue)
        {
            query = query.Where(l => l.MovementType == request.MovementType.Value);
        }

        if (request.FromDate.HasValue)
        {
            query = query.Where(l => l.CreatedAt >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            query = query.Where(l => l.CreatedAt <= request.ToDate.Value);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var ledgers = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var userIds = ledgers
            .Where(l => l.PerformedByUserId.HasValue)
            .Select(l => l.PerformedByUserId!.Value)
            .Distinct()
            .ToList();

        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var items = ledgers.Select(l => new StockLedgerDto(
            l.Id,
            l.PartId,
            l.MovementType,
            l.ReferenceType,
            l.ReferenceId,
            l.ReferenceCode,
            l.RoLineItemId,
            l.OnHandDelta,
            l.ReservedDelta,
            l.OnHandBalanceAfter,
            l.ReservedBalanceAfter,
            l.UnitCost,
            l.PerformedByUserId,
            l.PerformedByUserId.HasValue && userNames.TryGetValue(l.PerformedByUserId.Value, out string? name) ? name : null,
            l.Notes,
            l.CreatedAt)).ToList();

        return new PagedResult<StockLedgerDto>(items, totalCount, page, pageSize);
    }
}
