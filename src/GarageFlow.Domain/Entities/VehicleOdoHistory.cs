using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.Entities;

public sealed class VehicleOdoHistory : Entity
{
    public Guid VehicleId { get; private set; }
    public Guid RepairOrderId { get; private set; }
    public int OdoReading { get; private set; }
    public Guid RecordedByUserId { get; private set; }
    public bool IsMeterResetOverride { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }

    public Vehicle? Vehicle { get; private set; }
    public RepairOrder? RepairOrder { get; private set; }

    private VehicleOdoHistory() { }

    public static VehicleOdoHistory Create(
        Guid vehicleId,
        Guid repairOrderId,
        int odoReading,
        Guid recordedByUserId,
        bool isMeterResetOverride,
        DateTimeOffset recordedAt)
    {
        if (odoReading < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Chỉ số ODO không được âm.", 400);

        return new VehicleOdoHistory
        {
            Id = UuidV7.NewGuid(recordedAt),
            VehicleId = vehicleId,
            RepairOrderId = repairOrderId,
            OdoReading = odoReading,
            RecordedByUserId = recordedByUserId,
            IsMeterResetOverride = isMeterResetOverride,
            RecordedAt = recordedAt
        };
    }
}
