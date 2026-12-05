using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class RoLineItemMedia : Entity
{
    public Guid RoLineItemId { get; private set; }
    public MediaType MediaType { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public string? Caption { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    public RoLineItem? RoLineItem { get; private set; }

    private RoLineItemMedia() { }

    public static RoLineItemMedia Create(
        Guid roLineItemId,
        MediaType mediaType,
        string objectKey,
        string contentType,
        DateTimeOffset uploadedAt,
        string? caption = null)
    {
        return new RoLineItemMedia
        {
            Id = UuidV7.NewGuid(uploadedAt),
            RoLineItemId = roLineItemId,
            MediaType = mediaType,
            ObjectKey = objectKey,
            ContentType = contentType,
            Caption = caption,
            UploadedAt = uploadedAt
        };
    }
}
