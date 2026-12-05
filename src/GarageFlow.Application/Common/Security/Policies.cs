namespace GarageFlow.Application.Common.Security;

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string FrontDesk = "FrontDesk";
    public const string WarehouseOps = "WarehouseOps";
    public const string OperationsStaff = "OperationsStaff";
    public const string WorkshopStaff = "WorkshopStaff";
    public const string TechnicianOrAdmin = "TechnicianOrAdmin";
    public const string InspectionStaff = "InspectionStaff";
}
