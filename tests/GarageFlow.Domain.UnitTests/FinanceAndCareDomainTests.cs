using FluentAssertions;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.UnitTests;

public class FinanceAndCareDomainTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static (RepairOrder Ro, Guid TechId) CreateCompletedRoWithVerifiedAndUnverifiedLabor()
    {
        Guid techId = UuidV7.NewGuid(BaseTime);
        Guid bayId = UuidV7.NewGuid(BaseTime);
        var bay = ServiceBay.Create("BAY-TEST", "Cầu nâng Test", BayType.GeneralRepair, 1);

        var ro = RepairOrder.CreateReceived(
            "RO-202612-0901",
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            50_000,
            60,
            "Kiểm tra phanh & thay nhớt",
            BaseTime);

        var part = Part.Create("PT-UNIT-FIN", "Lọc nhớt", "Lọc", "Cái", 300_000m, 10m, 2m);
        part.ReceivePurchase(5m, 180_000m);

        ro.SaveQuoteDraft(null, 0m, revId =>
        [
            RoLineItem.CreateStockPart(
                ro.Id, revId, part.Id, part.Sku, part.Name, part.Unit,
                2m, part.WeightedAvgCost, 300_000m, 0m, 10m,
                DviRiskLevel.Yellow, false, 6, 10_000, null, BaseTime),
            RoLineItem.CreateBuyInPart(
                ro.Id, revId, UuidV7.NewGuid(BaseTime), "BUY-UNIT", "Cảm biến ABS", "Cái",
                1m, 500_000m, 800_000m, 0m, 10m,
                DviRiskLevel.Red, true, 12, 20_000, null, BaseTime),
            RoLineItem.CreateLabor(
                ro.Id, revId, techId, "DV-UNIT-1", "Thay lọc & cảm biến", "Công",
                1m, 1_000_000m, 0m, 8m, 12m,
                DviRiskLevel.Yellow, false, false, null, BaseTime),
            RoLineItem.CreateLabor(
                ro.Id, revId, techId, "DV-UNIT-FREE", "Bảo hành chỉnh lại", "Công",
                1m, 500_000m, 0m, 8m, 12m,
                DviRiskLevel.Green, false, isWarrantyRework: true, null, BaseTime)
        ], BaseTime);

        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));
        var lineIds = ro.LineItems.Select(l => l.Id).ToList();

        ro.ApproveQuoteRevision(rev.Id, lineIds, l =>
        {
            part.Reserve(l.Quantity);
            return l.Quantity;
        }, BaseTime.AddMinutes(10));

        ro.AssignBayAndStart(bay, BaseTime.AddMinutes(15));

        var stockLine = ro.LineItems.Single(l => l.LineItemType == LineItemType.StockPart);
        decimal lockedCost = part.Issue(stockLine.Quantity, stockLine.ReservedQty);
        stockLine.MarkIssued(stockLine.Quantity, lockedCost);

        var buyInLine = ro.LineItems.Single(l => l.LineItemType == LineItemType.BuyInPart);
        buyInLine.MarkBuyInReceived(550_000m);

        foreach (var labor in ro.LineItems.Where(l => l.LineItemType == LineItemType.Labor))
        {
            ro.StartLaborTask(labor.Id, BaseTime.AddMinutes(20));
            ro.CompleteLaborTask(labor.Id, BaseTime.AddMinutes(40));
        }

        ro.SubmitForQc(bay, BaseTime.AddMinutes(45));
        ro.PassQc(UuidV7.NewGuid(BaseTime), "Đạt QC", BaseTime.AddMinutes(50));

        _ = bayId;
        return (ro, techId);
    }

    [Fact]
    public void RepairOrder_CheckoutAndCreateInvoice_ShouldCalculateExactNetProfitAndTransitionToPaid()
    {
        var (ro, _) = CreateCompletedRoWithVerifiedAndUnverifiedLabor();
        Guid cashierId = UuidV7.NewGuid(BaseTime);

        // NetRevenueExclVat = 600,000 + 800,000 + 1,000,000 + 500,000 = 2,900,000
        // VAT = 60,000 + 80,000 + 80,000 + 40,000 = 260,000; GrandTotal = 3,160,000
        // StockCost = 2 * 180,000 = 360,000; BuyInCost = 1 * 550,000 = 550,000
        // TechCommission = 12% of 1,000,000 (120,000) + 0 (warranty rework) = 120,000
        // NetProfit = 2,900,000 - (360,000 + 550,000) - 120,000 = 1,870,000
        var invoice = ro.CheckoutAndCreateInvoice("INV-202612-0001", cashierId, BaseTime.AddHours(1));

        ro.Status.Should().Be(RepairOrderStatus.Paid);
        ro.KanbanStage.Should().Be(KanbanStage.Closed);
        invoice.Status.Should().Be(InvoiceStatus.Issued);
        invoice.NetRevenueExclVat.Should().Be(2_900_000m);
        invoice.VatTotal.Should().Be(260_000m);
        invoice.GrandTotalInclVat.Should().Be(3_160_000m);
        invoice.StockPartsCostTotal.Should().Be(360_000m);
        invoice.BuyInPartsCostTotal.Should().Be(550_000m);
        invoice.TechnicianCommissionTotal.Should().Be(120_000m);
        invoice.NetProfitSnapshot.Should().Be(1_870_000m);

        // Unbalanced allocation must throw
        invoice.AddAllocation(PaymentAllocation.Create(
            invoice.Id, PayerType.VehicleOwner, ro.CustomerId, PaymentMethod.Cash, 3_000_000m, cashierId, BaseTime.AddHours(1)));
        Action checkBalance = () => invoice.EnsureAllocationsBalanced();
        checkBalance.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.InvalidDomainOperation && ex.StatusCode == 422);
    }

    [Fact]
    public void Invoice_Void_ShouldRequireValidReasonAndReopenRo()
    {
        var (ro, _) = CreateCompletedRoWithVerifiedAndUnverifiedLabor();
        var invoice = ro.CheckoutAndCreateInvoice("INV-202612-0002", UuidV7.NewGuid(BaseTime), BaseTime.AddHours(1));

        Action shortReason = () => invoice.Void(UuidV7.NewGuid(BaseTime), "abc", BaseTime.AddHours(2));
        shortReason.Should().Throw<DomainException>().Where(e => e.StatusCode == 400);

        Guid adminId = UuidV7.NewGuid(BaseTime);
        invoice.Void(adminId, "Nhập nhầm nguồn thanh toán bảo hiểm", BaseTime.AddHours(2));
        ro.ReopenFromVoidedInvoice();

        invoice.Status.Should().Be(InvoiceStatus.Voided);
        invoice.VoidedByAdminId.Should().Be(adminId);
        ro.Status.Should().Be(RepairOrderStatus.Completed);
        ro.KanbanStage.Should().Be(KanbanStage.ReadyForPickup);
        ro.PaidAt.Should().BeNull();
    }

    [Fact]
    public void AccountsReceivableAndPayable_CollectionWriteOffAndPayment_ShouldMaintainBalances()
    {
        var ar = AccountsReceivable.Create(
            "AR-202612-0001",
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            2_000_000m,
            DateOnly.FromDateTime(BaseTime.AddDays(30).UtcDateTime),
            BaseTime);

        ar.RecordCollection(800_000m);
        ar.Status.Should().Be(DebtStatus.Partial);
        ar.PaidAmount.Should().Be(800_000m);
        ar.RemainingAmount.Should().Be(1_200_000m);

        ar.RecordClaimWriteOff(500_000m);
        ar.Status.Should().Be(DebtStatus.Partial);
        ar.WriteOffAmount.Should().Be(500_000m);
        ar.RemainingAmount.Should().Be(700_000m);

        Action overCollect = () => ar.RecordCollection(800_000m);
        overCollect.Should().Throw<DomainException>().Where(e => e.StatusCode == 422);

        ar.RecordCollection(700_000m);
        ar.Status.Should().Be(DebtStatus.Paid);
        ar.RemainingAmount.Should().Be(0m);

        var ap = AccountsPayable.Create(
            "AP-202612-0001",
            UuidV7.NewGuid(BaseTime),
            PayableSourceType.PurchaseReceipt,
            UuidV7.NewGuid(BaseTime),
            null,
            null,
            1_500_000m,
            DateOnly.FromDateTime(BaseTime.AddDays(30).UtcDateTime),
            BaseTime);

        ap.RecordPayment(500_000m);
        ap.Status.Should().Be(DebtStatus.Partial);
        ap.RemainingAmount.Should().Be(1_000_000m);

        ap.RecordPayment(1_000_000m);
        ap.Status.Should().Be(DebtStatus.Paid);
        ap.RemainingAmount.Should().Be(0m);
    }

    [Fact]
    public void RepairOrder_ExpireQuoteRevision_ShouldHandleBothInitialAndSupplemental()
    {
        var ro = RepairOrder.CreateReceived(
            "RO-202612-0902",
            UuidV7.NewGuid(),
            UuidV7.NewGuid(),
            UuidV7.NewGuid(),
            10_000,
            50,
            "Kiểm tra định kỳ",
            BaseTime);

        ro.SaveQuoteDraft(null, 0m, revId =>
        [
            RoLineItem.CreateLabor(ro.Id, revId, null, "DV-01", "Kiểm tra", "Công",
                1m, 500_000m, 0m, 8m, 0m, DviRiskLevel.Yellow, false, false, null, BaseTime)
        ], BaseTime);

        var (_, hash1) = MagicLinkTokenGenerator.Generate();
        var rev1 = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash1, BaseTime);

        ro.ExpireQuoteRevision(rev1.Id, BaseTime.AddDays(7).AddMinutes(1));
        ro.Status.Should().Be(RepairOrderStatus.Expired);
        ro.KanbanStage.Should().Be(KanbanStage.Closed);
        rev1.Status.Should().Be(QuoteRevisionStatus.Expired);
        ro.GrandTotalAmount.Should().Be(0m);

        // Resend v2 & approve, start work, then expire supplemental v3 without closing RO
        ro.SaveQuoteDraft(null, 0m, revId =>
        [
            RoLineItem.CreateLabor(ro.Id, revId, null, "DV-01", "Kiểm tra", "Công",
                1m, 500_000m, 0m, 8m, 0m, DviRiskLevel.Yellow, false, false, null, BaseTime.AddDays(8))
        ], BaseTime.AddDays(8));

        var (_, hash2) = MagicLinkTokenGenerator.Generate();
        var rev2 = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash2, BaseTime.AddDays(8));
        var rev2LineIds = ro.LineItems.Where(l => l.QuoteRevisionId == rev2.Id).Select(l => l.Id).ToList();
        ro.ApproveQuoteRevision(rev2.Id, rev2LineIds, _ => 0m, BaseTime.AddDays(8).AddMinutes(10));

        var bay = ServiceBay.Create("BAY-EXP", "Cầu nâng", BayType.QuickService, 1);
        ro.AssignBayAndStart(bay, BaseTime.AddDays(8).AddMinutes(20));

        var (_, hash3) = MagicLinkTokenGenerator.Generate();
        var (supRev, _) = ro.CreateAndSendSupplementalQuote(
            UserRole.ServiceAdvisor,
            revId =>
            [
                RoLineItem.CreateLabor(ro.Id, revId, null, "DV-SUP", "Phát sinh", "Công",
                    1m, 300_000m, 0m, 8m, 0m, DviRiskLevel.Red, false, false, null, BaseTime.AddDays(8).AddMinutes(30))
            ],
            hash3,
            BaseTime.AddDays(8).AddMinutes(30));

        ro.KanbanStage.Should().Be(KanbanStage.WaitingApproval);

        ro.ExpireQuoteRevision(supRev.Id, BaseTime.AddDays(15).AddHours(1));
        supRev.Status.Should().Be(QuoteRevisionStatus.Expired);
        ro.Status.Should().Be(RepairOrderStatus.InProgress);
        ro.KanbanStage.Should().Be(KanbanStage.OnBay);
    }

    [Fact]
    public void MaintenanceReminder_UpdateStatus_ShouldEnforceTransitions()
    {
        var reminder = MaintenanceReminder.Create(
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            UuidV7.NewGuid(BaseTime),
            ReminderTriggerReason.SixMonthCycle,
            DateOnly.FromDateTime(BaseTime.UtcDateTime),
            BaseTime);

        reminder.UpdateStatus(ReminderStatus.Sent, BaseTime.AddHours(1));
        reminder.Status.Should().Be(ReminderStatus.Sent);
        reminder.SentAt.Should().Be(BaseTime.AddHours(1));

        Action backToPending = () => reminder.UpdateStatus(ReminderStatus.Pending, BaseTime.AddHours(2));
        backToPending.Should().Throw<DomainException>().Where(e => e.StatusCode == 422);

        reminder.UpdateStatus(ReminderStatus.ConvertedToRO, BaseTime.AddHours(3));
        Action revertConverted = () => reminder.UpdateStatus(ReminderStatus.Dismissed, BaseTime.AddHours(4));
        revertConverted.Should().Throw<DomainException>().Where(e => e.StatusCode == 422);
    }
}
