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

    public static RoQuoteRevision CreateDraft(
        Guid repairOrderId,
        int revisionNumber,
        bool isSupplemental,
        DateTimeOffset createdAt)
    {
        if (repairOrderId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Mã lệnh sửa chữa không hợp lệ.", 400);
        if (revisionNumber < 1)
            throw new DomainException(ErrorCodes.ValidationError, "Số phiên bản báo giá phải >= 1.", 400);

        return new RoQuoteRevision
        {
            Id = UuidV7.NewGuid(createdAt),
            RepairOrderId = repairOrderId,
            RevisionNumber = revisionNumber,
            IsSupplemental = isSupplemental,
            Status = QuoteRevisionStatus.Draft
        };
    }

    public void MarkSent(
        string tokenHash,
        DateTimeOffset sentAt,
        DateTimeOffset expiresAt,
        string? demoRawToken = null)
    {
        if (Status != QuoteRevisionStatus.Draft)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể gửi báo giá từ trạng thái Draft (hiện tại: {Status}).");

        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Trim().Length != 64)
            throw new DomainException(ErrorCodes.ValidationError, "Token hash SHA-256 phải đủ 64 ký tự.", 400);

        if (expiresAt <= sentAt)
            throw new DomainException(ErrorCodes.ValidationError, "Thời hạn hết hạn báo giá phải lớn hơn thời điểm gửi.", 400);

        Status = QuoteRevisionStatus.Sent;
        TokenHash = tokenHash.Trim().ToLowerInvariant();
        DemoRawToken = string.IsNullOrWhiteSpace(demoRawToken) ? null : demoRawToken.Trim();
        SentAt = sentAt;
        ExpiresAt = expiresAt;
    }

    public void MarkApproved(
        DateTimeOffset respondedAt,
        string? verifiedPhoneLast4 = null,
        string? clientIp = null,
        string? clientUserAgent = null,
        string? customerFeedback = null,
        string? idempotencyKey = null)
    {
        if (Status != QuoteRevisionStatus.Sent)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể duyệt báo giá đang ở trạng thái Sent (hiện tại: {Status}).");

        if (ExpiresAt.HasValue && respondedAt > ExpiresAt.Value)
            throw DomainException.BusinessRule(
                ErrorCodes.DviQuoteExpired,
                "Báo giá đã hết hạn hiệu lực 7 ngày. Vui lòng yêu cầu Cố vấn gửi lại báo giá mới.");

        Status = QuoteRevisionStatus.Approved;
        RespondedAt = respondedAt;
        VerifiedPhoneLast4 = NormalizeOptional(verifiedPhoneLast4, 4);
        ClientIp = NormalizeOptional(clientIp, 45);
        ClientUserAgent = NormalizeOptional(clientUserAgent, 300);
        CustomerFeedback = NormalizeOptional(customerFeedback, 500);
        IdempotencyKey = NormalizeOptional(idempotencyKey, 64);
    }

    public void MarkDeclined(
        DateTimeOffset respondedAt,
        string? verifiedPhoneLast4 = null,
        string? clientIp = null,
        string? clientUserAgent = null,
        string? customerFeedback = null,
        string? idempotencyKey = null)
    {
        if (Status != QuoteRevisionStatus.Sent)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể từ chối báo giá đang ở trạng thái Sent (hiện tại: {Status}).");

        if (ExpiresAt.HasValue && respondedAt > ExpiresAt.Value)
            throw DomainException.BusinessRule(
                ErrorCodes.DviQuoteExpired,
                "Báo giá đã hết hạn hiệu lực 7 ngày. Vui lòng yêu cầu Cố vấn gửi lại báo giá mới.");

        Status = QuoteRevisionStatus.Declined;
        RespondedAt = respondedAt;
        VerifiedPhoneLast4 = NormalizeOptional(verifiedPhoneLast4, 4);
        ClientIp = NormalizeOptional(clientIp, 45);
        ClientUserAgent = NormalizeOptional(clientUserAgent, 300);
        CustomerFeedback = NormalizeOptional(customerFeedback, 500);
        IdempotencyKey = NormalizeOptional(idempotencyKey, 64);
    }

    public void MarkExpired(DateTimeOffset now)
    {
        if (Status != QuoteRevisionStatus.Sent)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể đánh dấu hết hạn báo giá đang ở trạng thái Sent (hiện tại: {Status}).");

        if (!ExpiresAt.HasValue || now < ExpiresAt.Value)
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Báo giá chưa vượt quá thời hạn hết hạn.");

        Status = QuoteRevisionStatus.Expired;
        TokenHash = null;
    }

    public void Withdraw()
    {
        if (Status is QuoteRevisionStatus.Draft or QuoteRevisionStatus.Sent)
        {
            Status = QuoteRevisionStatus.Withdrawn;
            TokenHash = null;
        }
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
