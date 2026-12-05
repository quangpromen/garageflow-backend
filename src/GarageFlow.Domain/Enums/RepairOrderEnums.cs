namespace GarageFlow.Domain.Enums;

public enum RepairOrderStatus
{
    Received,
    Quoted,
    Approved,
    InProgress,
    QC,
    Completed,
    Paid,
    Cancelled,
    Expired
}

public enum KanbanStage
{
    WaitingQuote,
    WaitingApproval,
    WaitingParts,
    OnBay,
    QualityCheck,
    ReadyForPickup,
    Closed
}

public enum IntakeMediaSlot
{
    FrontLeft,
    FrontRight,
    RearLeft,
    RearRight,
    OdoCluster,
    DamageExtra
}

public enum QuoteRevisionStatus
{
    Draft,
    Sent,
    Approved,
    Declined,
    Expired,
    Withdrawn
}

public enum LineItemType
{
    StockPart,
    BuyInPart,
    Labor
}

public enum DviRiskLevel
{
    Red,
    Yellow,
    Green
}

public enum ApprovalStatus
{
    Pending,
    Approved,
    Declined,
    Cancelled
}

public enum FulfillmentStatus
{
    NotApplicable,
    PendingApproval,
    Reserved,
    Shortage,
    OrderedBuyIn,
    Issued,
    ReceivedBuyIn,
    ReturnPending,
    Returned
}

public enum LaborTaskStatus
{
    NotApplicable,
    Assigned,
    InProgress,
    Completed,
    QcVerified,
    Rework
}

public enum MediaType
{
    Image,
    Video
}
