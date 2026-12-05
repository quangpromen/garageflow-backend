using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Suppliers.Dtos;
using GarageFlow.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Suppliers.Queries;

public sealed record GetSuppliersQuery(
    string? Search = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<SupplierDto>>;

public sealed class GetSuppliersQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetSuppliersQuery, PagedResult<SupplierDto>>
{
    public async Task<PagedResult<SupplierDto>> Handle(GetSuppliersQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.Suppliers.AsNoTracking();

        if (request.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == request.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(s =>
                s.Name.ToLower().Contains(term) ||
                s.Code.ToLower().Contains(term) ||
                s.Phone.ToLower().Contains(term) ||
                (s.TaxCode != null && s.TaxCode.ToLower().Contains(term)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(s => s.Code)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new SupplierDto(
                s.Id,
                s.Code,
                s.Name,
                s.ContactName,
                s.Phone,
                s.TaxCode,
                s.PaymentTermDays,
                s.CurrentPayableBalance,
                s.IsActive))
            .ToListAsync(cancellationToken);

        return new PagedResult<SupplierDto>(items, totalCount, page, pageSize);
    }
}

public sealed record GetSupplierByIdQuery(Guid Id) : IRequest<SupplierDto>;

public sealed class GetSupplierByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetSupplierByIdQuery, SupplierDto>
{
    public async Task<SupplierDto> Handle(GetSupplierByIdQuery request, CancellationToken cancellationToken)
    {
        var supplier = await db.Suppliers
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (supplier is null)
        {
            throw DomainException.NotFound($"Không tìm thấy nhà cung cấp '{request.Id}'.");
        }

        return SupplierDto.FromEntity(supplier);
    }
}
