using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Vehicles.Dtos;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Vehicles.Commands;

public sealed record CreateVehicleCommand(
    Guid CustomerId,
    string DisplayPlate,
    string Brand,
    string Model,
    int LatestOdo,
    string? Vin,
    int? ModelYear,
    string? Color,
    string? EngineNumber) : IRequest<VehicleDto>;

public sealed class CreateVehicleCommandValidator : AbstractValidator<CreateVehicleCommand>
{
    public CreateVehicleCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.DisplayPlate).NotEmpty().MaximumLength(25);
        RuleFor(x => x.Brand).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Model).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LatestOdo).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Vin).MaximumLength(30);
        RuleFor(x => x.ModelYear).InclusiveBetween(1950, 2100).When(x => x.ModelYear.HasValue);
        RuleFor(x => x.Color).MaximumLength(40);
        RuleFor(x => x.EngineNumber).MaximumLength(50);
    }
}

public sealed class CreateVehicleCommandHandler(
    IApplicationDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<CreateVehicleCommand, VehicleDto>
{
    public async Task<VehicleDto> Handle(CreateVehicleCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);
        if (customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy khách hàng '{request.CustomerId}'.");
        }

        string normalizedPlate = LicensePlateNormalizer.Normalize(request.DisplayPlate);
        if (await db.Vehicles.AnyAsync(v => v.LicensePlate == normalizedPlate, cancellationToken))
        {
            throw DomainException.Conflict(
                ErrorCodes.DuplicateLicensePlate,
                $"Biển số '{request.DisplayPlate}' (chuẩn hóa: {normalizedPlate}) đã tồn tại trong hệ thống.");
        }

        string? normalizedVin = string.IsNullOrWhiteSpace(request.Vin) ? null : request.Vin.Trim().ToUpperInvariant();
        if (normalizedVin is not null && await db.Vehicles.AnyAsync(v => v.Vin == normalizedVin, cancellationToken))
        {
            throw DomainException.Conflict(ErrorCodes.DuplicateVin, $"Số khung (VIN) '{normalizedVin}' đã tồn tại trong hệ thống.");
        }

        var vehicle = Vehicle.Create(
            request.CustomerId,
            request.DisplayPlate,
            request.Brand,
            request.Model,
            request.LatestOdo,
            normalizedVin,
            request.ModelYear,
            request.Color,
            request.EngineNumber,
            timeProvider.GetUtcNow());

        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync(cancellationToken);

        return VehicleDto.FromEntity(vehicle, customer);
    }
}

public sealed record UpdateVehicleCommand(
    Guid Id,
    Guid CustomerId,
    string DisplayPlate,
    string Brand,
    string Model,
    int LatestOdo,
    string? Vin,
    int? ModelYear,
    string? Color,
    string? EngineNumber) : IRequest<VehicleDto>;

public sealed class UpdateVehicleCommandValidator : AbstractValidator<UpdateVehicleCommand>
{
    public UpdateVehicleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.DisplayPlate).NotEmpty().MaximumLength(25);
        RuleFor(x => x.Brand).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Model).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LatestOdo).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Vin).MaximumLength(30);
        RuleFor(x => x.ModelYear).InclusiveBetween(1950, 2100).When(x => x.ModelYear.HasValue);
        RuleFor(x => x.Color).MaximumLength(40);
        RuleFor(x => x.EngineNumber).MaximumLength(50);
    }
}

public sealed class UpdateVehicleCommandHandler(IApplicationDbContext db)
    : IRequestHandler<UpdateVehicleCommand, VehicleDto>
{
    public async Task<VehicleDto> Handle(UpdateVehicleCommand request, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);
        if (vehicle is null)
        {
            throw DomainException.NotFound($"Không tìm thấy xe với mã '{request.Id}'.");
        }

        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);
        if (customer is null)
        {
            throw DomainException.NotFound($"Không tìm thấy khách hàng '{request.CustomerId}'.");
        }

        string normalizedPlate = LicensePlateNormalizer.Normalize(request.DisplayPlate);
        if (await db.Vehicles.AnyAsync(v => v.Id != request.Id && v.LicensePlate == normalizedPlate, cancellationToken))
        {
            throw DomainException.Conflict(
                ErrorCodes.DuplicateLicensePlate,
                $"Biển số '{request.DisplayPlate}' (chuẩn hóa: {normalizedPlate}) đã tồn tại.");
        }

        string? normalizedVin = string.IsNullOrWhiteSpace(request.Vin) ? null : request.Vin.Trim().ToUpperInvariant();
        if (normalizedVin is not null && await db.Vehicles.AnyAsync(v => v.Id != request.Id && v.Vin == normalizedVin, cancellationToken))
        {
            throw DomainException.Conflict(ErrorCodes.DuplicateVin, $"Số khung (VIN) '{normalizedVin}' đã tồn tại.");
        }

        vehicle.Update(
            request.CustomerId,
            request.DisplayPlate,
            request.Brand,
            request.Model,
            request.LatestOdo,
            normalizedVin,
            request.ModelYear,
            request.Color,
            request.EngineNumber);

        await db.SaveChangesAsync(cancellationToken);

        return VehicleDto.FromEntity(vehicle, customer);
    }
}

public sealed record DeleteVehicleCommand(Guid Id) : IRequest;

public sealed class DeleteVehicleCommandHandler(IApplicationDbContext db)
    : IRequestHandler<DeleteVehicleCommand>
{
    public async Task Handle(DeleteVehicleCommand request, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);
        if (vehicle is null)
        {
            throw DomainException.NotFound($"Không tìm thấy xe với mã '{request.Id}'.");
        }

        bool hasOrders = await db.RepairOrders.AnyAsync(r => r.VehicleId == request.Id, cancellationToken);
        if (hasOrders)
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể xóa hồ sơ xe đã có lịch sử lệnh sửa chữa.");
        }

        db.Vehicles.Remove(vehicle);
        await db.SaveChangesAsync(cancellationToken);
    }
}
