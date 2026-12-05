using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class RepairOrder : AggregateRoot
{
    private readonly List<RoIntakeMedia> _intakeMedia = [];
    private readonly List<RoQuoteRevision> _quoteRevisions = [];
    private readonly List<RoLineItem> _lineItems = [];

    public string RoNumber { get; private set; } = string.Empty;
    public Guid VehicleId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid ServiceAdvisorId { get; private set; }
    public Guid? QcInspectorId { get; private set; }
    public Guid? ServiceBayId { get; private set; }
    public RepairOrderStatus Status { get; private set; }
    public KanbanStage KanbanStage { get; private set; }
    public int IntakeOdo { get; private set; }
    public short FuelLevelPercent { get; private set; }
    public string CustomerSymptoms { get; private set; } = string.Empty;
    public string? ExteriorConditionNote { get; private set; }
    public string? PersonalBelongingsNote { get; private set; }
    public string? DiagnosticSummary { get; private set; }
    public string? QcNote { get; private set; }
    public decimal SubtotalAmount { get; private set; }
    public decimal OrderDiscountPercent { get; private set; }
    public decimal OrderDiscountAmount { get; private set; }
    public decimal TotalDiscountAmount { get; private set; }
    public Guid? DiscountApprovedByAdminId { get; private set; }
    public decimal VatAmount { get; private set; }
    public decimal GrandTotalAmount { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset? QuotedAt { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public DateTimeOffset? InProgressAt { get; private set; }
    public DateTimeOffset? QcSubmittedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public DateTimeOffset? ExpiredAt { get; private set; }
    public string? CancelReason { get; private set; }
    public uint Version { get; private set; }

    public Vehicle? Vehicle { get; private set; }
    public Customer? Customer { get; private set; }
    public ServiceBay? ServiceBay { get; private set; }
    public IReadOnlyCollection<RoIntakeMedia> IntakeMedia => _intakeMedia.AsReadOnly();
    public IReadOnlyCollection<RoQuoteRevision> QuoteRevisions => _quoteRevisions.AsReadOnly();
    public IReadOnlyCollection<RoLineItem> LineItems => _lineItems.AsReadOnly();

    private RepairOrder() { }

    public static RepairOrder CreateReceived(
        string roNumber,
        Guid vehicleId,
        Guid customerId,
        Guid serviceAdvisorId,
        int intakeOdo,
        short fuelLevelPercent,
        string customerSymptoms,
        DateTimeOffset receivedAt,
        string? exteriorConditionNote = null,
        string? personalBelongingsNote = null)
    {
        if (intakeOdo < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Chỉ số ODO tiếp nhận không được âm.", 400);
        if (fuelLevelPercent is < 0 or > 100)
            throw new DomainException(ErrorCodes.ValidationError, "Mức nhiên liệu phải nằm trong khoảng 0 đến 100%.", 400);
        if (string.IsNullOrWhiteSpace(customerSymptoms))
            throw new DomainException(ErrorCodes.ValidationError, "Triệu chứng khách báo không được để trống.", 400);

        return new RepairOrder
        {
            Id = UuidV7.NewGuid(receivedAt),
            RoNumber = roNumber.Trim().ToUpperInvariant(),
            VehicleId = vehicleId,
            CustomerId = customerId,
            ServiceAdvisorId = serviceAdvisorId,
            Status = RepairOrderStatus.Received,
            KanbanStage = KanbanStage.WaitingQuote,
            IntakeOdo = intakeOdo,
            FuelLevelPercent = fuelLevelPercent,
            CustomerSymptoms = customerSymptoms.Trim(),
            ExteriorConditionNote = string.IsNullOrWhiteSpace(exteriorConditionNote) ? null : exteriorConditionNote.Trim(),
            PersonalBelongingsNote = string.IsNullOrWhiteSpace(personalBelongingsNote) ? null : personalBelongingsNote.Trim(),
            ReceivedAt = receivedAt
        };
    }

    public static RepairOrder SeedHistoricalPaid(
        string roNumber,
        Guid vehicleId,
        Guid customerId,
        Guid serviceAdvisorId,
        Guid qcInspectorId,
        int intakeOdo,
        string customerSymptoms,
        decimal subtotalAmount,
        decimal vatAmount,
        decimal grandTotalAmount,
        DateTimeOffset receivedAt,
        DateTimeOffset completedAt,
        DateTimeOffset paidAt)
    {
        return new RepairOrder
        {
            Id = UuidV7.NewGuid(receivedAt),
            RoNumber = roNumber,
            VehicleId = vehicleId,
            CustomerId = customerId,
            ServiceAdvisorId = serviceAdvisorId,
            QcInspectorId = qcInspectorId,
            Status = RepairOrderStatus.Paid,
            KanbanStage = KanbanStage.Closed,
            IntakeOdo = intakeOdo,
            FuelLevelPercent = 75,
            CustomerSymptoms = customerSymptoms,
            SubtotalAmount = subtotalAmount,
            VatAmount = vatAmount,
            GrandTotalAmount = grandTotalAmount,
            ReceivedAt = receivedAt,
            QuotedAt = receivedAt.AddHours(1),
            ApprovedAt = receivedAt.AddHours(2),
            InProgressAt = receivedAt.AddHours(3),
            QcSubmittedAt = completedAt.AddMinutes(-30),
            CompletedAt = completedAt,
            PaidAt = paidAt
        };
    }

    public void AddQuoteRevision(RoQuoteRevision revision) => _quoteRevisions.Add(revision);

    public void AddLineItem(RoLineItem lineItem) => _lineItems.Add(lineItem);

    public void AddIntakeMedia(RoIntakeMedia media) => _intakeMedia.Add(media);
}
