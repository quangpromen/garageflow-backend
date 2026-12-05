using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class User : Entity
{
    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public UserRole Role { get; private set; }
    public decimal DefaultCommissionPercent { get; private set; }
    public string? Specialty { get; private set; }
    public bool IsDemoAccount { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private User() { }

    private User(
        Guid id,
        string username,
        string passwordHash,
        string fullName,
        string phone,
        string? email,
        UserRole role,
        decimal defaultCommissionPercent,
        string? specialty,
        bool isDemoAccount,
        bool isActive,
        DateTimeOffset createdAt) : base(id)
    {
        Username = username;
        PasswordHash = passwordHash;
        FullName = fullName;
        Phone = phone;
        Email = email;
        Role = role;
        DefaultCommissionPercent = defaultCommissionPercent;
        Specialty = specialty;
        IsDemoAccount = isDemoAccount;
        IsActive = isActive;
        CreatedAt = createdAt;
    }

    public static User Create(
        string username,
        string passwordHash,
        string fullName,
        string phone,
        string? email,
        UserRole role,
        decimal defaultCommissionPercent = 0m,
        string? specialty = null,
        bool isDemoAccount = false,
        DateTimeOffset? createdAt = null)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException(ErrorCodes.ValidationError, "Tên đăng nhập không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException(ErrorCodes.ValidationError, "Mật khẩu băm không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException(ErrorCodes.ValidationError, "Họ tên không được để trống.", 400);
        if (defaultCommissionPercent is < 0m or > 100m)
            throw new DomainException(ErrorCodes.ValidationError, "Tỷ lệ hoa hồng phải nằm trong khoảng 0 đến 100%.", 400);

        return new User(
            UuidV7.NewGuid(createdAt),
            username.Trim().ToLowerInvariant(),
            passwordHash,
            fullName.Trim(),
            phone.Trim(),
            string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            role,
            Math.Round(defaultCommissionPercent, 2, MidpointRounding.AwayFromZero),
            string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim(),
            isDemoAccount,
            true,
            createdAt ?? DateTimeOffset.UtcNow);
    }

    public void UpdateProfile(string fullName, string phone, string? email, decimal defaultCommissionPercent, string? specialty)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException(ErrorCodes.ValidationError, "Họ tên không được để trống.", 400);
        if (defaultCommissionPercent is < 0m or > 100m)
            throw new DomainException(ErrorCodes.ValidationError, "Tỷ lệ hoa hồng phải nằm trong khoảng 0 đến 100%.", 400);

        FullName = fullName.Trim();
        Phone = phone.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        DefaultCommissionPercent = Math.Round(defaultCommissionPercent, 2, MidpointRounding.AwayFromZero);
        Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim();
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
