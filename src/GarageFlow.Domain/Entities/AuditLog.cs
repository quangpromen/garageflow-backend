namespace GarageFlow.Domain.Entities;

public sealed class AuditLog
{
    public long Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string ActorName { get; private set; } = string.Empty;
    public string ActorRole { get; private set; } = string.Empty;
    public string? IpAddress { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private AuditLog() { }

    public static AuditLog Create(
        Guid? userId,
        string actorName,
        string actorRole,
        string? ipAddress,
        string action,
        string entityName,
        string entityId,
        string? oldValues,
        string? newValues,
        string? reason,
        DateTimeOffset createdAt)
    {
        return new AuditLog
        {
            UserId = userId,
            ActorName = string.IsNullOrWhiteSpace(actorName) ? "System" : actorName.Trim(),
            ActorRole = string.IsNullOrWhiteSpace(actorRole) ? "System" : actorRole.Trim(),
            IpAddress = ipAddress,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            Reason = reason,
            CreatedAt = createdAt
        };
    }
}
