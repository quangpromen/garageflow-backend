using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class Invoice : AggregateRoot
{
    private readonly List<PaymentAllocation> _paymentAllocations = [];

    public string InvoiceNumber { get; private set; } = string.Empty;
    public Guid RepairOrderId { get; private set; }
    public Guid CustomerId { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public decimal SubtotalExclVat { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal NetRevenueExclVat { get; private set; }
    public decimal VatTotal { get; private set; }
    public decimal GrandTotalInclVat { get; private set; }
    public decimal StockPartsCostTotal { get; private set; }
    public decimal BuyInPartsCostTotal { get; private set; }
    public decimal TechnicianCommissionTotal { get; private set; }
    public decimal ClaimAdjustmentAmount { get; private set; }
    public decimal NetProfitSnapshot { get; private set; }
    public Guid IssuedByUserId { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public Guid? VoidedByAdminId { get; private set; }
    public DateTimeOffset? VoidedAt { get; private set; }
    public string? VoidReason { get; private set; }
    public uint Version { get; private set; }

    public RepairOrder? RepairOrder { get; private set; }
    public Customer? Customer { get; private set; }
    public IReadOnlyCollection<PaymentAllocation> PaymentAllocations => _paymentAllocations.AsReadOnly();

    private Invoice() { }

    public static Invoice CreateIssued(
        string invoiceNumber,
        Guid repairOrderId,
        Guid customerId,
        decimal subtotalExclVat,
        decimal discountTotal,
        decimal netRevenueExclVat,
        decimal vatTotal,
        decimal grandTotalInclVat,
        decimal stockPartsCostTotal,
        decimal buyInPartsCostTotal,
        decimal technicianCommissionTotal,
        Guid issuedByUserId,
        DateTimeOffset issuedAt)
    {
        decimal netProfit = netRevenueExclVat - (stockPartsCostTotal + buyInPartsCostTotal) - technicianCommissionTotal;

        return new Invoice
        {
            Id = UuidV7.NewGuid(issuedAt),
            InvoiceNumber = invoiceNumber.Trim().ToUpperInvariant(),
            RepairOrderId = repairOrderId,
            CustomerId = customerId,
            Status = InvoiceStatus.Issued,
            SubtotalExclVat = subtotalExclVat,
            DiscountTotal = discountTotal,
            NetRevenueExclVat = netRevenueExclVat,
            VatTotal = vatTotal,
            GrandTotalInclVat = grandTotalInclVat,
            StockPartsCostTotal = stockPartsCostTotal,
            BuyInPartsCostTotal = buyInPartsCostTotal,
            TechnicianCommissionTotal = technicianCommissionTotal,
            ClaimAdjustmentAmount = 0m,
            NetProfitSnapshot = netProfit,
            IssuedByUserId = issuedByUserId,
            IssuedAt = issuedAt
        };
    }

    public void AddAllocation(PaymentAllocation allocation) => _paymentAllocations.Add(allocation);

    public void EnsureAllocationsBalanced()
    {
        decimal totalAllocated = _paymentAllocations.Sum(a => a.Amount);
        if (totalAllocated != GrandTotalInclVat)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InvalidDomainOperation,
                $"Tổng số tiền phân bổ thanh toán ({totalAllocated:N0} VNĐ) không khớp với tổng thanh toán hóa đơn ({GrandTotalInclVat:N0} VNĐ).");
        }
    }

    public void Void(Guid adminUserId, string reason, DateTimeOffset voidedAt)
    {
        if (Status != InvoiceStatus.Issued)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ có thể hủy hóa đơn đang ở trạng thái phát hành (Issued).");
        if (adminUserId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Mã Admin thực hiện hủy hóa đơn không hợp lệ.", 400);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            throw new DomainException(ErrorCodes.ValidationError, "Lý do hủy hóa đơn bắt buộc tối thiểu 5 ký tự.", 400);

        Status = InvoiceStatus.Voided;
        VoidedByAdminId = adminUserId;
        VoidedAt = voidedAt;
        VoidReason = reason.Trim();
    }

    public void ApplyClaimWriteOff(decimal writeOffAmount)
    {
        if (Status != InvoiceStatus.Issued)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ có thể ghi giảm trừ chế tài cho hóa đơn đang phát hành.");
        if (writeOffAmount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền giảm trừ chế tài phải lớn hơn 0.", 400);

        decimal roundedWriteOff = Math.Round(writeOffAmount, 2, MidpointRounding.AwayFromZero);
        if (ClaimAdjustmentAmount + roundedWriteOff > NetRevenueExclVat)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Tổng số tiền giảm trừ chế tài vượt quá doanh thu thuần trước VAT.");

        ClaimAdjustmentAmount = Math.Round(ClaimAdjustmentAmount + roundedWriteOff, 2, MidpointRounding.AwayFromZero);
        decimal actualRevenue = NetRevenueExclVat - ClaimAdjustmentAmount;
        NetProfitSnapshot = actualRevenue - (StockPartsCostTotal + BuyInPartsCostTotal) - TechnicianCommissionTotal;
    }
}

public sealed class PaymentAllocation : Entity
{
    public Guid InvoiceId { get; private set; }
    public PayerType PayerType { get; private set; }
    public Guid PayerCustomerId { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public decimal Amount { get; private set; }
    public string? TransactionRef { get; private set; }
    public Guid? ReceivableId { get; private set; }
    public Guid RecordedByUserId { get; private set; }
    public DateTimeOffset PaidAt { get; private set; }

    public Invoice? Invoice { get; private set; }
    public Customer? PayerCustomer { get; private set; }
    public AccountsReceivable? Receivable { get; private set; }

    private PaymentAllocation() { }

    public static PaymentAllocation Create(
        Guid invoiceId,
        PayerType payerType,
        Guid payerCustomerId,
        PaymentMethod paymentMethod,
        decimal amount,
        Guid recordedByUserId,
        DateTimeOffset paidAt,
        string? transactionRef = null,
        Guid? receivableId = null)
    {
        if (amount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền phân bổ thanh toán phải lớn hơn 0.", 400);

        return new PaymentAllocation
        {
            Id = UuidV7.NewGuid(paidAt),
            InvoiceId = invoiceId,
            PayerType = payerType,
            PayerCustomerId = payerCustomerId,
            PaymentMethod = paymentMethod,
            Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
            TransactionRef = string.IsNullOrWhiteSpace(transactionRef) ? null : transactionRef.Trim(),
            ReceivableId = receivableId,
            RecordedByUserId = recordedByUserId,
            PaidAt = paidAt
        };
    }

    public void DetachReceivableForVoid() => ReceivableId = null;
}
