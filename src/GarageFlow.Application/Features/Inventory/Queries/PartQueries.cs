using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Inventory.Dtos;
using GarageFlow.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Inventory.Queries;

public sealed record GetPartsQuery(
    string? Search = null,
    string? Category = null,
    bool? LowStockOnly = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<object>>;

public sealed class GetPartsQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPartsQuery, PagedResult<object>>
{
    public async Task<PagedResult<object>> Handle(GetPartsQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.Parts.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Sku.ToLower().Contains(term) ||
                (p.OemCode != null && p.OemCode.ToLower().Contains(term)) ||
                p.Name.ToLower().Contains(term) ||
                p.Category.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            string category = request.Category.Trim();
            query = query.Where(p => p.Category == category);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(p => p.IsActive == request.IsActive.Value);
        }

        if (request.LowStockOnly == true)
        {
            query = query.Where(p => p.IsActive && p.OnHandQty <= p.MinStock);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var parts = await query
            .OrderBy(p => p.Sku)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var role = currentUser.RoleEnum;
        var items = parts.Select(p => PartDtoMapper.MapForRole(p, role)).ToList();

        return new PagedResult<object>(items, totalCount, page, pageSize);
    }
}

public sealed record GetPartByIdQuery(Guid Id) : IRequest<object>;

public sealed class GetPartByIdQueryHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
    : IRequestHandler<GetPartByIdQuery, object>
{
    public async Task<object> Handle(GetPartByIdQuery request, CancellationToken cancellationToken)
    {
        var part = await db.Parts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (part is null)
        {
            throw DomainException.NotFound($"Không tìm thấy phụ tùng '{request.Id}'.");
        }

        return PartDtoMapper.MapForRole(part, currentUser.RoleEnum);
    }
}
