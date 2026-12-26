using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Common;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Infrastructure.Persistence;

/// <summary>
/// Stamps CreatedAt/By and UpdatedAt/By, turns deletes into soft deletes, and writes an AuditLog row for each change.
/// Only business tables are audited: refresh tokens, password hashes and the log itself never appear in it.
/// </summary>
public sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
{
    private static readonly HashSet<string> Skipped = [nameof(AuditableEntity.UpdatedAt), nameof(AuditableEntity.UpdatedBy), "RowVersion"];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null) return;
        var now = DateTime.UtcNow;
        var who = currentUser.UserName;
        var logs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = who;
                    logs.Add(Log(entry, "Created", Snapshot(entry, onlyModified: false), null));
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = who;
                    var changed = Snapshot(entry, onlyModified: true);
                    if (changed.Count == 0) break;
                    var action = changed.TryGetValue("Status", out var status) ? $"Status changed to {status}" : "Updated";
                    logs.Add(Log(entry, action, changed, Original(entry)));
                    break;
                case EntityState.Deleted:
                    entry.State = EntityState.Modified;       // soft delete
                    entry.Entity.IsDeleted = true;
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = who;
                    logs.Add(Log(entry, "Deleted", null, null));
                    break;
            }
        }

        if (logs.Count > 0) context.Set<AuditLog>().AddRange(logs);
    }

    private AuditLog Log(EntityEntry<AuditableEntity> entry, string action, Dictionary<string, object?>? newValues, Dictionary<string, object?>? oldValues) => new()
    {
        UserId = currentUser.UserId,
        UserName = currentUser.UserName ?? "system",
        Action = action,
        EntityName = entry.Entity.GetType().Name,
        EntityId = entry.Entity.Id.ToString(),
        NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
        OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
    };

    private static Dictionary<string, object?> Snapshot(EntityEntry<AuditableEntity> entry, bool onlyModified) =>
        entry.Properties
            .Where(p => !p.Metadata.IsPrimaryKey() && !Skipped.Contains(p.Metadata.Name) && (!onlyModified || p.IsModified))
            .Where(p => p.CurrentValue is not byte[])
            .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue is Enum e ? e.ToString() : p.CurrentValue);

    private static Dictionary<string, object?> Original(EntityEntry<AuditableEntity> entry) =>
        entry.Properties
            .Where(p => p.IsModified && !Skipped.Contains(p.Metadata.Name) && p.OriginalValue is not byte[])
            .ToDictionary(p => p.Metadata.Name, p => p.OriginalValue is Enum e ? e.ToString() : p.OriginalValue);
}
