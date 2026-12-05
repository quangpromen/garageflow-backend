using GarageFlow.Domain.Entities;

namespace GarageFlow.Application.Features.Suppliers.Dtos;

public sealed record SupplierDto(
    Guid Id,
    string Code,
    string Name,
    string? ContactName,
    string Phone,
    string? TaxCode,
    int PaymentTermDays,
    decimal CurrentPayableBalance,
    bool IsActive)
{
    public static SupplierDto FromEntity(Supplier s) => new(
        s.Id,
        s.Code,
        s.Name,
        s.ContactName,
        s.Phone,
        s.TaxCode,
        s.PaymentTermDays,
        s.CurrentPayableBalance,
        s.IsActive);
}
