namespace GarageFlow.Domain.Enums;

public enum StockMovementType
{
    PurchaseIn,
    ReserveForRO,
    ReleaseReserve,
    IssueToRO,
    ReturnFromRO,
    AdjustmentIn,
    AdjustmentOut
}

public enum StockReferenceType
{
    PurchaseReceipt,
    RepairOrder,
    ManualAdjustment
}

public enum InvoiceStatus
{
    Issued,
    Voided
}

public enum PayerType
{
    VehicleOwner,
    InsuranceCompany,
    CorporateAccount
}

public enum PaymentMethod
{
    Cash,
    BankTransfer,
    Card,
    ReceivableCredit
}

public enum DebtStatus
{
    Unpaid,
    Partial,
    Paid
}

public enum PayableSourceType
{
    PurchaseReceipt,
    BuyInPart
}

public enum SettlementType
{
    AR_Collection,
    AP_Payment,
    AR_ClaimWriteOff
}

public enum ReminderTriggerReason
{
    SixMonthCycle,
    MileageDue
}

public enum ReminderStatus
{
    Pending,
    Sent,
    ConvertedToRO,
    Dismissed
}
