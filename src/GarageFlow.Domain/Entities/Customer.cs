using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class Customer : AggregateRoot
{
    private readonly List<Vehicle> _vehicles = [];

    public string Code { get; private set; } = string.Empty;
    public CustomerType CustomerType { get; private set; }
    public string FullName { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? TaxCode { get; private set; }
    public decimal CreditLimit { get; private set; }
    public int PaymentTermDays { get; private set; }
    public decimal CurrentReceivableBalance { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public uint Version { get; private set; }

    public IReadOnlyCollection<Vehicle> Vehicles => _vehicles.AsReadOnly();

    private Customer() { }

    private Customer(
        Guid id,
        string code,
        CustomerType customerType,
        string fullName,
        string phone,
        string? email,
        string? address,
        string? taxCode,
        decimal creditLimit,
        int paymentTermDays,
        string? notes,
        DateTimeOffset createdAt) : base(id)
    {
        Code = code;
        CustomerType = customerType;
        FullName = fullName;
        Phone = phone;
        Email = email;
        Address = address;
        TaxCode = taxCode;
        CreditLimit = creditLimit;
        PaymentTermDays = paymentTermDays;
        CurrentReceivableBalance = 0m;
        Notes = notes;
        CreatedAt = createdAt;
    }

    public static Customer Create(
        string code,
        CustomerType customerType,
        string fullName,
        string phone,
        string? email = null,
        string? address = null,
        string? taxCode = null,
        decimal creditLimit = 0m,
        int paymentTermDays = 0,
        string? notes = null,
        DateTimeOffset? createdAt = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException(ErrorCodes.ValidationError, "Mã khách hàng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException(ErrorCodes.ValidationError, "Tên khách hàng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException(ErrorCodes.ValidationError, "Số điện thoại khách hàng không được để trống.", 400);
        if (creditLimit < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Hạn mức công nợ không được âm.", 400);
        if (paymentTermDays < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ngày thanh toán không được âm.", 400);
        if (customerType == CustomerType.Corporate && string.IsNullOrWhiteSpace(taxCode))
            throw new DomainException(ErrorCodes.ValidationError, "Khách hàng doanh nghiệp bắt buộc phải nhập mã số thuế (TaxCode).", 400);
        if (customerType == CustomerType.Individual && (creditLimit > 0m || paymentTermDays > 0))
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Khách hàng cá nhân mặc định không được cấp hạn mức công nợ.");

        return new Customer(
            UuidV7.NewGuid(createdAt),
            code.Trim().ToUpperInvariant(),
            customerType,
            fullName.Trim(),
            phone.Trim(),
            string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            string.IsNullOrWhiteSpace(address) ? null : address.Trim(),
            string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim(),
            Math.Round(creditLimit, 2, MidpointRounding.AwayFromZero),
            paymentTermDays,
            string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            createdAt ?? DateTimeOffset.UtcNow);
    }

    public void UpdateDetails(
        CustomerType customerType,
        string fullName,
        string phone,
        string? email,
        string? address,
        string? taxCode,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException(ErrorCodes.ValidationError, "Tên khách hàng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException(ErrorCodes.ValidationError, "Số điện thoại không được để trống.", 400);
        if (customerType == CustomerType.Corporate && string.IsNullOrWhiteSpace(taxCode))
            throw new DomainException(ErrorCodes.ValidationError, "Khách hàng doanh nghiệp bắt buộc phải nhập mã số thuế (TaxCode).", 400);
        if (customerType == CustomerType.Individual && (CreditLimit > 0m || CurrentReceivableBalance > 0m))
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Không thể chuyển sang khách hàng cá nhân khi còn hạn mức hoặc dư nợ.");

        CustomerType = customerType;
        FullName = fullName.Trim();
        Phone = phone.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        TaxCode = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void UpdateCreditPolicy(decimal creditLimit, int paymentTermDays)
    {
        if (creditLimit < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Hạn mức công nợ không được âm.", 400);
        if (paymentTermDays < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ngày thanh toán không được âm.", 400);
        if (CustomerType == CustomerType.Individual && (creditLimit > 0m || paymentTermDays > 0))
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Khách hàng cá nhân không được thiết lập hạn mức công nợ.");

        decimal roundedLimit = Math.Round(creditLimit, 2, MidpointRounding.AwayFromZero);
        if (roundedLimit < CurrentReceivableBalance)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Hạn mức công nợ mới không được nhỏ hơn dư nợ hiện tại.");

        CreditLimit = roundedLimit;
        PaymentTermDays = paymentTermDays;
    }

    public void EnsureCanAcceptCredit(decimal amount)
    {
        if (amount < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền ghi nợ không hợp lệ.", 400);

        if (CurrentReceivableBalance + amount > CreditLimit)
        {
            throw new DomainException(
                ErrorCodes.CreditLimitExceeded,
                $"Vượt hạn mức công nợ cho phép ({CreditLimit:N0} VNĐ). Dư nợ hiện tại: {CurrentReceivableBalance:N0} VNĐ, yêu cầu thêm: {amount:N0} VNĐ.");
        }
    }

    public void AddReceivable(decimal amount)
    {
        EnsureCanAcceptCredit(amount);
        CurrentReceivableBalance = Math.Round(CurrentReceivableBalance + amount, 2, MidpointRounding.AwayFromZero);
    }

    public void ReduceReceivable(decimal amount)
    {
        if (amount < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền giảm trừ nợ không được âm.", 400);
        if (amount > CurrentReceivableBalance)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Số tiền giảm trừ vượt quá dư nợ hiện tại.");

        CurrentReceivableBalance = Math.Round(CurrentReceivableBalance - amount, 2, MidpointRounding.AwayFromZero);
    }

    public bool VerifyPhoneLast4(string? phoneLast4)
    {
        string customerDigits = new string(Phone.Where(char.IsDigit).ToArray());
        string inputDigits = new string((phoneLast4 ?? string.Empty).Where(char.IsDigit).ToArray());

        return customerDigits.Length >= 4 &&
               inputDigits.Length == 4 &&
               customerDigits.EndsWith(inputDigits, StringComparison.Ordinal);
    }

    public string GetMaskedPhone()
    {
        string digits = new string(Phone.Where(char.IsDigit).ToArray());
        if (digits.Length <= 4)
            return "****";

        return digits[..^4] + "****";
    }
}
