namespace GarageFlow.Domain.Enums;

public enum UserRole
{
    Admin,
    ServiceAdvisor,
    WarehouseKeeper,
    Technician
}

public enum CustomerType
{
    Individual,
    Corporate,
    Insurance
}

public enum BayType
{
    QuickService,
    GeneralRepair,
    Alignment,
    BodyPaint
}

public enum BayStatus
{
    Available,
    Occupied,
    OutOfService
}
