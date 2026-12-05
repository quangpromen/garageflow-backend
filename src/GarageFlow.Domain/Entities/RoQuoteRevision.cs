using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class RoQuoteRevision : Entity
{
    public Guid RepairOrderId { get; private set; }
    public int RevisionNumber { get; private set; }
    public bool IsSupplemental { get; private set; }
    public QuoteRevisionStatus Status { get; private set; }
    public string? TokenHash { get; private set; }
    public string? DemoRawToken { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? RespondedAt { get; private set; }
    public string? VerifiedPhoneLast4 { get; private set; }
    public string? ClientIp { get; private set; }
    public string? ClientUserAgent { get; private set; }
    public string? CustomerFeedback { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public uint Version { get; private set; }

    public RepairOrder? RepairOrder { get; private set; }

    private RoQuoteRevision() { }

    public static RoQuoteRevision Create(
        Guid repairOrderId,
        int revisionNumber,
        bool isSupplemental,
        QuoteRevisionStatus status,
        DateTimeOffset? sentAt = null,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? respondedAt = null)
    {
        return new RoQuoteRevision
        {
            Id = UuidV7.NewGuid(sentAt),
            RepairOrderId = repairOrderId,
            RevisionNumber = revisionNumber,
            IsSupplemental = isSupplemental,
            Status = status,
            SentAt = sentAt,
            ExpiresAt = expiresAt,
            RespondedAt = respondedAt
        };
    }
}
