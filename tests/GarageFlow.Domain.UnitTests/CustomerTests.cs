using FluentAssertions;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.UnitTests;

public class CustomerTests
{
    [Fact]
    public void Create_IndividualWithCreditLimit_ShouldThrowDomainException()
    {
        Action act = () => Customer.Create(
            "KH-001", CustomerType.Individual, "Nguyễn Văn A", "0901112223",
            creditLimit: 5_000_000m, paymentTermDays: 15);

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.InvalidDomainOperation);
    }

    [Fact]
    public void EnsureCanAcceptCredit_WithinLimit_ShouldSucceed_AndAddReceivableUpdatesBalance()
    {
        var customer = Customer.Create(
            "KH-002", CustomerType.Corporate, "Công ty Vận tải X", "0243888999",
            taxCode: "0108123456", creditLimit: 20_000_000m, paymentTermDays: 30);

        customer.EnsureCanAcceptCredit(12_000_000m);
        customer.AddReceivable(12_000_000m);

        customer.CurrentReceivableBalance.Should().Be(12_000_000m);
    }

    [Fact]
    public void AddReceivable_ExceedingCreditLimit_ShouldThrowCreditLimitExceeded()
    {
        var customer = Customer.Create(
            "KH-003", CustomerType.Insurance, "Bảo hiểm PVI", "1900545458",
            taxCode: "0100151161", creditLimit: 10_000_000m, paymentTermDays: 45);

        customer.AddReceivable(6_000_000m);

        Action act = () => customer.AddReceivable(4_000_001m);

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.CreditLimitExceeded && ex.StatusCode == 422);
        customer.CurrentReceivableBalance.Should().Be(6_000_000m);
    }

    [Fact]
    public void UpdateCreditPolicy_LowerThanCurrentReceivable_ShouldThrow()
    {
        var customer = Customer.Create(
            "KH-004", CustomerType.Corporate, "Công ty ABC", "0243111222",
            creditLimit: 15_000_000m, paymentTermDays: 30);
        customer.AddReceivable(10_000_000m);

        Action act = () => customer.UpdateCreditPolicy(8_000_000m, 30);

        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.InvalidDomainOperation);
    }

    [Fact]
    public void ReduceReceivable_ShouldDecreaseBalanceSafely()
    {
        var customer = Customer.Create(
            "KH-005", CustomerType.Corporate, "Công ty XYZ", "0243555666",
            creditLimit: 15_000_000m, paymentTermDays: 30);
        customer.AddReceivable(10_000_000m);

        customer.ReduceReceivable(4_000_000m);

        customer.CurrentReceivableBalance.Should().Be(6_000_000m);
    }
}
