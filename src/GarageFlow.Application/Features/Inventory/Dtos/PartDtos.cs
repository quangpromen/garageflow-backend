using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Inventory.Dtos;

/// <summary>
/// AI-RULE-06: Physical DTO for Admin (contains WeightedAvgCost).
/// </summary>
public sealed record AdminPartDto(
    Guid Id,
    string Sku,
    string? OemCode,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal OnHandQty,
    decimal ReservedQty,
    decimal AvailableQty,
    decimal WeightedAvgCost,
    decimal DefaultSellPrice,
    decimal DefaultVatRate,
    decimal MinStock,
    bool IsLowStock,
    int DefaultWarrantyMonths,
    int DefaultWarrantyKm,
    bool IsActive);

/// <summary>
/// AI-RULE-06: Physical DTO for ServiceAdvisor &amp; WarehouseKeeper catalog view (NO WeightedAvgCost property exists on this type).
/// </summary>
public sealed record AdvisorPartDto(
    Guid Id,
    string Sku,
    string? OemCode,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal OnHandQty,
    decimal ReservedQty,
    decimal AvailableQty,
    decimal DefaultSellPrice,
    decimal DefaultVatRate,
    decimal MinStock,
    bool IsLowStock,
    int DefaultWarrantyMonths,
    int DefaultWarrantyKm,
    bool IsActive);

/// <summary>
/// AI-RULE-06: Physical DTO for Technician (NO WeightedAvgCost, NO DefaultSellPrice, NO DefaultVatRate).
/// </summary>
public sealed record TechnicianPartDto(
    Guid Id,
    string Sku,
    string? OemCode,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal AvailableQty,
    bool IsActive);

public static class PartDtoMapper
{
    public static object MapForRole(Part part, UserRole? role) => role switch
    {
        UserRole.Admin => new AdminPartDto(
            part.Id,
            part.Sku,
            part.OemCode,
            part.Name,
            part.Category,
            part.Unit,
            part.ShelfLocation,
            part.OnHandQty,
            part.ReservedQty,
            part.AvailableQty,
            part.WeightedAvgCost,
            part.DefaultSellPrice,
            part.DefaultVatRate,
            part.MinStock,
            part.IsLowStock,
            part.DefaultWarrantyMonths,
            part.DefaultWarrantyKm,
            part.IsActive),
        UserRole.Technician => new TechnicianPartDto(
            part.Id,
            part.Sku,
            part.OemCode,
            part.Name,
            part.Category,
            part.Unit,
            part.ShelfLocation,
            part.AvailableQty,
            part.IsActive),
        _ => new AdvisorPartDto(
            part.Id,
            part.Sku,
            part.OemCode,
            part.Name,
            part.Category,
            part.Unit,
            part.ShelfLocation,
            part.OnHandQty,
            part.ReservedQty,
            part.AvailableQty,
            part.DefaultSellPrice,
            part.DefaultVatRate,
            part.MinStock,
            part.IsLowStock,
            part.DefaultWarrantyMonths,
            part.DefaultWarrantyKm,
            part.IsActive)
    };
}
