using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed record StockReservationRelease(Guid PartId, Guid RoLineItemId, decimal ReleasedQty);

public sealed class RepairOrder : AggregateRoot
{
    public const decimal ServiceAdvisorMaxDiscountPercent = 5.00m;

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
        if (string.IsNullOrWhiteSpace(roNumber))
            throw new DomainException(ErrorCodes.ValidationError, "Số lệnh sửa chữa không được để trống.", 400);
        if (vehicleId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Xe không hợp lệ.", 400);
        if (customerId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Khách hàng không hợp lệ.", 400);
        if (serviceAdvisorId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Cố vấn dịch vụ không hợp lệ.", 400);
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

    public (RoQuoteRevision ActiveDraftRevision, bool IsNewRevision, IReadOnlyList<RoLineItem> RemovedLines) SaveQuoteDraft(
        string? diagnosticSummary,
        decimal orderDiscountPercent,
        Func<Guid, IReadOnlyList<RoLineItem>> buildLinesForRevision,
        DateTimeOffset now)
    {
        if (Status is not (RepairOrderStatus.Received or RepairOrderStatus.Expired))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể lập hoặc cập nhật nháp báo giá khi RO ở trạng thái Received hoặc Expired (hiện tại: {Status}).");

        if (orderDiscountPercent is < 0m or > 100m)
            throw new DomainException(ErrorCodes.ValidationError, "Chiết khấu toàn đơn phải nằm trong khoảng 0 đến 100%.", 400);

        RoQuoteRevision? draftRevision = _quoteRevisions
            .FirstOrDefault(r => !r.IsSupplemental && r.Status == QuoteRevisionStatus.Draft);

        bool isNewRevision = false;
        if (draftRevision is null)
        {
            int nextRevisionNo = _quoteRevisions.Count == 0 ? 1 : _quoteRevisions.Max(r => r.RevisionNumber) + 1;
            draftRevision = RoQuoteRevision.CreateDraft(Id, nextRevisionNo, isSupplemental: false, now);
            _quoteRevisions.Add(draftRevision);
            isNewRevision = true;
        }

        var removedLines = _lineItems.Where(li => li.QuoteRevisionId == draftRevision.Id).ToList();
        foreach (var oldLine in removedLines)
        {
            _lineItems.Remove(oldLine);
        }

        IReadOnlyList<RoLineItem> newLines = buildLinesForRevision(draftRevision.Id);
        foreach (var line in newLines)
        {
            if (line.RepairOrderId != Id || line.QuoteRevisionId != draftRevision.Id)
                throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Dòng hạng mục không khớp với Lệnh sửa chữa hoặc Phiên bản báo giá.");

            _lineItems.Add(line);
        }

        DiagnosticSummary = string.IsNullOrWhiteSpace(diagnosticSummary) ? null : diagnosticSummary.Trim();
        OrderDiscountPercent = Math.Round(orderDiscountPercent, 2, MidpointRounding.AwayFromZero);
        DiscountApprovedByAdminId = null;

        RecalculateTotals();
        return (draftRevision, isNewRevision, removedLines);
    }

    public void ApproveDiscountOverride(Guid adminUserId)
    {
        if (Status is not (RepairOrderStatus.Received or RepairOrderStatus.Expired or RepairOrderStatus.InProgress))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Không thể phê duyệt vượt trần chiết khấu khi RO ở trạng thái '{Status}'.");

        if (adminUserId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Mã Admin phê duyệt không hợp lệ.", 400);

        DiscountApprovedByAdminId = adminUserId;
    }

    public RoQuoteRevision SendInitialQuote(
        UserRole actorRole,
        string tokenHash,
        DateTimeOffset sentAt,
        string? demoRawToken = null)
    {
        if (Status is not (RepairOrderStatus.Received or RepairOrderStatus.Expired))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể gửi báo giá khi RO ở trạng thái Received hoặc Expired (hiện tại: {Status}).");

        RoQuoteRevision? draftRevision = _quoteRevisions
            .Where(r => !r.IsSupplemental && r.Status == QuoteRevisionStatus.Draft)
            .OrderByDescending(r => r.RevisionNumber)
            .FirstOrDefault();

        if (draftRevision is null)
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Chưa có bản nháp báo giá để gửi. Vui lòng lưu nháp báo giá trước.");

        var draftLines = _lineItems
            .Where(li => li.QuoteRevisionId == draftRevision.Id && li.ApprovalStatus == ApprovalStatus.Pending)
            .ToList();

        if (draftLines.Count == 0)
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Báo giá bắt buộc phải có ít nhất 1 hạng mục trước khi gửi.");

        RecalculateTotals();

        decimal effectiveDiscountPercent = GetEffectiveDiscountPercent();
        if (actorRole == UserRole.ServiceAdvisor &&
            effectiveDiscountPercent > ServiceAdvisorMaxDiscountPercent &&
            !DiscountApprovedByAdminId.HasValue)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.AdvisorDiscountLimitExceeded,
                $"Tổng chiết khấu hiệu dụng ({effectiveDiscountPercent:0.##}%) vượt quá trần 5.00% của Cố vấn Dịch vụ. Cần Admin phê duyệt ngoại lệ.");
        }

        draftRevision.MarkSent(tokenHash, sentAt, sentAt.AddDays(7), demoRawToken);
        Status = RepairOrderStatus.Quoted;
        KanbanStage = KanbanStage.WaitingApproval;
        QuotedAt = sentAt;
        return draftRevision;
    }

    public (RoQuoteRevision Revision, IReadOnlyList<RoLineItem> AddedLines) CreateAndSendSupplementalQuote(
        UserRole actorRole,
        Func<Guid, IReadOnlyList<RoLineItem>> buildLinesForRevision,
        string tokenHash,
        DateTimeOffset sentAt,
        string? demoRawToken = null)
    {
        if (Status != RepairOrderStatus.InProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể lập báo giá phát sinh (Supplemental Quote) khi RO đang ở trạng thái InProgress (hiện tại: {Status}).");

        int nextRevisionNo = _quoteRevisions.Count == 0 ? 2 : _quoteRevisions.Max(r => r.RevisionNumber) + 1;
        var revision = RoQuoteRevision.CreateDraft(Id, nextRevisionNo, isSupplemental: true, sentAt);
        IReadOnlyList<RoLineItem> newLines = buildLinesForRevision(revision.Id);

        if (newLines.Count == 0)
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                "Báo giá phát sinh phải có ít nhất 1 hạng mục.");

        foreach (var line in newLines)
        {
            if (line.RepairOrderId != Id || line.QuoteRevisionId != revision.Id)
                throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Dòng hạng mục phát sinh không khớp với Lệnh sửa chữa.");
        }

        if (actorRole == UserRole.ServiceAdvisor)
        {
            decimal newLinesGross = newLines.Sum(x => x.GetGrossAmount());
            decimal newLinesDiscount = newLines.Sum(x => x.DiscountAmount);
            decimal newLinesEffective = newLinesGross == 0m
                ? 0m
                : Math.Round((newLinesDiscount / newLinesGross) * 100m, 2, MidpointRounding.AwayFromZero);

            var projectedLines = _lineItems
                .Where(li => li.ApprovalStatus == ApprovalStatus.Approved)
                .Concat(newLines)
                .ToList();

            decimal projectedSubtotal = projectedLines.Sum(x => x.GetGrossAmount());
            decimal projectedLineDiscounts = projectedLines.Sum(x => x.DiscountAmount);
            decimal projectedOrderDiscount = Math.Round(
                (projectedSubtotal - projectedLineDiscounts) * (OrderDiscountPercent / 100m),
                0,
                MidpointRounding.AwayFromZero);
            decimal projectedEffective = projectedSubtotal == 0m
                ? 0m
                : Math.Round(((projectedLineDiscounts + projectedOrderDiscount) / projectedSubtotal) * 100m, 2, MidpointRounding.AwayFromZero);

            if ((newLinesEffective > ServiceAdvisorMaxDiscountPercent || projectedEffective > ServiceAdvisorMaxDiscountPercent) &&
                !DiscountApprovedByAdminId.HasValue)
            {
                throw DomainException.BusinessRule(
                    ErrorCodes.AdvisorDiscountLimitExceeded,
                    $"Chiết khấu phát sinh ({newLinesEffective:0.##}%) hoặc tổng đơn ({projectedEffective:0.##}%) vượt trần 5.00% của Cố vấn Dịch vụ.");
            }
        }

        revision.MarkSent(tokenHash, sentAt, sentAt.AddDays(7), demoRawToken);
        _quoteRevisions.Add(revision);
        _lineItems.AddRange(newLines);

        // Keep Status = InProgress (SRS 3.2 #1) so mechanics keep working on approved v1 items
        RefreshKanbanStage();
        return (revision, newLines);
    }

    public void ApproveQuoteRevision(
        Guid revisionId,
        IReadOnlyCollection<Guid> selectedLineItemIds,
        Func<RoLineItem, decimal> reserveStockCallback,
        DateTimeOffset respondedAt,
        string? verifiedPhoneLast4 = null,
        string? clientIp = null,
        string? clientUserAgent = null,
        string? customerFeedback = null,
        string? idempotencyKey = null)
    {
        if (Status is not (RepairOrderStatus.Quoted or RepairOrderStatus.InProgress))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Không thể duyệt báo giá khi RO đang ở trạng thái '{Status}'.");

        var revision = _quoteRevisions.FirstOrDefault(r => r.Id == revisionId)
            ?? throw DomainException.NotFound($"Không tìm thấy phiên bản báo giá '{revisionId}'.");

        if (revision.Status != QuoteRevisionStatus.Sent)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể duyệt báo giá đang ở trạng thái Sent (hiện tại: {revision.Status}).");

        if (!revision.IsSupplemental && Status != RepairOrderStatus.Quoted)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Không thể duyệt báo giá gốc khi RO đang ở trạng thái '{Status}'.");

        if (revision.IsSupplemental && Status != RepairOrderStatus.InProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Không thể duyệt báo giá phát sinh khi RO đang ở trạng thái '{Status}'.");

        var revisionLines = _lineItems.Where(li => li.QuoteRevisionId == revision.Id).ToList();
        if (revisionLines.Count == 0)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Phiên bản báo giá không có hạng mục nào.");

        var selectedSet = selectedLineItemIds.ToHashSet();
        var selectedRevisionLines = revisionLines.Where(li => selectedSet.Contains(li.Id)).ToList();
        if (selectedRevisionLines.Count == 0)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Phải chọn duyệt ít nhất 1 hạng mục trong báo giá.");

        if (revisionLines.Any(li => li.IsMandatory && !selectedSet.Contains(li.Id)))
            throw DomainException.BusinessRule(
                ErrorCodes.MandatoryItemCannotDecline,
                "Không thể bỏ chọn các hạng mục bắt buộc đảm bảo an toàn vận hành.");

        // Validate expiry before executing stock reservation side effects
        revision.MarkApproved(respondedAt, verifiedPhoneLast4, clientIp, clientUserAgent, customerFeedback, idempotencyKey);

        foreach (var line in revisionLines)
        {
            if (selectedSet.Contains(line.Id))
            {
                switch (line.LineItemType)
                {
                    case LineItemType.StockPart:
                        decimal reservedQty = reserveStockCallback(line);
                        line.ApproveStockPart(reservedQty);
                        break;
                    case LineItemType.BuyInPart:
                        line.ApproveBuyInPart();
                        break;
                    case LineItemType.Labor:
                        line.ApproveLabor();
                        break;
                }
            }
            else
            {
                line.Decline();
            }
        }

        if (!revision.IsSupplemental)
        {
            Status = RepairOrderStatus.Approved;
            ApprovedAt = respondedAt;
        }

        RecalculateTotals();
        RefreshKanbanStage();
    }

    public void DeclineQuoteRevision(
        Guid revisionId,
        DateTimeOffset respondedAt,
        string? reason = null,
        string? verifiedPhoneLast4 = null,
        string? clientIp = null,
        string? clientUserAgent = null,
        string? idempotencyKey = null)
    {
        var revision = _quoteRevisions.FirstOrDefault(r => r.Id == revisionId)
            ?? throw DomainException.NotFound($"Không tìm thấy phiên bản báo giá '{revisionId}'.");

        if (revision.Status != QuoteRevisionStatus.Sent)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể từ chối báo giá đang ở trạng thái Sent (hiện tại: {revision.Status}).");

        if (!revision.IsSupplemental && Status != RepairOrderStatus.Quoted)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Không thể từ chối báo giá gốc khi RO đang ở trạng thái '{Status}'.");

        if (revision.IsSupplemental && Status != RepairOrderStatus.InProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Không thể từ chối báo giá phát sinh khi RO đang ở trạng thái '{Status}'.");

        foreach (var line in _lineItems.Where(li => li.QuoteRevisionId == revision.Id))
        {
            if (line.ApprovalStatus == ApprovalStatus.Pending)
            {
                line.Decline();
            }
        }

        revision.MarkDeclined(respondedAt, verifiedPhoneLast4, clientIp, clientUserAgent, reason, idempotencyKey);

        if (!revision.IsSupplemental)
        {
            Status = RepairOrderStatus.Cancelled;
            CancelledAt = respondedAt;
            CancelReason = string.IsNullOrWhiteSpace(reason) ? "Khách hàng từ chối toàn bộ báo giá" : reason.Trim();
            KanbanStage = KanbanStage.Closed;
        }

        RecalculateTotals();
        RefreshKanbanStage();
    }

    public void ExpireQuote(DateTimeOffset now)
    {
        if (Status != RepairOrderStatus.Quoted)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể đánh dấu quá hạn khi RO đang ở trạng thái Quoted (hiện tại: {Status}).");

        var sentRevision = _quoteRevisions
            .Where(r => !r.IsSupplemental && r.Status == QuoteRevisionStatus.Sent)
            .OrderByDescending(r => r.RevisionNumber)
            .FirstOrDefault()
            ?? throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không tìm thấy báo giá đang gửi để đánh dấu quá hạn.");

        ExpireQuoteRevision(sentRevision.Id, now);
    }

    public RoQuoteRevision ExpireQuoteRevision(Guid revisionId, DateTimeOffset now)
    {
        var revision = _quoteRevisions.FirstOrDefault(r => r.Id == revisionId)
            ?? throw DomainException.NotFound($"Không tìm thấy phiên bản báo giá '{revisionId}'.");

        revision.MarkExpired(now);

        foreach (var line in _lineItems.Where(li => li.QuoteRevisionId == revision.Id && li.ApprovalStatus == ApprovalStatus.Pending))
        {
            line.Decline();
        }

        if (!revision.IsSupplemental && Status == RepairOrderStatus.Quoted)
        {
            Status = RepairOrderStatus.Expired;
            ExpiredAt = now;
            KanbanStage = KanbanStage.Closed;
        }
        else if (revision.IsSupplemental)
        {
            RefreshKanbanStage();
        }

        RecalculateTotals();
        return revision;
    }

    public void AssignBayAndStart(ServiceBay bay, DateTimeOffset startedAt)
    {
        bool canStartFromApproved = Status == RepairOrderStatus.Approved;
        bool canReassignDuringInProgress = Status == RepairOrderStatus.InProgress && !ServiceBayId.HasValue;

        if (!canStartFromApproved && !canReassignDuringInProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể gán cầu nâng khi RO ở trạng thái Approved hoặc đang InProgress nhưng chưa có cầu nâng (hiện tại: {Status}, ServiceBayId: {ServiceBayId}).");

        bay.Occupy(Id);
        ServiceBayId = bay.Id;
        Status = RepairOrderStatus.InProgress;
        InProgressAt ??= startedAt;
        RefreshKanbanStage();
    }

    public void StartLaborTask(Guid lineItemId, DateTimeOffset startedAt)
    {
        if (Status != RepairOrderStatus.InProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể thao tác công việc kỹ thuật khi RO đang ở trạng thái InProgress (hiện tại: {Status}).");

        var line = _lineItems.FirstOrDefault(li => li.Id == lineItemId)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục '{lineItemId}' trên RO.");

        line.StartLaborTask(startedAt);
        RefreshKanbanStage();
    }

    public void CompleteLaborTask(Guid lineItemId, DateTimeOffset completedAt)
    {
        if (Status != RepairOrderStatus.InProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể hoàn thành công việc kỹ thuật khi RO đang ở trạng thái InProgress (hiện tại: {Status}).");

        var line = _lineItems.FirstOrDefault(li => li.Id == lineItemId)
            ?? throw DomainException.NotFound($"Không tìm thấy hạng mục '{lineItemId}' trên RO.");

        line.CompleteLaborTask(completedAt);
        RefreshKanbanStage();
    }

    public void SubmitForQc(ServiceBay? currentBay, DateTimeOffset submittedAt)
    {
        if (Status != RepairOrderStatus.InProgress)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể chuyển sang nghiệm thu QC từ trạng thái InProgress (hiện tại: {Status}).");

        if (_quoteRevisions.Any(r => r.Status == QuoteRevisionStatus.Sent))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                "Không thể chuyển sang QC khi vẫn còn báo giá phát sinh đang chờ khách hàng phản hồi (Sent).");

        var approvedLines = _lineItems.Where(li => li.ApprovalStatus == ApprovalStatus.Approved).ToList();

        if (approvedLines.Any(li => li.LineItemType == LineItemType.StockPart && li.FulfillmentStatus != FulfillmentStatus.Issued))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                "Không thể chuyển sang QC khi vẫn còn phụ tùng kho nội bộ chưa xuất kho (hoặc đang chờ trả kho).");

        if (approvedLines.Any(li => li.LineItemType == LineItemType.BuyInPart && li.FulfillmentStatus != FulfillmentStatus.ReceivedBuyIn))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                "Không thể chuyển sang QC khi vẫn còn phụ tùng mua ngoài chưa xác nhận nhận hàng.");

        if (approvedLines.Any(li => li.LineItemType == LineItemType.Labor && li.LaborTaskStatus is not (LaborTaskStatus.Completed or LaborTaskStatus.QcVerified)))
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                "Không thể chuyển sang QC khi vẫn còn hạng mục công việc kỹ thuật chưa hoàn thành.");

        if (currentBay is not null && currentBay.CurrentRepairOrderId == Id)
        {
            currentBay.Release();
            ServiceBayId = null;
        }

        Status = RepairOrderStatus.QC;
        QcSubmittedAt = submittedAt;
        KanbanStage = KanbanStage.QualityCheck;
    }

    public void PassQc(Guid qcInspectorId, string? qcNote, DateTimeOffset completedAt)
    {
        if (Status != RepairOrderStatus.QC)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể nghiệm thu đạt QC khi RO đang ở trạng thái QC (hiện tại: {Status}).");

        if (qcInspectorId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Người kiểm tra QC không hợp lệ.", 400);

        var completedDate = DateOnly.FromDateTime(completedAt.UtcDateTime);
        foreach (var line in _lineItems.Where(li => li.ApprovalStatus == ApprovalStatus.Approved))
        {
            if (line.LineItemType == LineItemType.Labor && line.LaborTaskStatus == LaborTaskStatus.Completed)
            {
                line.MarkQcVerified();
            }
            else if (line.LineItemType is LineItemType.StockPart or LineItemType.BuyInPart)
            {
                line.SetWarrantyExpiry(completedDate);
            }
        }

        QcInspectorId = qcInspectorId;
        QcNote = string.IsNullOrWhiteSpace(qcNote) ? null : qcNote.Trim();
        Status = RepairOrderStatus.Completed;
        CompletedAt = completedAt;
        KanbanStage = KanbanStage.ReadyForPickup;
    }

    public void FailQc(
        Guid qcInspectorId,
        string qcNote,
        IReadOnlyCollection<Guid>? reworkLaborLineItemIds = null,
        ServiceBay? reworkBay = null)
    {
        if (Status != RepairOrderStatus.QC)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể đánh trượt QC khi RO đang ở trạng thái QC (hiện tại: {Status}).");

        if (qcInspectorId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Người kiểm tra QC không hợp lệ.", 400);

        if (string.IsNullOrWhiteSpace(qcNote))
            throw new DomainException(ErrorCodes.ValidationError, "Bắt buộc nhập ghi chú lỗi kỹ thuật (QcNote) khi đánh trượt QC.", 400);

        var approvedLabors = _lineItems
            .Where(li => li.LineItemType == LineItemType.Labor && li.ApprovalStatus == ApprovalStatus.Approved)
            .ToList();

        if (reworkLaborLineItemIds is { Count: > 0 })
        {
            var reworkSet = reworkLaborLineItemIds.ToHashSet();
            var matched = approvedLabors.Where(li => reworkSet.Contains(li.Id)).ToList();
            if (matched.Count == 0)
                throw new DomainException(ErrorCodes.ValidationError, "Danh sách công việc cần làm lại không hợp lệ.", 400);

            foreach (var labor in matched)
            {
                labor.MarkRework();
            }
        }
        else
        {
            foreach (var labor in approvedLabors)
            {
                labor.MarkRework();
            }
        }

        if (reworkBay is not null)
        {
            reworkBay.Occupy(Id);
            ServiceBayId = reworkBay.Id;
        }

        QcInspectorId = qcInspectorId;
        QcNote = qcNote.Trim();
        Status = RepairOrderStatus.InProgress;
        RefreshKanbanStage();
    }

    public Invoice CheckoutAndCreateInvoice(string invoiceNumber, Guid issuedByUserId, DateTimeOffset paidAt)
    {
        if (Status != RepairOrderStatus.Completed)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể quyết toán khi RO đang ở trạng thái Completed (hiện tại: {Status}).");

        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new DomainException(ErrorCodes.ValidationError, "Số hóa đơn không được để trống.", 400);

        if (issuedByUserId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Người xuất hóa đơn không hợp lệ.", 400);

        RecalculateTotals();

        var approvedLines = _lineItems
            .Where(li => li.ApprovalStatus == ApprovalStatus.Approved)
            .ToList();

        // FR-FIN-03: NetRevenueExclVat excludes VAT
        decimal netRevenueExclVat = approvedLines.Sum(x => x.NetAmount) - OrderDiscountAmount;

        decimal stockPartsCostTotal = approvedLines
            .Where(x => x.LineItemType == LineItemType.StockPart)
            .Sum(x => Math.Round(x.IssuedQty * x.UnitCostSnapshot, 0, MidpointRounding.AwayFromZero));

        decimal buyInPartsCostTotal = approvedLines
            .Where(x => x.LineItemType == LineItemType.BuyInPart)
            .Sum(x => Math.Round(x.Quantity * x.UnitCostSnapshot, 0, MidpointRounding.AwayFromZero));

        // FR-WS-02 & FR-FIN-03: Commission only accrues for Labor lines that passed QC (QcVerified)
        decimal technicianCommissionTotal = approvedLines
            .Where(x => x.LineItemType == LineItemType.Labor && x.LaborTaskStatus == LaborTaskStatus.QcVerified)
            .Sum(x => x.CommissionAmountSnapshot);

        var invoice = Invoice.CreateIssued(
            invoiceNumber,
            Id,
            CustomerId,
            SubtotalAmount,
            TotalDiscountAmount,
            netRevenueExclVat,
            VatAmount,
            GrandTotalAmount,
            stockPartsCostTotal,
            buyInPartsCostTotal,
            technicianCommissionTotal,
            issuedByUserId,
            paidAt);

        MarkPaid(paidAt);
        return invoice;
    }

    public void MarkPaid(DateTimeOffset paidAt)
    {
        if (Status != RepairOrderStatus.Completed)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể quyết toán sang Paid khi RO đang ở trạng thái Completed (hiện tại: {Status}).");

        Status = RepairOrderStatus.Paid;
        PaidAt = paidAt;
        KanbanStage = KanbanStage.Closed;
    }

    public void ReopenFromVoidedInvoice()
    {
        if (Status != RepairOrderStatus.Paid)
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                $"Chỉ có thể mở lại RO từ trạng thái Paid khi hủy hóa đơn (hiện tại: {Status}).");

        Status = RepairOrderStatus.Completed;
        PaidAt = null;
        KanbanStage = KanbanStage.ReadyForPickup;
    }

    public IReadOnlyList<StockReservationRelease> Cancel(string cancelReason, DateTimeOffset cancelledAt)
    {
        if (Status is RepairOrderStatus.InProgress or RepairOrderStatus.QC or RepairOrderStatus.Completed or RepairOrderStatus.Paid)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoCannotCancelAfterWorkStarted,
                $"Không thể hủy lệnh sửa chữa khi đã chuyển sang trạng thái '{Status}'.");
        }

        if (Status == RepairOrderStatus.Cancelled)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.RoInvalidStateTransition,
                "Lệnh sửa chữa đã được hủy trước đó.");
        }

        if (string.IsNullOrWhiteSpace(cancelReason) || cancelReason.Trim().Length < 5)
            throw new DomainException(ErrorCodes.ValidationError, "Lý do hủy lệnh sửa chữa bắt buộc tối thiểu 5 ký tự.", 400);

        if (Status == RepairOrderStatus.Approved)
        {
            bool hasDispatchedParts = _lineItems.Any(li =>
                li.ApprovalStatus == ApprovalStatus.Approved &&
                (li.IssuedQty > 0m || li.FulfillmentStatus is FulfillmentStatus.Issued or FulfillmentStatus.ReceivedBuyIn or FulfillmentStatus.ReturnPending));

            if (hasDispatchedParts)
            {
                throw DomainException.BusinessRule(
                    ErrorCodes.RoInvalidStateTransition,
                    "Không thể hủy trực tiếp RO vì đã có phụ tùng xuất kho hoặc đã nhận hàng mua ngoài.");
            }
        }

        var releases = _lineItems
            .Where(li => li.LineItemType == LineItemType.StockPart && li.PartId.HasValue && li.ReservedQty > 0m)
            .Select(li => new StockReservationRelease(li.PartId!.Value, li.Id, li.ReservedQty))
            .ToList();

        foreach (var revision in _quoteRevisions)
        {
            revision.Withdraw();
        }

        foreach (var line in _lineItems)
        {
            if (line.ApprovalStatus is ApprovalStatus.Pending or ApprovalStatus.Approved)
            {
                line.CancelOnRoCancel();
            }
        }

        Status = RepairOrderStatus.Cancelled;
        CancelledAt = cancelledAt;
        CancelReason = cancelReason.Trim();
        KanbanStage = KanbanStage.Closed;
        RecalculateTotals();

        return releases;
    }

    public void RecalculateTotals()
    {
        var activeLines = GetActiveLinesForTotals();

        SubtotalAmount = activeLines.Sum(x => x.GetGrossAmount());
        decimal lineDiscountsTotal = activeLines.Sum(x => x.DiscountAmount);
        decimal remainingAfterLine = SubtotalAmount - lineDiscountsTotal;
        OrderDiscountAmount = Math.Round(remainingAfterLine * (OrderDiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
        TotalDiscountAmount = lineDiscountsTotal + OrderDiscountAmount;

        if (OrderDiscountPercent == 0m)
        {
            VatAmount = activeLines.Sum(x => x.VatAmount);
        }
        else
        {
            decimal totalVat = 0m;
            foreach (var line in activeLines)
            {
                decimal lineOrderDiscount = Math.Round(line.NetAmount * (OrderDiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
                decimal netAfterOrder = Math.Max(0m, line.NetAmount - lineOrderDiscount);
                totalVat += Math.Round(netAfterOrder * (line.VatRate / 100m), 0, MidpointRounding.AwayFromZero);
            }
            VatAmount = totalVat;
        }

        decimal totalNetAfterAllDiscounts = remainingAfterLine - OrderDiscountAmount;
        GrandTotalAmount = totalNetAfterAllDiscounts + VatAmount;
    }

    public decimal GetEffectiveDiscountPercent()
    {
        if (SubtotalAmount == 0m)
            return 0m;

        return Math.Round((TotalDiscountAmount / SubtotalAmount) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public decimal CalculateNetProfitPreview()
    {
        var activeLines = GetActiveLinesForTotals();
        decimal netRevenueExclVat = activeLines.Sum(x => x.NetAmount) - OrderDiscountAmount;

        decimal stockCost = activeLines
            .Where(x => x.LineItemType == LineItemType.StockPart)
            .Sum(x =>
            {
                decimal qty = x.IssuedQty > 0m ? x.IssuedQty : x.Quantity;
                decimal cost = x.UnitCostSnapshot > 0m ? x.UnitCostSnapshot : x.EstimatedUnitCost;
                return Math.Round(qty * cost, 0, MidpointRounding.AwayFromZero);
            });

        decimal buyInCost = activeLines
            .Where(x => x.LineItemType == LineItemType.BuyInPart)
            .Sum(x =>
            {
                decimal cost = x.UnitCostSnapshot > 0m ? x.UnitCostSnapshot : x.EstimatedUnitCost;
                return Math.Round(x.Quantity * cost, 0, MidpointRounding.AwayFromZero);
            });

        decimal commission = activeLines
            .Where(x => x.LineItemType == LineItemType.Labor)
            .Sum(x => x.CommissionAmountSnapshot);

        return netRevenueExclVat - (stockCost + buyInCost) - commission;
    }

    public void RefreshKanbanStage()
    {
        switch (Status)
        {
            case RepairOrderStatus.Received:
                KanbanStage = KanbanStage.WaitingQuote;
                break;

            case RepairOrderStatus.Quoted:
                KanbanStage = KanbanStage.WaitingApproval;
                break;

            case RepairOrderStatus.Approved:
            case RepairOrderStatus.InProgress:
                if (_quoteRevisions.Any(r => r.IsSupplemental && r.Status == QuoteRevisionStatus.Sent))
                {
                    KanbanStage = KanbanStage.WaitingApproval;
                    break;
                }

                bool hasPendingParts = _lineItems.Any(li =>
                    li.ApprovalStatus == ApprovalStatus.Approved &&
                    li.FulfillmentStatus is FulfillmentStatus.Reserved
                        or FulfillmentStatus.Shortage
                        or FulfillmentStatus.OrderedBuyIn
                        or FulfillmentStatus.ReturnPending);

                KanbanStage = hasPendingParts ? KanbanStage.WaitingParts : KanbanStage.OnBay;
                break;

            case RepairOrderStatus.QC:
                KanbanStage = KanbanStage.QualityCheck;
                break;

            case RepairOrderStatus.Completed:
                KanbanStage = KanbanStage.ReadyForPickup;
                break;

            case RepairOrderStatus.Paid:
            case RepairOrderStatus.Cancelled:
            case RepairOrderStatus.Expired:
                KanbanStage = KanbanStage.Closed;
                break;
        }
    }

    private List<RoLineItem> GetActiveLinesForTotals()
    {
        if (Status == RepairOrderStatus.Cancelled)
            return [];

        if (Status is RepairOrderStatus.Received or RepairOrderStatus.Quoted or RepairOrderStatus.Expired)
        {
            var validRevisionIds = _quoteRevisions
                .Where(r => r.Status is QuoteRevisionStatus.Draft or QuoteRevisionStatus.Sent or QuoteRevisionStatus.Approved)
                .Select(r => r.Id)
                .ToHashSet();

            return _lineItems
                .Where(li => validRevisionIds.Contains(li.QuoteRevisionId) &&
                             li.ApprovalStatus is ApprovalStatus.Pending or ApprovalStatus.Approved)
                .ToList();
        }

        return _lineItems
            .Where(li => li.ApprovalStatus == ApprovalStatus.Approved)
            .ToList();
    }
}
