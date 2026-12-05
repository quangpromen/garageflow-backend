using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class RoIntakeMedia : Entity
{
    public Guid RepairOrderId { get; private set; }
    public IntakeMediaSlot Slot { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public string? Caption { get; private set; }
    public Guid UploadedByUserId { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    public RepairOrder? RepairOrder { get; private set; }

    private RoIntakeMedia() { }

    public static RoIntakeMedia Create(
        Guid repairOrderId,
        IntakeMediaSlot slot,
        string objectKey,
        string contentType,
        long fileSizeBytes,
        Guid uploadedByUserId,
        DateTimeOffset uploadedAt,
        string? caption = null)
    {
        return new RoIntakeMedia
        {
            Id = UuidV7.NewGuid(uploadedAt),
            RepairOrderId = repairOrderId,
            Slot = slot,
            ObjectKey = objectKey,
            ContentType = contentType,
            FileSizeBytes = fileSizeBytes,
            Caption = caption,
            UploadedByUserId = uploadedByUserId,
            UploadedAt = uploadedAt
        };
    }
}
