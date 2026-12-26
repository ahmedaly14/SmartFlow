using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Infrastructure.Persistence;

namespace SmartFlow.Infrastructure.Services;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public string? UserName => Principal?.FindFirstValue("name");
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
}

[Authorize]
public sealed class NotificationHub : Hub { }

public sealed class NotificationService(ApplicationDbContext db, IIdentityService identity, IHubContext<NotificationHub> hub) : INotificationService
{
    private readonly List<Notification> pending = [];

    public async Task NotifyPermissionAsync(string permission, string title, string message, CancellationToken ct)
    {
        foreach (var userId in await identity.GetUserIdsWithPermissionAsync(permission, ct))
        {
            var notification = new Notification { UserId = userId, Title = title, Message = message };
            db.Notifications.Add(notification);
            pending.Add(notification);
        }
    }

    public async Task FlushAsync(CancellationToken ct)
    {
        foreach (var n in pending)
        {
            await hub.Clients.User(n.UserId.ToString()).SendAsync("ReceiveNotification",
                new { n.Id, n.Title, n.Message, n.IsRead, n.CreatedAt }, ct);
        }
        pending.Clear();
    }
}

/// <summary>Redis when ConnectionStrings:Redis is set, in-memory otherwise. A cache outage never breaks a request.</summary>
public sealed class CacheService(IDistributedCache cache, ILogger<CacheService> logger) : ICacheService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        try
        {
            var bytes = await cache.GetAsync(key, ct);
            return bytes is null ? default : JsonSerializer.Deserialize<T>(bytes, Json);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Cache read failed for {Key}", key); return default; }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default)
    {
        try
        {
            await cache.SetAsync(key, JsonSerializer.SerializeToUtf8Bytes(value, Json),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl }, ct);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Cache write failed for {Key}", key); }
    }
}
