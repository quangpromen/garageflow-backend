using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Customers.Dtos;

public sealed record CustomerDto(
    Guid Id,
    string Code,
    CustomerType CustomerType,
    string FullName,
    string Phone,
    string? Email,
    string? Address,
    string? TaxCode,
    decimal CreditLimit,
    int PaymentTermDays,
    decimal CurrentReceivableBalance,
    decimal AvailableCredit,
    string? Notes,
    DateTimeOffset CreatedAt,
    int VehicleCount)
{
    public static CustomerDto FromEntity(Customer c, int vehicleCount = 0) => new(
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
        Math.Max(0m, c.CreditLimit - c.CurrentReceivableBalance),
        c.Notes,
        c.CreatedAt,
        vehicleCount);
}

public sealed record CustomerVehicleSummaryDto(
    Guid Id,
    string LicensePlate,
    string DisplayPlate,
    string Brand,
    string Model,
    int? ModelYear,
    int LatestOdo,
    DateOnly? NextMaintenanceDueDate);

public sealed record CustomerDetailDto(
    Guid Id,
    string Code,
    CustomerType CustomerType,
    string FullName,
    string Phone,
    string? Email,
    string? Address,
    string? TaxCode,
    decimal CreditLimit,
    int PaymentTermDays,
    decimal CurrentReceivableBalance,
    decimal AvailableCredit,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CustomerVehicleSummaryDto> Vehicles);
