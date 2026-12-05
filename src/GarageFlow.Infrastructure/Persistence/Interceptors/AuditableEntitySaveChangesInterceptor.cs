using System.Text.Json;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GarageFlow.Infrastructure.Persistence.Interceptors;

public sealed class AuditableEntitySaveChangesInterceptor(
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
    : SaveChangesInterceptor
{
    private static readonly HashSet<string> SensitiveFields = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(User.PasswordHash),
        nameof(RoQuoteRevision.TokenHash),
        nameof(RoQuoteRevision.DemoRawToken),
        "Version"
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ProcessChanges(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ProcessChanges(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ProcessChanges(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        // Enforce AI-RULE-03: audit_logs and stock_ledger are strictly append-only (INSERT only).
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if ((entry.Entity is AuditLog || entry.Entity is StockLedger) &&
                entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new DomainException(
                    ErrorCodes.InvalidDomainOperation,
                    $"Bảng '{entry.Metadata.GetTableName()}' là sổ cái bất biến (Append-only), cấm tuyệt đối UPDATE hoặc DELETE.");
            }
        }

        if (context is GarageFlowDbContext gfContext && gfContext.SuppressAudit)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var actorId = currentUser.UserId;
        var actorName = currentUser.FullName ?? currentUser.Username ?? "System";
        var actorRole = currentUser.Role ?? "System";
        var ipAddress = currentUser.IpAddress;

        var auditEntries = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is AuditLog || entry.Entity is StockLedger)
            {
                continue;
            }

            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            string entityName = entry.Metadata.ClrType.Name;
            string entityId = ResolveEntityId(entry);
            string action = entry.State switch
            {
                EntityState.Added => $"{entityName.ToUpperInvariant()}_CREATED",
                EntityState.Modified => $"{entityName.ToUpperInvariant()}_UPDATED",
                EntityState.Deleted => $"{entityName.ToUpperInvariant()}_DELETED",
                _ => "UNKNOWN"
            };

            string? oldValues = null;
            string? newValues = null;

            switch (entry.State)
            {
                case EntityState.Added:
                    newValues = SerializeProperties(entry, useOriginal: false, onlyModified: false);
                    break;

                case EntityState.Deleted:
                    oldValues = SerializeProperties(entry, useOriginal: true, onlyModified: false);
                    break;

                case EntityState.Modified:
                    oldValues = SerializeProperties(entry, useOriginal: true, onlyModified: true);
                    newValues = SerializeProperties(entry, useOriginal: false, onlyModified: true);
                    if (oldValues is null && newValues is null)
                    {
                        continue;
                    }
                    break;
            }

            auditEntries.Add(AuditLog.Create(
                actorId,
                actorName,
                actorRole,
                ipAddress,
                action,
                entityName,
                entityId,
                oldValues,
                newValues,
                reason: null,
                now));
        }

        if (auditEntries.Count > 0)
        {
            context.Set<AuditLog>().AddRange(auditEntries);
        }
    }

    private static string ResolveEntityId(EntityEntry entry)
    {
        var pkProp = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
        return pkProp?.CurrentValue?.ToString() ?? pkProp?.OriginalValue?.ToString() ?? string.Empty;
    }

    private static string? SerializeProperties(EntityEntry entry, bool useOriginal, bool onlyModified)
    {
        var dict = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            string name = prop.Metadata.Name;
            if (SensitiveFields.Contains(name))
            {
                continue;
            }

            if (onlyModified && !prop.IsModified)
            {
                continue;
            }

            object? val = useOriginal ? prop.OriginalValue : prop.CurrentValue;
            if (val is Enum enumVal)
            {
                val = enumVal.ToString();
            }

            dict[name] = val;
        }

        return dict.Count == 0 ? null : JsonSerializer.Serialize(dict);
    }
}
