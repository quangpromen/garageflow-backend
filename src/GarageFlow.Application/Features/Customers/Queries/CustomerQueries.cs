using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Customers.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Customers.Queries;

public sealed record GetCustomersQuery(
    CustomerType? Type = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<CustomerDto>>;

public sealed class GetCustomersQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetCustomersQuery, PagedResult<CustomerDto>>
{
    public async Task<PagedResult<CustomerDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.Customers.AsNoTracking();

        if (request.Type.HasValue)
        {
            query = query.Where(c => c.CustomerType == request.Type.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(c =>
                c.FullName.ToLower().Contains(term) ||
                c.Phone.ToLower().Contains(term) ||
                c.Code.ToLower().Contains(term) ||
                (c.TaxCode != null && c.TaxCode.ToLower().Contains(term)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CustomerDto(
                c.Id,
                c.Code,
                c.CustomerType,
                c.FullName,
                c.Phone,
                c.Email,
                c.Address,
                c.TaxCode,
                c.CreditLimit,
                c.PaymentTermDays,
                c.CurrentReceivableBalance,
                c.CreditLimit > c.CurrentReceivableBalance ? c.CreditLimit - c.CurrentReceivableBalance : 0m,
                c.Notes,
                c.CreatedAt,
                c.Vehicles.Count))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerDto>(items, totalCount, page, pageSize);
    }
}

public sealed record GetCustomerByIdQuery(Guid Id) : IRequest<CustomerDetailDto>;

public sealed class GetCustomerByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetCustomerByIdQuery, CustomerDetailDto>
{
    public async Task<CustomerDetailDto> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .Include(c => c.Vehicles)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy khách hàng với mã '{request.Id}'.");
        }

        var vehicles = customer.Vehicles
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => new CustomerVehicleSummaryDto(
                v.Id,
                v.LicensePlate,
                v.DisplayPlate,
                v.Brand,
                v.Model,
                v.ModelYear,
                v.LatestOdo,
                v.NextMaintenanceDueDate))
            .ToList();

        return new CustomerDetailDto(
            customer.Id,
            customer.Code,
            customer.CustomerType,
            customer.FullName,
            customer.Phone,
            customer.Email,
            customer.Address,
            customer.TaxCode,
            customer.CreditLimit,
            customer.PaymentTermDays,
            customer.CurrentReceivableBalance,
            Math.Max(0m, customer.CreditLimit - customer.CurrentReceivableBalance),
            customer.Notes,
            customer.CreatedAt,
            vehicles);
    }
}
