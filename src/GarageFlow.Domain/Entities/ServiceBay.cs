using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class ServiceBay : AggregateRoot
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public BayType BayType { get; private set; }
    public BayStatus Status { get; private set; }
    public Guid? CurrentRepairOrderId { get; private set; }
    public int SortOrder { get; private set; }
    public uint Version { get; private set; }

    private ServiceBay() { }

    private ServiceBay(
        Guid id,
        string code,
        string name,
        BayType bayType,
        BayStatus status,
        int sortOrder) : base(id)
    {
        Code = code;
        Name = name;
        BayType = bayType;
        Status = status;
        SortOrder = sortOrder;
    }

    public static ServiceBay Create(string code, string name, BayType bayType, int sortOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException(ErrorCodes.ValidationError, "Mã cầu nâng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.ValidationError, "Tên cầu nâng không được để trống.", 400);

        return new ServiceBay(
            UuidV7.NewGuid(),
            code.Trim().ToUpperInvariant(),
            name.Trim(),
            bayType,
            BayStatus.Available,
            sortOrder);
    }

    public void UpdateDetails(string name, BayType bayType, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.ValidationError, "Tên cầu nâng không được để trống.", 400);

        Name = name.Trim();
        BayType = bayType;
        SortOrder = sortOrder;
    }

    public void SetStatus(BayStatus newStatus)
    {
        if (Status == BayStatus.Occupied && CurrentRepairOrderId.HasValue && newStatus != BayStatus.Occupied)
            throw new DomainException(ErrorCodes.BayAlreadyOccupied, "Không thể đổi trạng thái cầu nâng đang có xe sửa chữa.");
        if (newStatus == BayStatus.Occupied && !CurrentRepairOrderId.HasValue)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Trạng thái Occupied chỉ được gán khi điều phối xe vào cầu nâng.");

        Status = newStatus;
    }

    public void Occupy(Guid repairOrderId)
    {
        if (Status != BayStatus.Available)
            throw new DomainException(ErrorCodes.BayAlreadyOccupied, $"Cầu nâng '{Name}' hiện không khả dụng ({Status}).", 409);

        Status = BayStatus.Occupied;
        CurrentRepairOrderId = repairOrderId;
    }

    public void Release()
    {
        Status = BayStatus.Available;
        CurrentRepairOrderId = null;
    }
}
