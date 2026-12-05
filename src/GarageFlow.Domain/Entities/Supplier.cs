using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.Entities;

public sealed class Supplier : AggregateRoot
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? ContactName { get; private set; }
    public string Phone { get; private set; } = string.Empty;
    public string? TaxCode { get; private set; }
    public int PaymentTermDays { get; private set; }
    public decimal CurrentPayableBalance { get; private set; }
    public bool IsActive { get; private set; }
    public uint Version { get; private set; }

    private Supplier() { }

    public static Supplier Create(
        string code,
        string name,
        string phone,
        string? contactName = null,
        string? taxCode = null,
        int paymentTermDays = 30)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException(ErrorCodes.ValidationError, "Mã nhà cung cấp không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.ValidationError, "Tên nhà cung cấp không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException(ErrorCodes.ValidationError, "Số điện thoại nhà cung cấp không được để trống.", 400);
        if (paymentTermDays < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ngày công nợ không được âm.", 400);

        return new Supplier
        {
            Id = UuidV7.NewGuid(),
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ContactName = string.IsNullOrWhiteSpace(contactName) ? null : contactName.Trim(),
            Phone = phone.Trim(),
            TaxCode = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim(),
            PaymentTermDays = paymentTermDays,
            CurrentPayableBalance = 0m,
            IsActive = true
        };
    }

    public void Update(string name, string phone, string? contactName, string? taxCode, int paymentTermDays, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.ValidationError, "Tên nhà cung cấp không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException(ErrorCodes.ValidationError, "Số điện thoại nhà cung cấp không được để trống.", 400);
        if (paymentTermDays < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ngày công nợ không được âm.", 400);

        Name = name.Trim();
        Phone = phone.Trim();
        ContactName = string.IsNullOrWhiteSpace(contactName) ? null : contactName.Trim();
        TaxCode = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim();
        PaymentTermDays = paymentTermDays;
        IsActive = isActive;
    }

    public void AddPayable(decimal amount)
    {
        if (amount < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền công nợ phải trả không được âm.", 400);
        CurrentPayableBalance = Math.Round(CurrentPayableBalance + amount, 2, MidpointRounding.AwayFromZero);
    }

    public void ReducePayable(decimal amount)
    {
        if (amount < 0m || amount > CurrentPayableBalance)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Số tiền thanh toán công nợ phải trả không hợp lệ.");
        CurrentPayableBalance = Math.Round(CurrentPayableBalance - amount, 2, MidpointRounding.AwayFromZero);
    }
}
