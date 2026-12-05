using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Vehicles.Dtos;

public sealed record VehicleDto(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    CustomerType CustomerType,
    string LicensePlate,
    string DisplayPlate,
    string? Vin,
    string Brand,
    string Model,
    int? ModelYear,
    string? Color,
    string? EngineNumber,
    int LatestOdo,
    DateTimeOffset? LastServicePaidAt,
    DateOnly? NextMaintenanceDueDate,
    int? NextMaintenanceOdo,
    DateTimeOffset CreatedAt)
{
    public static VehicleDto FromEntity(Vehicle v, Customer customer) => new(
        v.Id,
        v.CustomerId,
        customer.FullName,
        customer.Phone,
        customer.CustomerType,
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
        v.CreatedAt);
}

public sealed record VehicleOwnerSummaryDto(
    Guid Id,
    string Code,
    CustomerType CustomerType,
    string FullName,
    string Phone,
    string? Email,
    string? Address,
    string? TaxCode,
    decimal CreditLimit,
    decimal CurrentReceivableBalance);

public sealed record OdoHistoryItemDto(
    Guid Id,
    Guid RepairOrderId,
    string RoNumber,
    int OdoReading,
    bool IsMeterResetOverride,
    DateTimeOffset RecordedAt);

public sealed record VehicleWarrantyItemDto(
    Guid RoLineItemId,
    Guid RepairOrderId,
    string RoNumber,
    LineItemType LineItemType,
    string ItemCode,
    string ItemName,
    decimal Quantity,
    string Unit,
    int InstallOdo,
    DateTimeOffset? InstalledAt,
    int WarrantyMonths,
    int WarrantyKm,
    DateOnly? WarrantyExpiresAt,
    bool IsUnderWarranty);

public sealed record VehicleLookupDto(
    Guid Id,
    string LicensePlate,
    string DisplayPlate,
    string? Vin,
    string Brand,
    string Model,
    int? ModelYear,
    string? Color,
    string? EngineNumber,
    int LatestOdo,
    DateTimeOffset? LastServicePaidAt,
    DateOnly? NextMaintenanceDueDate,
    int? NextMaintenanceOdo,
    VehicleOwnerSummaryDto Owner,
    IReadOnlyList<OdoHistoryItemDto> OdoHistories,
    IReadOnlyList<VehicleWarrantyItemDto> ServicePartHistories,
    bool HasActiveWarranty,
    int ActiveWarrantyCount);
