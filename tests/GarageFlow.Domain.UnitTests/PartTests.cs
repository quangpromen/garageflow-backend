using FluentAssertions;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;

namespace GarageFlow.Domain.UnitTests;

public class PartTests
{
    [Fact]
    public void ReceivePurchase_ShouldCalculateMovingWeightedAverageCostTo4Decimals()
    {
        var part = Part.Create("PT-001", "Lọc nhớt", "Lọc", "Cái", 250_000m, 10m, 5m);

        part.ReceivePurchase(10m, 100_000m);
        part.OnHandQty.Should().Be(10m);
        part.WeightedAvgCost.Should().Be(100_000m);

        // (10 * 100000 + 5 * 130000) / 15 = 1650000 / 15 = 110000
        part.ReceivePurchase(5m, 130_000m);
        part.OnHandQty.Should().Be(15m);
        part.WeightedAvgCost.Should().Be(110_000m);

        // (15 * 110000 + 2 * 123456.7891) / 17 = 1896913.5782 / 17 = 111583.1517
        part.ReceivePurchase(2m, 123_456.7891m);
        part.OnHandQty.Should().Be(17m);
        part.WeightedAvgCost.Should().Be(111_583.1517m);
    }

    [Fact]
    public void ReserveAndAvailableQty_ShouldEnforceStockInvariants()
    {
        var part = Part.Create("PT-002", "Má phanh trước", "Phanh", "Bộ", 1_800_000m, 10m, 2m);
        part.ReceivePurchase(3m, 1_200_000m);

        part.Reserve(2m);
        part.OnHandQty.Should().Be(3m);
        part.ReservedQty.Should().Be(2m);
        part.AvailableQty.Should().Be(1m);

        Action exceed = () => part.Reserve(2m);
        exceed.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.InsufficientStockToIssue);

        part.ReleaseReservation(1m);
        part.AvailableQty.Should().Be(2m);
    }

    [Fact]
    public void IssueAndReturnFromRo_ShouldMaintainInvariantsAndRecalculateWac()
    {
        var part = Part.Create("PT-003", "Bugi Iridium", "Đánh lửa", "Cái", 320_000m, 10m, 4m);
        part.ReceivePurchase(4m, 200_000m);
        part.Reserve(3m);

        decimal costSnapshot = part.Issue(3m, 3m);

        costSnapshot.Should().Be(200_000m);
        part.OnHandQty.Should().Be(1m);
        part.ReservedQty.Should().Be(0m);
        part.AvailableQty.Should().Be(1m);
        part.IsLowStock.Should().BeTrue(); // 1 <= 4

        part.ReturnFromRo(1m, costSnapshot);
        part.OnHandQty.Should().Be(2m);
        part.WeightedAvgCost.Should().Be(200_000m);
    }

    [Fact]
    public void AdjustStock_BelowReservedQty_ShouldThrow()
    {
        var part = Part.Create("PT-004", "Dầu 5W-30", "Dầu nhớt", "Can", 1_100_000m, 8m, 3m);
        part.ReceivePurchase(5m, 800_000m);
        part.Reserve(3m);

        Action act = () => part.AdjustStock(-3m); // 5 - 3 = 2 < ReservedQty(3)
        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.InvalidDomainOperation);
    }

    [Fact]
    public void WacFullSequence_Batch1_Batch2_Issue_PartialReturn_ShouldComputeExact4Decimals()
    {
        var part = Part.Create("PT-WAC-01", "Lọc gió", "Lọc", "Cái", 450_000m, 8m, 2m);

        // Batch 1: 4 @ 100,000 => OnHand=4, WAC=100,000
        part.ReceivePurchase(4m, 100_000m);
        part.WeightedAvgCost.Should().Be(100_000m);

        // Batch 2: 6 @ 150,000 => (400,000 + 900,000) / 10 = 130,000
        part.ReceivePurchase(6m, 150_000m);
        part.OnHandQty.Should().Be(10m);
        part.WeightedAvgCost.Should().Be(130_000m);

        // Reserve 5, issue 5 => UnitCostSnapshot = 130,000, OnHand = 5
        part.Reserve(5m);
        decimal issuedCost = part.Issue(5m, 5m);
        issuedCost.Should().Be(130_000m);
        part.OnHandQty.Should().Be(5m);

        // Batch 3: 3 @ 170,000 => (5*130,000 + 3*170,000) / 8 = 1,160,000 / 8 = 145,000
        part.ReceivePurchase(3m, 170_000m);
        part.WeightedAvgCost.Should().Be(145_000m);

        // Return 2 at original issuedCost (130,000) => (8*145,000 + 2*130,000) / 10 = 1,420,000 / 10 = 142,000
        part.ReturnFromRo(2m, issuedCost);
        part.OnHandQty.Should().Be(10m);
        part.WeightedAvgCost.Should().Be(142_000m);
    }
}
