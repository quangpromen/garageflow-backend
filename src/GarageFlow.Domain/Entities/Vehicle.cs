using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.Entities;

public sealed class Vehicle : AggregateRoot
{
    private readonly List<VehicleOdoHistory> _odoHistories = [];

    public Guid CustomerId { get; private set; }
    public string LicensePlate { get; private set; } = string.Empty;
    public string DisplayPlate { get; private set; } = string.Empty;
    public string? Vin { get; private set; }
    public string Brand { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public int? ModelYear { get; private set; }
    public string? Color { get; private set; }
    public string? EngineNumber { get; private set; }
    public int LatestOdo { get; private set; }
    public DateTimeOffset? LastServicePaidAt { get; private set; }
    public DateOnly? NextMaintenanceDueDate { get; private set; }
    public int? NextMaintenanceOdo { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public uint Version { get; private set; }

    public Customer? Customer { get; private set; }
    public IReadOnlyCollection<VehicleOdoHistory> OdoHistories => _odoHistories.AsReadOnly();

    private Vehicle() { }

    private Vehicle(
        Guid id,
        Guid customerId,
        string licensePlate,
        string displayPlate,
        string? vin,
        string brand,
        string model,
        int? modelYear,
        string? color,
        string? engineNumber,
        int latestOdo,
        DateTimeOffset createdAt) : base(id)
    {
        CustomerId = customerId;
        LicensePlate = licensePlate;
        DisplayPlate = displayPlate;
        Vin = vin;
        Brand = brand;
        Model = model;
        ModelYear = modelYear;
        Color = color;
        EngineNumber = engineNumber;
        LatestOdo = latestOdo;
        CreatedAt = createdAt;
    }

    public static Vehicle Create(
        Guid customerId,
        string displayPlate,
        string brand,
        string model,
        int latestOdo = 0,
        string? vin = null,
        int? modelYear = null,
        string? color = null,
        string? engineNumber = null,
        DateTimeOffset? createdAt = null)
    {
        if (customerId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Chủ xe không hợp lệ.", 400);
        if (string.IsNullOrWhiteSpace(brand))
            throw new DomainException(ErrorCodes.ValidationError, "Hãng xe không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(model))
            throw new DomainException(ErrorCodes.ValidationError, "Dòng xe không được để trống.", 400);
        if (latestOdo < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ODO không được âm.", 400);

        string normalizedPlate = LicensePlateNormalizer.Normalize(displayPlate);
        string formattedDisplay = LicensePlateNormalizer.FormatDisplay(displayPlate);

        return new Vehicle(
            UuidV7.NewGuid(createdAt),
            customerId,
            normalizedPlate,
            formattedDisplay,
            string.IsNullOrWhiteSpace(vin) ? null : vin.Trim().ToUpperInvariant(),
            brand.Trim(),
            model.Trim(),
            modelYear,
            string.IsNullOrWhiteSpace(color) ? null : color.Trim(),
            string.IsNullOrWhiteSpace(engineNumber) ? null : engineNumber.Trim().ToUpperInvariant(),
            latestOdo,
            createdAt ?? DateTimeOffset.UtcNow);
    }

    public void Update(
        Guid customerId,
        string displayPlate,
        string brand,
        string model,
        int latestOdo,
        string? vin,
        int? modelYear,
        string? color,
        string? engineNumber)
    {
        if (customerId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Chủ xe không hợp lệ.", 400);
        if (string.IsNullOrWhiteSpace(brand))
            throw new DomainException(ErrorCodes.ValidationError, "Hãng xe không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(model))
            throw new DomainException(ErrorCodes.ValidationError, "Dòng xe không được để trống.", 400);
        if (latestOdo < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ODO không được âm.", 400);

        CustomerId = customerId;
        LicensePlate = LicensePlateNormalizer.Normalize(displayPlate);
        DisplayPlate = LicensePlateNormalizer.FormatDisplay(displayPlate);
        Vin = string.IsNullOrWhiteSpace(vin) ? null : vin.Trim().ToUpperInvariant();
        Brand = brand.Trim();
        Model = model.Trim();
        ModelYear = modelYear;
        Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim();
        EngineNumber = string.IsNullOrWhiteSpace(engineNumber) ? null : engineNumber.Trim().ToUpperInvariant();
        LatestOdo = latestOdo;
    }

    public void RecordOdo(int odo, bool isMeterResetOverride = false)
    {
        if (odo < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Số ODO không được âm.", 400);
        if (!isMeterResetOverride && odo < LatestOdo)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, $"Số ODO tiếp nhận ({odo}) nhỏ hơn ODO gần nhất ({LatestOdo}). Cần Admin xác nhận thay/tua đồng hồ.");

        LatestOdo = odo;
    }

    public void UpdateMaintenanceSchedule(DateTimeOffset lastServicePaidAt, DateOnly nextDueDate, int? nextOdo)
    {
        LastServicePaidAt = lastServicePaidAt;
        NextMaintenanceDueDate = nextDueDate;
        NextMaintenanceOdo = nextOdo;
    }

    public void ClearMaintenanceSchedule()
    {
        LastServicePaidAt = null;
        NextMaintenanceDueDate = null;
        NextMaintenanceOdo = null;
    }
}
