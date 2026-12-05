using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Features.Vehicles.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Vehicles.Queries;

public sealed record GetVehiclesQuery(
    Guid? CustomerId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<VehicleDto>>;

public sealed class GetVehiclesQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetVehiclesQuery, PagedResult<VehicleDto>>
{
    public async Task<PagedResult<VehicleDto>> Handle(GetVehiclesQuery request, CancellationToken cancellationToken)
    {
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.Vehicles
            .AsNoTracking()
            .Include(v => v.Customer)
            .AsQueryable();

        if (request.CustomerId.HasValue)
        {
            query = query.Where(v => v.CustomerId == request.CustomerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim().ToLowerInvariant();
            string strippedTerm = new string(request.Search.Trim().Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

            query = query.Where(v =>
                (!string.IsNullOrEmpty(strippedTerm) && v.LicensePlate.Contains(strippedTerm)) ||
                v.DisplayPlate.ToLower().Contains(term) ||
                (v.Vin != null && v.Vin.ToLower().Contains(term)) ||
                v.Brand.ToLower().Contains(term) ||
                v.Model.ToLower().Contains(term) ||
                (v.Customer != null && (v.Customer.FullName.ToLower().Contains(term) || v.Customer.Phone.ToLower().Contains(term))));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(v => v.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new VehicleDto(
                v.Id,
                v.CustomerId,
                v.Customer!.FullName,
                v.Customer.Phone,
                v.Customer.CustomerType,
                v.LicensePlate,
                v.DisplayPlate,
                v.Vin,
                v.Brand,
                v.Model,
                v.ModelYear,
                v.Color,
                v.EngineNumber,
                v.LatestOdo,
                v.LastServicePaidAt,
                v.NextMaintenanceDueDate,
                v.NextMaintenanceOdo,
                v.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<VehicleDto>(items, totalCount, page, pageSize);
    }
}

public sealed record GetVehicleByIdQuery(Guid Id) : IRequest<VehicleDto>;

public sealed class GetVehicleByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetVehicleByIdQuery, VehicleDto>
{
    public async Task<VehicleDto> Handle(GetVehicleByIdQuery request, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles
            .AsNoTracking()
            .Include(v => v.Customer)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (vehicle is null || vehicle.Customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy xe với mã '{request.Id}'.");
        }

        return VehicleDto.FromEntity(vehicle, vehicle.Customer);
    }
}

public sealed record LookupVehicleByPlateQuery(string Plate) : IRequest<VehicleLookupDto>;

public sealed class LookupVehicleByPlateQueryHandler(
    IApplicationDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<LookupVehicleByPlateQuery, VehicleLookupDto>
{
    public async Task<VehicleLookupDto> Handle(LookupVehicleByPlateQuery request, CancellationToken cancellationToken)
    {
        string normalizedPlate = LicensePlateNormalizer.Normalize(request.Plate);

        var vehicle = await db.Vehicles
            .AsNoTracking()
            .Include(v => v.Customer)
            .FirstOrDefaultAsync(v => v.LicensePlate == normalizedPlate, cancellationToken);

        if (vehicle is null || vehicle.Customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy xe có biển số '{request.Plate}'.");
        }

        var odoHistories = await db.VehicleOdoHistories
            .AsNoTracking()
            .Where(h => h.VehicleId == vehicle.Id)
            .OrderByDescending(h => h.RecordedAt)
            .Select(h => new OdoHistoryItemDto(
                h.Id,
                h.RepairOrderId,
                h.RepairOrder!.RoNumber,
                h.OdoReading,
                h.IsMeterResetOverride,
                h.RecordedAt))
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var rawParts = await db.RoLineItems
            .AsNoTracking()
            .Where(li =>
                li.RepairOrder!.VehicleId == vehicle.Id &&
                li.ApprovalStatus == ApprovalStatus.Approved &&
                (li.LineItemType == LineItemType.StockPart || li.LineItemType == LineItemType.BuyInPart) &&
                (li.RepairOrder.Status == RepairOrderStatus.Completed || li.RepairOrder.Status == RepairOrderStatus.Paid))
            .OrderByDescending(li => li.RepairOrder!.CompletedAt ?? li.RepairOrder.ReceivedAt)
            .Select(li => new
            {
                li.Id,
                li.RepairOrderId,
                li.RepairOrder!.RoNumber,
                li.LineItemType,
                li.ItemCode,
                li.ItemName,
                li.Quantity,
                li.Unit,
                li.RepairOrder.IntakeOdo,
                li.RepairOrder.CompletedAt,
                li.WarrantyMonths,
                li.WarrantyKm,
                li.WarrantyExpiresAt
            })
            .ToListAsync(cancellationToken);

        var servicePartHistories = rawParts.Select(item =>
        {
            bool byDate = item.WarrantyExpiresAt.HasValue && today <= item.WarrantyExpiresAt.Value;
            bool byKm = item.WarrantyKm > 0 && vehicle.LatestOdo <= item.IntakeOdo + item.WarrantyKm;
            bool isUnderWarranty = (item.WarrantyMonths > 0 || item.WarrantyKm > 0) && (byDate || byKm);

            return new VehicleWarrantyItemDto(
                item.Id,
                item.RepairOrderId,
                item.RoNumber,
                item.LineItemType,
                item.ItemCode,
                item.ItemName,
                item.Quantity,
                item.Unit,
                item.IntakeOdo,
                item.CompletedAt,
                item.WarrantyMonths,
                item.WarrantyKm,
                item.WarrantyExpiresAt,
                isUnderWarranty);
        }).ToList();

        int activeWarrantyCount = servicePartHistories.Count(x => x.IsUnderWarranty);

        var owner = new VehicleOwnerSummaryDto(
            vehicle.Customer.Id,
            vehicle.Customer.Code,
            vehicle.Customer.CustomerType,
            vehicle.Customer.FullName,
            vehicle.Customer.Phone,
            vehicle.Customer.Email,
            vehicle.Customer.Address,
            vehicle.Customer.TaxCode,
            vehicle.Customer.CreditLimit,
            vehicle.Customer.CurrentReceivableBalance);

        return new VehicleLookupDto(
            vehicle.Id,
            vehicle.LicensePlate,
            vehicle.DisplayPlate,
            vehicle.Vin,
            vehicle.Brand,
            vehicle.Model,
            vehicle.ModelYear,
            vehicle.Color,
            vehicle.EngineNumber,
            vehicle.LatestOdo,
            vehicle.LastServicePaidAt,
            vehicle.NextMaintenanceDueDate,
            vehicle.NextMaintenanceOdo,
            owner,
            odoHistories,
            servicePartHistories,
            activeWarrantyCount > 0,
            activeWarrantyCount);
    }
}
