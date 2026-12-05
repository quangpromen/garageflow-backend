using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class AccountsReceivable : AggregateRoot
{
    public string ArNumber { get; private set; } = string.Empty;
    public Guid CustomerId { get; private set; }
    public Guid RepairOrderId { get; private set; }
    public Guid InvoiceId { get; private set; }
    public decimal OriginalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public decimal WriteOffAmount { get; private set; }
    public decimal RemainingAmount { get; private set; }
    public DateOnly DueDate { get; private set; }
    public DebtStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public uint Version { get; private set; }

    public Customer? Customer { get; private set; }
    public RepairOrder? RepairOrder { get; private set; }
    public Invoice? Invoice { get; private set; }

    private AccountsReceivable() { }

    public static AccountsReceivable Create(
        string arNumber,
        Guid customerId,
        Guid repairOrderId,
        Guid invoiceId,
        decimal originalAmount,
        DateOnly dueDate,
        DateTimeOffset createdAt)
    {
        if (originalAmount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền công nợ phải thu phải lớn hơn 0.", 400);

        decimal rounded = Math.Round(originalAmount, 2, MidpointRounding.AwayFromZero);
        return new AccountsReceivable
        {
            Id = UuidV7.NewGuid(createdAt),
            ArNumber = arNumber.Trim().ToUpperInvariant(),
            CustomerId = customerId,
            RepairOrderId = repairOrderId,
            InvoiceId = invoiceId,
            OriginalAmount = rounded,
            PaidAmount = 0m,
            WriteOffAmount = 0m,
            RemainingAmount = rounded,
            DueDate = dueDate,
            Status = DebtStatus.Unpaid,
            CreatedAt = createdAt
        };
    }

    public void RecordCollection(decimal amount)
    {
        if (amount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền thu nợ phải lớn hơn 0.", 400);
        if (Status == DebtStatus.Paid || RemainingAmount <= 0m)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Khoản công nợ phải thu đã được tất toán trước đó.");

        decimal rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded > RemainingAmount)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Số tiền thu ({rounded:N0} VNĐ) vượt quá dư nợ còn lại ({RemainingAmount:N0} VNĐ).");

        PaidAmount = Math.Round(PaidAmount + rounded, 2, MidpointRounding.AwayFromZero);
        RemainingAmount = Math.Round(RemainingAmount - rounded, 2, MidpointRounding.AwayFromZero);
        Status = RemainingAmount == 0m ? DebtStatus.Paid : DebtStatus.Partial;
    }

    public void RecordClaimWriteOff(decimal amount)
    {
        if (amount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền giảm trừ chế tài phải lớn hơn 0.", 400);
        if (Status == DebtStatus.Paid || RemainingAmount <= 0m)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Khoản công nợ phải thu đã được tất toán trước đó.");

        decimal rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded > RemainingAmount)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Số tiền giảm trừ chế tài ({rounded:N0} VNĐ) vượt quá dư nợ còn lại ({RemainingAmount:N0} VNĐ).");

        WriteOffAmount = Math.Round(WriteOffAmount + rounded, 2, MidpointRounding.AwayFromZero);
        RemainingAmount = Math.Round(RemainingAmount - rounded, 2, MidpointRounding.AwayFromZero);
        Status = RemainingAmount == 0m ? DebtStatus.Paid : DebtStatus.Partial;
    }
}

public sealed class AccountsPayable : AggregateRoot
{
    public string ApNumber { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public PayableSourceType SourceType { get; private set; }
    public Guid? PurchaseReceiptId { get; private set; }
    public Guid? RepairOrderId { get; private set; }
    public Guid? RoLineItemId { get; private set; }
    public decimal OriginalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public decimal RemainingAmount { get; private set; }
    public DateOnly DueDate { get; private set; }
    public DebtStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public uint Version { get; private set; }

    public Supplier? Supplier { get; private set; }
    public StockPurchaseReceipt? PurchaseReceipt { get; private set; }
    public RepairOrder? RepairOrder { get; private set; }
    public RoLineItem? RoLineItem { get; private set; }

    private AccountsPayable() { }

    public static AccountsPayable Create(
        string apNumber,
        Guid supplierId,
        PayableSourceType sourceType,
        Guid? purchaseReceiptId,
        Guid? repairOrderId,
        Guid? roLineItemId,
        decimal originalAmount,
        DateOnly dueDate,
        DateTimeOffset createdAt)
    {
        if (originalAmount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền công nợ phải trả phải lớn hơn 0.", 400);

        decimal rounded = Math.Round(originalAmount, 2, MidpointRounding.AwayFromZero);
        return new AccountsPayable
        {
            Id = UuidV7.NewGuid(createdAt),
            ApNumber = apNumber.Trim().ToUpperInvariant(),
            SupplierId = supplierId,
            SourceType = sourceType,
            PurchaseReceiptId = purchaseReceiptId,
            RepairOrderId = repairOrderId,
            RoLineItemId = roLineItemId,
            OriginalAmount = rounded,
            PaidAmount = 0m,
            RemainingAmount = rounded,
            DueDate = dueDate,
            Status = DebtStatus.Unpaid,
            CreatedAt = createdAt
        };
    }

    public void RecordPayment(decimal amount)
    {
        if (amount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền thanh toán công nợ phải trả phải lớn hơn 0.", 400);
        if (Status == DebtStatus.Paid || RemainingAmount <= 0m)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Khoản công nợ phải trả đã được tất toán trước đó.");

        decimal rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded > RemainingAmount)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Số tiền chi trả ({rounded:N0} VNĐ) vượt quá dư nợ còn lại ({RemainingAmount:N0} VNĐ).");

        PaidAmount = Math.Round(PaidAmount + rounded, 2, MidpointRounding.AwayFromZero);
        RemainingAmount = Math.Round(RemainingAmount - rounded, 2, MidpointRounding.AwayFromZero);
        Status = RemainingAmount == 0m ? DebtStatus.Paid : DebtStatus.Partial;
    }
}

public sealed class DebtSettlement : Entity
{
    public SettlementType SettlementType { get; private set; }
    public Guid? ReceivableId { get; private set; }
    public Guid? PayableId { get; private set; }
    public decimal Amount { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public string? ReferenceNo { get; private set; }
    public Guid ProcessedByUserId { get; private set; }
    public DateTimeOffset ProcessedAt { get; private set; }
    public string? Notes { get; private set; }

    public AccountsReceivable? Receivable { get; private set; }
    public AccountsPayable? Payable { get; private set; }

    private DebtSettlement() { }

    public static DebtSettlement Create(
        SettlementType settlementType,
        Guid? receivableId,
        Guid? payableId,
        decimal amount,
        PaymentMethod paymentMethod,
        Guid processedByUserId,
        DateTimeOffset processedAt,
        string? referenceNo = null,
        string? notes = null)
    {
        if (amount <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số tiền đối trừ công nợ phải lớn hơn 0.", 400);

        return new DebtSettlement
        {
            Id = UuidV7.NewGuid(processedAt),
            SettlementType = settlementType,
            ReceivableId = receivableId,
            PayableId = payableId,
            Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
            PaymentMethod = paymentMethod,
            ReferenceNo = string.IsNullOrWhiteSpace(referenceNo) ? null : referenceNo.Trim(),
            ProcessedByUserId = processedByUserId,
            ProcessedAt = processedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }
}

public sealed class MaintenanceReminder : Entity
{
    public Guid VehicleId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid LastRepairOrderId { get; private set; }
    public ReminderTriggerReason TriggerReason { get; private set; }
    public DateOnly DueDate { get; private set; }
    public ReminderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    public Vehicle? Vehicle { get; private set; }
    public Customer? Customer { get; private set; }
    public RepairOrder? LastRepairOrder { get; private set; }

    private MaintenanceReminder() { }

    public static MaintenanceReminder Create(
        Guid vehicleId,
        Guid customerId,
        Guid lastRepairOrderId,
        ReminderTriggerReason triggerReason,
        DateOnly dueDate,
        DateTimeOffset createdAt)
    {
        return new MaintenanceReminder
        {
            Id = UuidV7.NewGuid(createdAt),
            VehicleId = vehicleId,
            CustomerId = customerId,
            LastRepairOrderId = lastRepairOrderId,
            TriggerReason = triggerReason,
            DueDate = dueDate,
            Status = ReminderStatus.Pending,
            CreatedAt = createdAt
        };
    }

    public void UpdateStatus(ReminderStatus newStatus, DateTimeOffset now)
    {
        if (Status != ReminderStatus.Pending && newStatus == ReminderStatus.Pending)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Không thể chuyển lịch nhắc bảo dưỡng đã xử lý về trạng thái Pending.");

        if (Status == ReminderStatus.ConvertedToRO && newStatus != ReminderStatus.ConvertedToRO)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Lịch nhắc đã được chuyển thành Lệnh sửa chữa (ConvertedToRO).");

        Status = newStatus;
        if (newStatus == ReminderStatus.Sent && !SentAt.HasValue)
        {
            SentAt = now;
        }
    }
}
