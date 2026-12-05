using FluentAssertions;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.UnitTests;

public class RepairOrderPricingAndCommissionTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void RoLineItem_VndRoundingAndMultiVatRates_ShouldMatchSrsFormula()
    {
        Guid roId = UuidV7.NewGuid(BaseTime);
        Guid revId = UuidV7.NewGuid(BaseTime);

        // Quantity 1.5 * 333,335 = 500,002.5 -> AwayFromZero => 500,003
        // Discount 5% of 500,003 = 25,000.15 -> 25,000
        // Net = 500,003 - 25,000 = 475,003
        // VAT 8% of 475,003 = 38,000.24 -> 38,000
        // Total = 513,003
        var stock8 = RoLineItem.CreateStockPart(
            roId, revId, UuidV7.NewGuid(BaseTime), "PT-8", "Dầu hộp số", "Lít",
            1.5m, 200_000m, 333_335m, 5m, 8m, DviRiskLevel.Yellow, false, 6, 10_000, null, BaseTime);

        stock8.GetGrossAmount().Should().Be(500_003m);
        stock8.DiscountAmount.Should().Be(25_000m);
        stock8.NetAmount.Should().Be(475_003m);
        stock8.VatAmount.Should().Be(38_000m);
        stock8.TotalAmount.Should().Be(513_003m);

        // VAT 0%
        var buyIn0 = RoLineItem.CreateBuyInPart(
            roId, revId, UuidV7.NewGuid(BaseTime), "BUY-0", "Phí kiểm định", "Lần",
            1m, 100_000m, 150_000m, 0m, 0m, DviRiskLevel.Green, false, 0, 0, null, BaseTime);
        buyIn0.VatAmount.Should().Be(0m);
        buyIn0.TotalAmount.Should().Be(150_000m);

        // VAT 10%
        var labor10 = RoLineItem.CreateLabor(
            roId, revId, UuidV7.NewGuid(BaseTime), "DV-10", "Đại tu máy", "Công",
            1m, 2_000_005m, 0m, 10m, 12m, DviRiskLevel.Red, true, false, null, BaseTime);
        labor10.VatAmount.Should().Be(200_001m); // 200,000.5 -> AwayFromZero = 200,001
        labor10.TotalAmount.Should().Be(2_200_006m);
        labor10.CommissionAmountSnapshot.Should().Be(240_001m); // 12% of 2,000,005 = 240,000.6 -> 240,001
    }

    [Fact]
    public void ServiceAdvisorDiscountLimit_Exact5PercentAllowed_And501PercentBlockedWithoutOverride()
    {
        var ro = RepairOrder.CreateReceived(
            "RO-202612-0010", UuidV7.NewGuid(), UuidV7.NewGuid(), UuidV7.NewGuid(),
            40_000, 50, "Bảo dưỡng định kỳ", BaseTime);

        ro.SaveQuoteDraft(null, 5.00m, revId =>
        [
            RoLineItem.CreateLabor(ro.Id, revId, UuidV7.NewGuid(), "DV-01", "Bảo dưỡng", "Công",
                1m, 1_000_000m, 0m, 8m, 10m, DviRiskLevel.Yellow, false, false, null, BaseTime)
        ], BaseTime);

        ro.GetEffectiveDiscountPercent().Should().Be(5.00m);

        var (_, hashOk) = MagicLinkTokenGenerator.Generate();
        ro.SendInitialQuote(UserRole.ServiceAdvisor, hashOk, BaseTime.AddMinutes(1));
        ro.Status.Should().Be(RepairOrderStatus.Quoted);

        // Create second RO exceeding 5.00% via combined line + order discount
        var ro2 = RepairOrder.CreateReceived(
            "RO-202612-0011", UuidV7.NewGuid(), UuidV7.NewGuid(), UuidV7.NewGuid(),
            40_000, 50, "Bảo dưỡng định kỳ", BaseTime);

        ro2.SaveQuoteDraft(null, 2.00m, revId =>
        [
            RoLineItem.CreateLabor(ro2.Id, revId, UuidV7.NewGuid(), "DV-02", "Sửa gầm", "Công",
                1m, 1_000_000m, 4.00m, 8m, 10m, DviRiskLevel.Red, false, false, null, BaseTime)
        ], BaseTime);

        // Line discount = 40,000; Order discount = 2% of 960,000 = 19,200; Total = 59,200 => 5.92%
        ro2.GetEffectiveDiscountPercent().Should().Be(5.92m);

        var (_, hashBlocked) = MagicLinkTokenGenerator.Generate();
        Action act = () => ro2.SendInitialQuote(UserRole.ServiceAdvisor, hashBlocked, BaseTime.AddMinutes(1));
        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.AdvisorDiscountLimitExceeded && ex.StatusCode == 422);

        // Admin override unblocks ServiceAdvisor
        ro2.ApproveDiscountOverride(UuidV7.NewGuid());
        ro2.SendInitialQuote(UserRole.ServiceAdvisor, hashBlocked, BaseTime.AddMinutes(2));
        ro2.Status.Should().Be(RepairOrderStatus.Quoted);
    }

    [Fact]
    public void SaveQuoteDraft_AfterAdminOverride_ShouldResetDiscountOverride()
    {
        var ro = RepairOrder.CreateReceived(
            "RO-202612-0012", UuidV7.NewGuid(), UuidV7.NewGuid(), UuidV7.NewGuid(),
            30_000, 50, "Kiểm tra điều hòa", BaseTime);

        ro.ApproveDiscountOverride(UuidV7.NewGuid());
        ro.DiscountApprovedByAdminId.Should().NotBeNull();

        ro.SaveQuoteDraft(null, 8.00m, revId =>
        [
            RoLineItem.CreateLabor(ro.Id, revId, UuidV7.NewGuid(), "DV-AC", "Nạp gas điều hòa", "Công",
                1m, 1_000_000m, 0m, 8m, 10m, DviRiskLevel.Yellow, false, false, null, BaseTime)
        ], BaseTime);

        ro.DiscountApprovedByAdminId.Should().BeNull();
    }

    [Fact]
    public void TwoPhasePriceAndCostSnapshotting_ShouldKeepUnitCostZeroUntilIssued()
    {
        var part = Part.Create("PT-SNAP", "Lọc dầu", "Lọc", "Cái", 300_000m, 10m, 2m);
        part.ReceivePurchase(5m, 180_000m);

        var ro = RepairOrder.CreateReceived(
            "RO-202612-0013", UuidV7.NewGuid(), UuidV7.NewGuid(), UuidV7.NewGuid(),
            20_000, 60, "Thay lọc dầu", BaseTime);

        ro.SaveQuoteDraft(null, 0m, revId =>
        [
            RoLineItem.CreateStockPart(
                ro.Id, revId, part.Id, part.Sku, part.Name, part.Unit,
                2m, part.WeightedAvgCost, part.DefaultSellPrice, 0m, part.DefaultVatRate,
                DviRiskLevel.Yellow, false, 6, 10_000, null, BaseTime)
        ], BaseTime);

        var line = ro.LineItems.Single();
        line.EstimatedUnitCost.Should().Be(180_000m);
        line.UnitCostSnapshot.Should().Be(0m); // AI-RULE-05

        var (_, hash) = MagicLinkTokenGenerator.Generate();
        var rev = ro.SendInitialQuote(UserRole.ServiceAdvisor, hash, BaseTime.AddMinutes(5));

        ro.ApproveQuoteRevision(rev.Id, [line.Id], l =>
        {
            part.Reserve(l.Quantity);
            return l.Quantity;
        }, BaseTime.AddMinutes(10));

        line.UnitPriceSnapshot.Should().Be(300_000m);
        line.UnitCostSnapshot.Should().Be(0m); // Still 0 before warehouse issues!

        // Another purchase batch changes WAC before warehouse keeper issues!
        // (5 * 180,000 + 5 * 220,000) / 10 = 200,000
        part.ReceivePurchase(5m, 220_000m);

        decimal lockedCost = part.Issue(2m, 2m);
        line.MarkIssued(2m, lockedCost);

        line.UnitCostSnapshot.Should().Be(200_000m); // Locked at IssueToRO!
    }

    [Fact]
    public void LaborCommission_WarrantyReworkShouldYieldZeroCommission()
    {
        var normalLabor = RoLineItem.CreateLabor(
            UuidV7.NewGuid(), UuidV7.NewGuid(), UuidV7.NewGuid(), "DV-NORM", "Sửa chữa", "Công",
            1m, 1_000_000m, 10m, 8m, 12m, DviRiskLevel.Yellow, false, isWarrantyRework: false, null, BaseTime);

        // Net = 900,000; 12% = 108,000
        normalLabor.CommissionAmountSnapshot.Should().Be(108_000m);

        var warrantyRework = RoLineItem.CreateLabor(
            UuidV7.NewGuid(), UuidV7.NewGuid(), UuidV7.NewGuid(), "DV-REWORK", "Bảo hành sửa lại", "Công",
            1m, 1_000_000m, 0m, 8m, 12m, DviRiskLevel.Red, true, isWarrantyRework: true, null, BaseTime);

        warrantyRework.CommissionAmountSnapshot.Should().Be(0m);
    }

    [Fact]
    public void Invoice_NetProfitAndClaimWriteOff_ShouldExcludeVatAndDeductWriteOff()
    {
        // NetRevenueExclVat = 5,000,000, VAT = 500,000, GrandTotal = 5,500,000
        // StockCost = 2,000,000, BuyInCost = 800,000, TechCommission = 200,000
        // Initial NetProfit = 5,000,000 - (2,000,000 + 800,000) - 200,000 = 2,000,000
        var invoice = Invoice.CreateIssued(
            "INV-202612-0001",
            UuidV7.NewGuid(),
            UuidV7.NewGuid(),
            subtotalExclVat: 5_000_000m,
            discountTotal: 0m,
            netRevenueExclVat: 5_000_000m,
            vatTotal: 500_000m,
            grandTotalInclVat: 5_500_000m,
            stockPartsCostTotal: 2_000_000m,
            buyInPartsCostTotal: 800_000m,
            technicianCommissionTotal: 200_000m,
            issuedByUserId: UuidV7.NewGuid(),
            issuedAt: BaseTime);

        invoice.NetProfitSnapshot.Should().Be(2_000_000m);

        invoice.ApplyClaimWriteOff(500_000m);
        invoice.ClaimAdjustmentAmount.Should().Be(500_000m);
        invoice.NetProfitSnapshot.Should().Be(1_500_000m);
    }

    [Fact]
    public void PartialReturn_UnissuedVsIssued_ShouldFollowTwoPhaseReturnRules()
    {
        Guid roId = UuidV7.NewGuid();
        Guid revId = UuidV7.NewGuid();
        var part = Part.Create("PT-RET", "Bugi", "Đánh lửa", "Cái", 320_000m, 10m, 2m);
        part.ReceivePurchase(5m, 200_000m);

        var lineUnissued = RoLineItem.CreateStockPart(
            roId, revId, part.Id, part.Sku, part.Name, part.Unit,
            2m, part.WeightedAvgCost, part.DefaultSellPrice, 0m, 10m, DviRiskLevel.Yellow, false, 6, 10_000);
        part.Reserve(2m);
        lineUnissued.ApproveStockPart(2m);

        decimal released = lineUnissued.CancelUnissuedPart();
        released.Should().Be(2m);
        part.ReleaseReservation(released);
        part.ReservedQty.Should().Be(0m);
        lineUnissued.ApprovalStatus.Should().Be(ApprovalStatus.Cancelled);
        lineUnissued.TotalAmount.Should().Be(0m);

        var lineIssued = RoLineItem.CreateStockPart(
            roId, revId, part.Id, part.Sku, part.Name, part.Unit,
            2m, part.WeightedAvgCost, part.DefaultSellPrice, 0m, 10m, DviRiskLevel.Yellow, false, 6, 10_000);
        part.Reserve(2m);
        lineIssued.ApproveStockPart(2m);
        decimal cost = part.Issue(2m, 2m);
        lineIssued.MarkIssued(2m, cost);

        // Cannot cancel directly once issued
        Action cancelIssued = () => lineIssued.CancelUnissuedPart();
        cancelIssued.Should().Throw<DomainException>();

        lineIssued.RequestReturn();
        lineIssued.FulfillmentStatus.Should().Be(FulfillmentStatus.ReturnPending);

        var (returnQty, returnUnitCost) = lineIssued.ConfirmReturn();
        returnQty.Should().Be(2m);
        returnUnitCost.Should().Be(200_000m);
        part.ReturnFromRo(returnQty, returnUnitCost);
        part.OnHandQty.Should().Be(5m);
        lineIssued.FulfillmentStatus.Should().Be(FulfillmentStatus.Returned);
        lineIssued.ApprovalStatus.Should().Be(ApprovalStatus.Cancelled);
        lineIssued.TotalAmount.Should().Be(0m);
    }

    [Fact]
    public void MagicLinkTokenGenerator_ShouldProduce256BitBase64UrlAnd64CharSha256Hex()
    {
        var (raw1, hash1) = MagicLinkTokenGenerator.Generate();
        var (raw2, hash2) = MagicLinkTokenGenerator.Generate();

        raw1.Should().NotBeNullOrWhiteSpace();
        raw1.Should().NotContain("+").And.NotContain("/").And.NotContain("=");
        raw1.Length.Should().Be(43); // 32 bytes Base64Url without padding
        hash1.Length.Should().Be(64);
        hash1.Should().Be(MagicLinkTokenGenerator.ComputeSha256Hex(raw1));
        raw1.Should().NotBe(raw2);
        hash1.Should().NotBe(hash2);
    }
}
