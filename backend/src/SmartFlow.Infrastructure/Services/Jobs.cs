using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;
using SmartFlow.Domain.Security;
using SmartFlow.Infrastructure.Persistence;

namespace SmartFlow.Infrastructure.Services;

/// <summary>Hangfire recurring jobs. Each run is recorded in BackgroundJobLogs.</summary>
public sealed class LowStockDigestJob(ApplicationDbContext db, INotificationService notifications)
{
    public async Task RunAsync()
    {
        try
        {
            var low = await db.WarehouseStocks.CountAsync(s => s.Quantity - s.ReservedQuantity <= s.Product!.MinimumStock);
            if (low > 0)
            {
                await notifications.NotifyPermissionAsync(Permissions.Write("inventory"), "Daily stock digest", $"{low} stock lines are at or below their minimum.", default);
            }
            db.BackgroundJobLogs.Add(new BackgroundJobLog { JobName = nameof(LowStockDigestJob), Status = BackgroundJobStatus.Succeeded, Message = $"{low} low stock lines" });
            await db.SaveChangesAsync();
            await notifications.FlushAsync(default);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            db.BackgroundJobLogs.Add(new BackgroundJobLog { JobName = nameof(LowStockDigestJob), Status = BackgroundJobStatus.Failed, Message = ex.Message });
            await db.SaveChangesAsync();
            throw;
        }
    }
}

public sealed class RefreshTokenCleanupJob(ApplicationDbContext db)
{
    public async Task RunAsync()
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);
        var old = await db.RefreshTokens.Where(t => t.ExpiresAt < cutoff || (t.RevokedAt != null && t.RevokedAt < cutoff)).ToListAsync();
        db.RefreshTokens.RemoveRange(old);
        db.BackgroundJobLogs.Add(new BackgroundJobLog { JobName = nameof(RefreshTokenCleanupJob), Status = BackgroundJobStatus.Succeeded, Message = $"Removed {old.Count} tokens" });
        await db.SaveChangesAsync();
    }
}
