using FluentAssertions;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.UnitTests;

public class RepairOrderStateMachineTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private static (RepairOrder Ro, Guid PartId, Guid SupplierId, Guid TechId, ServiceBay Bay) CreateReceivedRoWithRefs()
    {
        var ro = RepairOrder.CreateReceived(
            "RO-202612-0001",
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            50_000,
            75,
            "Kiểm tra phanh trước và bảo dưỡng 50.000km",
            BaseTime);

        return (
            ro,
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            ServiceBay.Create("BAY-01", "Cầu nâng 1", BayType.GeneralRepair, 1));
    }

    private static List<RoLineItem> BuildSampleLines(
        Guid roId,
        Guid revId,
        Guid partId,
        Guid supplierId,
        Guid techId,
        bool includePart = true,
        bool includeBuyIn = true,
        bool includeLabor = true,
        bool isMandatory = false)
    {
        var lines = new List<RoLineItem>();
        if (includePart)
        {
            lines.Add(RoLineItem.CreateStockPart(
                roId, revId, partId, "PT-001", "Má phanh trước", "Bộ",
                1m, 1_100_000m, 1_800_000m, 0m, 10m,
                DviRiskLevel.Red, isMandatory, 12, 20_000, "Mòn sát cốt", BaseTime));
        }
        if (includeBuyIn)
        {
            lines.Add(RoLineItem.CreateBuyInPart(
                roId, revId, supplierId, "BUY-001", "Cảm biến ABS", "Cái",
                1m, 750_000m, 1_200_000m, 0m, 10m,
                DviRiskLevel.Yellow, false, 6, 10_000, null, BaseTime));
        }
        if (includeLabor)
        {
            lines.Add(RoLineItem.CreateLabor(
                roId, revId, techId, "DV-001", "Công thay phanh & cảm biến", "Công",
                1m, 500_000m, 0m, 8m, 12m,
                DviRiskLevel.Red, false, false, null, BaseTime));
        }
        return lines;
    }

    [Fact]
    public void HappyPath_FullNineStateLifecycle_ShouldTransitionAndUpdateKanbanAndWarranty()
    {
        var (ro, partId, supplierId, techId, bay) = CreateReceivedRoWithRefs();
        ro.Status.Should().Be(RepairOrderStatus.Received);
        ro.KanbanStage.Should().Be(KanbanStage.WaitingQuote);

        ro.SaveQuoteDraft("Mòn má phanh trước", 0m,
            revId => BuildSampleLines(ro.Id, revId, partId, supplierId, techId), BaseTime);

        var (_, hash1) = MagicLinkTokenGenerator.Generate();
        var rev1 = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash1, BaseTime.AddMinutes(10));
        ro.Status.Should().Be(RepairOrderStatus.Quoted);
        ro.KanbanStage.Should().Be(KanbanStage.WaitingApproval);

        var allIds = ro.LineItems.Select(x => x.Id).ToList();
        ro.ApproveQuoteRevision(rev1.Id, allIds, li => li.Quantity, BaseTime.AddMinutes(20));
        ro.Status.Should().Be(RepairOrderStatus.Approved);
        ro.KanbanStage.Should().Be(KanbanStage.WaitingParts);

        ro.AssignBayAndStart(bay, BaseTime.AddMinutes(30));
        ro.Status.Should().Be(RepairOrderStatus.InProgress);
        bay.Status.Should().Be(BayStatus.Occupied);
        bay.CurrentRepairOrderId.Should().Be(ro.Id);

        var stockLine = ro.LineItems.Single(x => x.LineItemType == LineItemType.StockPart);
        stockLine.MarkIssued(1m, 1_100_000m);

        var buyInLine = ro.LineItems.Single(x => x.LineItemType == LineItemType.BuyInPart);
        buyInLine.MarkBuyInReceived(740_000m);

        var laborLine = ro.LineItems.Single(x => x.LineItemType == LineItemType.Labor);
        ro.StartLaborTask(laborLine.Id, BaseTime.AddMinutes(40));
        ro.CompleteLaborTask(laborLine.Id, BaseTime.AddHours(2));
        ro.RefreshKanbanStage();
        ro.KanbanStage.Should().Be(KanbanStage.OnBay);

        ro.SubmitForQc(bay, BaseTime.AddHours(2).AddMinutes(10));
        ro.Status.Should().Be(RepairOrderStatus.QC);
        ro.KanbanStage.Should().Be(KanbanStage.QualityCheck);
        bay.Status.Should().Be(BayStatus.Available);
        bay.CurrentRepairOrderId.Should().BeNull();

        var completedAt = BaseTime.AddHours(3);
        ro.PassQc(UuidV7.NewGuid(completedAt), "Đạt tiêu chuẩn vận hành", completedAt);
        ro.Status.Should().Be(RepairOrderStatus.Completed);
        ro.KanbanStage.Should().Be(KanbanStage.ReadyForPickup);
        laborLine.LaborTaskStatus.Should().Be(LaborTaskStatus.QcVerified);
        stockLine.WarrantyExpiresAt.Should().Be(DateOnly.FromDateTime(completedAt.UtcDateTime).AddMonths(12));

        ro.MarkPaid(completedAt.AddMinutes(30));
        ro.Status.Should().Be(RepairOrderStatus.Paid);
        ro.KanbanStage.Should().Be(KanbanStage.Closed);

        ro.ReopenFromVoidedInvoice();
        ro.Status.Should().Be(RepairOrderStatus.Completed);
        ro.KanbanStage.Should().Be(KanbanStage.ReadyForPickup);
    }

    [Theory]
    [InlineData("Received->Approved")]
    [InlineData("Received->InProgress")]
    [InlineData("Quoted->InProgress")]
    [InlineData("Quoted->QC")]
    [InlineData("Approved->QC")]
    [InlineData("InProgress->Completed")]
    [InlineData("QC->Paid")]
    public void IllegalSkipTransitions_ShouldThrowRoInvalidStateTransition(string transition)
    {
        var (ro, partId, supplierId, techId, bay) = CreateReceivedRoWithRefs();
        Guid revId = Guid.Empty;

        if (transition != "Received->Approved" && transition != "Received->InProgress")
        {
            ro.SaveQuoteDraft(null, 0m, r =>
            {
                revId = r;
                return BuildSampleLines(ro.Id, r, partId, supplierId, techId, includeBuyIn: false, includeLabor: false);
            }, BaseTime);
            var (_, hash) = MagicLinkTokenGenerator.Generate();
            ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        }

        Action act = transition switch
        {
            "Received->Approved" => () => ro.ApproveQuoteRevision(Guid.NewGuid(), [Guid.NewGuid()], _ => 0m, BaseTime),
            "Received->InProgress" => () => ro.AssignBayAndStart(bay, BaseTime),
            "Quoted->InProgress" => () => ro.AssignBayAndStart(bay, BaseTime),
            "Quoted->QC" => () => ro.SubmitForQc(null, BaseTime),
            "Approved->QC" => () =>
            {
                ro.ApproveQuoteRevision(revId, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));
                ro.SubmitForQc(null, BaseTime.AddMinutes(15));
            }
            ,
            "InProgress->Completed" => () =>
            {
                ro.ApproveQuoteRevision(revId, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));
                ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));
                ro.PassQc(UuidV7.NewGuid(BaseTime), null, BaseTime.AddMinutes(20));
            }
            ,
            "QC->Paid" => () =>
            {
                ro.ApproveQuoteRevision(revId, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));
                ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));
                ro.LineItems.Single().MarkIssued(1m, 1_100_000m);
                ro.SubmitForQc(bay, BaseTime.AddMinutes(20));
                ro.MarkPaid(BaseTime.AddMinutes(25));
            }
            ,
            _ => throw new InvalidOperationException()
        };

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.RoInvalidStateTransition && ex.StatusCode == 422);
    }

    [Theory]
    [InlineData(RepairOrderStatus.InProgress)]
    [InlineData(RepairOrderStatus.QC)]
    [InlineData(RepairOrderStatus.Completed)]
    [InlineData(RepairOrderStatus.Paid)]
    public void Cancel_AfterWorkStarted_ShouldThrowRoCannotCancelAfterWorkStarted(RepairOrderStatus targetStatus)
    {
        var (ro, partId, supplierId, techId, bay) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, supplierId, techId, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));
        ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));

        if (targetStatus is RepairOrderStatus.QC or RepairOrderStatus.Completed or RepairOrderStatus.Paid)
        {
            ro.LineItems.Single().MarkIssued(1m, 1_100_000m);
            ro.SubmitForQc(bay, BaseTime.AddMinutes(20));
        }

        if (targetStatus is RepairOrderStatus.Completed or RepairOrderStatus.Paid)
        {
            ro.PassQc(UuidV7.NewGuid(BaseTime), null, BaseTime.AddMinutes(30));
        }

        if (targetStatus == RepairOrderStatus.Paid)
        {
            ro.MarkPaid(BaseTime.AddMinutes(40));
        }

        Action act = () => ro.Cancel("Khách đổi ý không sửa nữa", BaseTime.AddHours(1));

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.RoCannotCancelAfterWorkStarted && ex.StatusCode == 422);
    }

    [Fact]
    public void Cancel_AtApprovedWithoutIssuedParts_ShouldReturnReservationsAndWithdraw()
    {
        var (ro, partId, _, _, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));

        var releases = ro.Cancel("Khách có việc gấp phải đi công tác", BaseTime.AddMinutes(20));

        ro.Status.Should().Be(RepairOrderStatus.Cancelled);
        ro.KanbanStage.Should().Be(KanbanStage.Closed);
        ro.GrandTotalAmount.Should().Be(0m);
        releases.Should().ContainSingle();
        releases[0].PartId.Should().Be(partId);
        releases[0].ReleasedQty.Should().Be(1m);
    }

    [Fact]
    public void Cancel_AtApprovedWithAlreadyIssuedPart_ShouldThrowRoInvalidStateTransition()
    {
        var (ro, partId, _, _, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));
        ro.LineItems.Single().MarkIssued(1m, 1_100_000m);

        Action act = () => ro.Cancel("Khách hủy sau khi thủ kho đã xuất đồ", BaseTime.AddMinutes(20));

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.RoInvalidStateTransition);
    }

    [Fact]
    public void Cancel_AtQuoted_ShouldWithdrawTokenAndCloseRo()
    {
        var (ro, partId, _, _, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));

        var releases = ro.Cancel("Giá cao hơn ngân sách dự kiến", BaseTime.AddMinutes(10));

        releases.Should().BeEmpty();
        ro.Status.Should().Be(RepairOrderStatus.Cancelled);
        rev.Status.Should().Be(QuoteRevisionStatus.Withdrawn);
        rev.TokenHash.Should().BeNull();
    }

    [Fact]
    public void ExpireAndReQuote_ShouldTransitionQuotedToExpiredAndBackToQuotedWithRevision2()
    {
        var (ro, partId, _, _, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash1) = MagicLinkTokenGenerator.Generate();
        var rev1 = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash1, BaseTime);

        ro.ExpireQuote(BaseTime.AddDays(7).AddMinutes(1));
        ro.Status.Should().Be(RepairOrderStatus.Expired);
        ro.KanbanStage.Should().Be(KanbanStage.Closed);
        rev1.Status.Should().Be(QuoteRevisionStatus.Expired);
        rev1.TokenHash.Should().BeNull();

        var (rev2, isNew, _) = ro.SaveQuoteDraft("Cập nhật lại báo giá sau 7 ngày", 0m,
            r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false),
            BaseTime.AddDays(8));
        isNew.Should().BeTrue();
        rev2.RevisionNumber.Should().Be(2);

        var (_, hash2) = MagicLinkTokenGenerator.Generate();
        ro.SendInitialQuote(UserRole.ServiceAdvisor, hash2, BaseTime.AddDays(8).AddMinutes(5));
        ro.Status.Should().Be(RepairOrderStatus.Quoted);
        ro.KanbanStage.Should().Be(KanbanStage.WaitingApproval);
    }

    [Fact]
    public void SupplementalQuote_WhileInProgress_ShouldBlockQcUntilApprovedOrDeclined()
    {
        var (ro, partId, _, techId, bay) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, techId, includeBuyIn: false), BaseTime);
        var (_, hash1) = MagicLinkTokenGenerator.Generate();
        var rev1 = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash1, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev1.Id, ro.LineItems.Select(l => l.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));
        ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));

        ro.LineItems.Single(x => x.LineItemType == LineItemType.StockPart).MarkIssued(1m, 1_100_000m);
        var laborV1 = ro.LineItems.Single(x => x.LineItemType == LineItemType.Labor);
        ro.StartLaborTask(laborV1.Id, BaseTime.AddMinutes(20));
        ro.CompleteLaborTask(laborV1.Id, BaseTime.AddMinutes(40));

        // Create Supplemental Quote v2 while InProgress
        var (_, hash2) = MagicLinkTokenGenerator.Generate();
        var (rev2, addedLines) = ro.CreateAndSendSupplementalQuote(
            UserRole.ServiceAdvisor,
            revId =>
            [
                RoLineItem.CreateLabor(ro.Id, revId, techId, "DV-SUP", "Vệ sinh họng ga phát sinh", "Công", 1m, 300_000m, 0m, 8m, 12m, DviRiskLevel.Yellow, false, false, null, BaseTime.AddMinutes(45))
            ],
            hash2,
            BaseTime.AddMinutes(45));

        ro.Status.Should().Be(RepairOrderStatus.InProgress);
        ro.KanbanStage.Should().Be(KanbanStage.WaitingApproval);
        rev2.RevisionNumber.Should().Be(2);
        rev2.IsSupplemental.Should().BeTrue();

        // Must block SubmitForQc while v2 is Sent
        Action blockedQc = () => ro.SubmitForQc(bay, BaseTime.AddMinutes(50));
        blockedQc.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.RoInvalidStateTransition);

        // Decline v2 -> zero v2 amount, unblock QC immediately
        ro.DeclineQuoteRevision(rev2.Id, BaseTime.AddMinutes(55), "Khách từ chối làm phát sinh");
        addedLines[0].ApprovalStatus.Should().Be(ApprovalStatus.Declined);
        addedLines[0].TotalAmount.Should().Be(0m);
        ro.Status.Should().Be(RepairOrderStatus.InProgress);

        ro.SubmitForQc(bay, BaseTime.AddMinutes(60));
        ro.Status.Should().Be(RepairOrderStatus.QC);
    }

    [Fact]
    public void SubmitForQc_ShouldBeBlockedIfStockPartShortageOrReturnPendingOrBuyInUnreceivedOrLaborIncomplete()
    {
        var (ro, partId, supplierId, techId, bay) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, supplierId, techId), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), _ => 0m, BaseTime.AddMinutes(10)); // StockPart in Shortage
        ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));

        Action failShortage = () => ro.SubmitForQc(bay, BaseTime.AddMinutes(20));
        failShortage.Should().Throw<DomainException>().Where(e => e.ErrorCode == ErrorCodes.RoInvalidStateTransition);

        // Issue stock part, then request return -> ReturnPending must still block QC
        var stockLine = ro.LineItems.Single(x => x.LineItemType == LineItemType.StockPart);
        stockLine.MarkIssued(1m, 1_100_000m);
        stockLine.RequestReturn();
        Action failReturnPending = () => ro.SubmitForQc(bay, BaseTime.AddMinutes(25));
        failReturnPending.Should().Throw<DomainException>().Where(e => e.ErrorCode == ErrorCodes.RoInvalidStateTransition);

        // Confirm return (now cancelled), still blocked by BuyInPart OrderedBuyIn
        stockLine.ConfirmReturn();
        Action failBuyIn = () => ro.SubmitForQc(bay, BaseTime.AddMinutes(30));
        failBuyIn.Should().Throw<DomainException>().Where(e => e.ErrorCode == ErrorCodes.RoInvalidStateTransition);

        // Receive BuyInPart, still blocked by Labor Assigned
        ro.LineItems.Single(x => x.LineItemType == LineItemType.BuyInPart).MarkBuyInReceived();
        Action failLabor = () => ro.SubmitForQc(bay, BaseTime.AddMinutes(35));
        failLabor.Should().Throw<DomainException>().Where(e => e.ErrorCode == ErrorCodes.RoInvalidStateTransition);

        // Complete labor -> now SubmitForQc succeeds
        var labor = ro.LineItems.Single(x => x.LineItemType == LineItemType.Labor);
        ro.StartLaborTask(labor.Id, BaseTime.AddMinutes(40));
        ro.CompleteLaborTask(labor.Id, BaseTime.AddMinutes(50));
        ro.SubmitForQc(bay, BaseTime.AddMinutes(55));
        ro.Status.Should().Be(RepairOrderStatus.QC);
    }

    [Fact]
    public void QcFail_ShouldReturnToInProgressAndMarkLaborRework()
    {
        var (ro, _, _, techId, bay) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, Guid.Empty, Guid.Empty, techId, includePart: false, includeBuyIn: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), _ => 0m, BaseTime.AddMinutes(10));
        ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));

        var labor = ro.LineItems.Single();
        ro.StartLaborTask(labor.Id, BaseTime.AddMinutes(20));
        ro.CompleteLaborTask(labor.Id, BaseTime.AddMinutes(30));
        ro.SubmitForQc(bay, BaseTime.AddMinutes(35));

        ro.FailQc(UuidV7.NewGuid(BaseTime), "Phanh vẫn còn tiếng kêu rít khi thử đường");
        ro.Status.Should().Be(RepairOrderStatus.InProgress);
        ro.KanbanStage.Should().Be(KanbanStage.OnBay);
        labor.LaborTaskStatus.Should().Be(LaborTaskStatus.Rework);

        // Mechanic can restart from Rework -> InProgress -> Completed -> PassQc
        ro.StartLaborTask(labor.Id, BaseTime.AddMinutes(40));
        ro.CompleteLaborTask(labor.Id, BaseTime.AddMinutes(50));
        ro.SubmitForQc(null, BaseTime.AddMinutes(55));
        ro.PassQc(UuidV7.NewGuid(BaseTime), "Đã hết tiếng kêu", BaseTime.AddHours(1));
        ro.Status.Should().Be(RepairOrderStatus.Completed);
        labor.LaborTaskStatus.Should().Be(LaborTaskStatus.QcVerified);
    }

    [Fact]
    public void ApproveQuoteRevision_OmittingMandatoryItem_ShouldThrowMandatoryItemCannotDecline()
    {
        var (ro, partId, _, techId, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, techId, includeBuyIn: false, isMandatory: true), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));

        var onlyLaborId = ro.LineItems.Where(x => x.LineItemType == LineItemType.Labor).Select(x => x.Id).ToList();
        Action act = () => ro.ApproveQuoteRevision(rev.Id, onlyLaborId, _ => 0m, BaseTime.AddMinutes(10));

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.MandatoryItemCannotDecline && ex.StatusCode == 422);
    }

    [Fact]
    public void ApproveQuoteRevision_After7Days_ShouldThrowDviQuoteExpired()
    {
        var (ro, partId, _, _, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime);

        Action act = () => ro.ApproveQuoteRevision(
            rev.Id,
            ro.LineItems.Select(x => x.Id).ToList(),
            l => l.Quantity,
            BaseTime.AddDays(7).AddSeconds(1));

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.DviQuoteExpired && ex.StatusCode == 422);
    }

    [Fact]
    public void AssignBayAndStart_WhenBayOccupied_ShouldThrowBayAlreadyOccupied()
    {
        var (ro, partId, _, _, bay) = CreateReceivedRoWithRefs();
        bay.Occupy(UuidV7.NewGuid(BaseTime));

        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, partId, Guid.Empty, Guid.Empty, includeBuyIn: false, includeLabor: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(x => x.Id).ToList(), l => l.Quantity, BaseTime.AddMinutes(10));

        Action act = () => ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.BayAlreadyOccupied && ex.StatusCode == 409);
    }

    [Fact]
    public void FailQc_WithoutBay_ThenReassignBayWhileInProgress_ShouldOccupyBaySuccessfully()
    {
        var (ro, _, _, techId, bay1) = CreateReceivedRoWithRefs();
        var bay2 = ServiceBay.Create("BAY-02", "Cầu nâng 2", BayType.GeneralRepair, 2);

        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, Guid.Empty, Guid.Empty, techId, includePart: false, includeBuyIn: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), _ => 0m, BaseTime.AddMinutes(10));
        ro.AssignBayAndStart(bay1, BaseTime.AddMinutes(15));

        var labor = ro.LineItems.Single();
        ro.StartLaborTask(labor.Id, BaseTime.AddMinutes(20));
        ro.CompleteLaborTask(labor.Id, BaseTime.AddMinutes(30));
        ro.SubmitForQc(bay1, BaseTime.AddMinutes(35));
        ro.ServiceBayId.Should().BeNull();

        ro.FailQc(UuidV7.NewGuid(BaseTime), "Cần chỉnh lại độ chụm");
        ro.Status.Should().Be(RepairOrderStatus.InProgress);
        ro.ServiceBayId.Should().BeNull();

        ro.AssignBayAndStart(bay2, BaseTime.AddMinutes(40));
        ro.ServiceBayId.Should().Be(bay2.Id);
        bay2.Status.Should().Be(BayStatus.Occupied);
        bay2.CurrentRepairOrderId.Should().Be(ro.Id);
    }

    [Fact]
    public void FailQc_WithOptionalReworkBay_ShouldOccupyBayImmediately()
    {
        var (ro, _, _, techId, bay1) = CreateReceivedRoWithRefs();
        var bay2 = ServiceBay.Create("BAY-02", "Cầu nâng 2", BayType.GeneralRepair, 2);

        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, Guid.Empty, Guid.Empty, techId, includePart: false, includeBuyIn: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), _ => 0m, BaseTime.AddMinutes(10));
        ro.AssignBayAndStart(bay1, BaseTime.AddMinutes(15));

        var labor = ro.LineItems.Single();
        ro.StartLaborTask(labor.Id, BaseTime.AddMinutes(20));
        ro.CompleteLaborTask(labor.Id, BaseTime.AddMinutes(30));
        ro.SubmitForQc(bay1, BaseTime.AddMinutes(35));

        ro.FailQc(UuidV7.NewGuid(BaseTime), "Cần xử lý lại trên cầu nâng 2", reworkBay: bay2);
        ro.Status.Should().Be(RepairOrderStatus.InProgress);
        ro.ServiceBayId.Should().Be(bay2.Id);
        bay2.Status.Should().Be(BayStatus.Occupied);
        bay2.CurrentRepairOrderId.Should().Be(ro.Id);
    }

    [Fact]
    public void AssignBayAndStart_WhenInProgressAndBayAlreadyAssigned_ShouldThrowRoInvalidStateTransition()
    {
        var (ro, _, _, techId, bay1) = CreateReceivedRoWithRefs();
        var bay2 = ServiceBay.Create("BAY-02", "Cầu nâng 2", BayType.GeneralRepair, 2);

        ro.SaveQuoteDraft(null, 0m, r => BuildSampleLines(ro.Id, r, Guid.Empty, Guid.Empty, techId, includePart: false, includeBuyIn: false), BaseTime);
        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), _ => 0m, BaseTime.AddMinutes(10));
        ro.AssignBayAndStart(bay1, BaseTime.AddMinutes(15));

        Action act = () => ro.AssignBayAndStart(bay2, BaseTime.AddMinutes(20));
        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.RoInvalidStateTransition && ex.StatusCode == 422);
    }

    [Fact]
    public void ApproveQuoteRevision_PartialReserve_ShouldMarkShortageAndStillApproveRo()
    {
        var (ro, partId, _, _, _) = CreateReceivedRoWithRefs();
        ro.SaveQuoteDraft(null, 0m, r =>
        [
            RoLineItem.CreateStockPart(
                ro.Id, r, partId, "PT-001", "Bugi", "Cái",
                4m, 200_000m, 320_000m, 0m, 10m,
                DviRiskLevel.Red, true, 12, 20_000, null, BaseTime)
        ], BaseTime);

        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));

        ro.ApproveQuoteRevision(rev.Id, ro.LineItems.Select(l => l.Id).ToList(), _ => 1m, BaseTime.AddMinutes(10));

        ro.Status.Should().Be(RepairOrderStatus.Approved);
        ro.KanbanStage.Should().Be(KanbanStage.WaitingParts);
        var line = ro.LineItems.Single();
        line.ReservedQty.Should().Be(1m);
        line.FulfillmentStatus.Should().Be(FulfillmentStatus.Shortage);
    }
}
