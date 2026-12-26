using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Application.Features.SystemFeatures;

// ---------- Notifications (always scoped to the signed-in user) ----------
public sealed record NotificationDto(Guid Id, string Title, string Message, bool IsRead, DateTime CreatedAt);
public sealed record GetNotificationsQuery(PageQuery Page) : IRequest<PagedResult<NotificationDto>>;
public sealed record MarkNotificationReadCommand(Guid Id) : IRequest;
public sealed record MarkAllNotificationsReadCommand : IRequest;

public sealed class GetNotificationsHandler(IApplicationDbContext db, ICurrentUser user) : IRequestHandler<GetNotificationsQuery, PagedResult<NotificationDto>>
{
    private static readonly Dictionary<string, Expression<Func<Notification, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["createdAt"] = n => n.CreatedAt, ["title"] = n => n.Title, ["isRead"] = n => n.IsRead };

    public async Task<PagedResult<NotificationDto>> Handle(GetNotificationsQuery r, CancellationToken ct)
    {
        var me = user.UserId;
        var q = db.Notifications.AsNoTracking().Where(n => n.UserId == me);
        return await q.ApplySort(r.Page, Sort, "createdAt", defaultDescending: true)
            .ToPagedAsync(r.Page, n => new NotificationDto(n.Id, n.Title, n.Message, n.IsRead, n.CreatedAt), ct);
    }
}

public sealed class MarkNotificationReadHandler(IApplicationDbContext db, ICurrentUser user) : IRequestHandler<MarkNotificationReadCommand>
{
    public async Task Handle(MarkNotificationReadCommand r, CancellationToken ct)
    {
        var me = user.UserId;
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == r.Id && x.UserId == me, ct) ?? throw new NotFoundException(nameof(Notification), r.Id);
        n.IsRead = true;
        await db.SaveChangesAsync(ct);
    }
}

public sealed class MarkAllNotificationsReadHandler(IApplicationDbContext db, ICurrentUser user) : IRequestHandler<MarkAllNotificationsReadCommand>
{
    public async Task Handle(MarkAllNotificationsReadCommand r, CancellationToken ct)
    {
        var me = user.UserId;
        foreach (var n in await db.Notifications.Where(x => x.UserId == me && !x.IsRead).ToListAsync(ct)) n.IsRead = true;
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Audit logs ----------
public sealed record AuditLogDto(Guid Id, string UserName, string Action, string EntityName, string EntityId, DateTime CreatedAt);
public sealed record GetAuditLogsQuery(PageQuery Page) : IRequest<PagedResult<AuditLogDto>>;

public sealed class GetAuditLogsHandler(IApplicationDbContext db) : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
{
    private static readonly Dictionary<string, Expression<Func<AuditLog, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["createdAt"] = a => a.CreatedAt, ["userName"] = a => a.UserName, ["action"] = a => a.Action, ["entityName"] = a => a.EntityName };

    public async Task<PagedResult<AuditLogDto>> Handle(GetAuditLogsQuery r, CancellationToken ct)
    {
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (r.Page.Term() is { } t) q = q.Where(a => a.UserName.Contains(t) || a.Action.Contains(t) || a.EntityName.Contains(t));
        return await q.ApplySort(r.Page, Sort, "createdAt", defaultDescending: true)
            .ToPagedAsync(r.Page, a => new AuditLogDto(a.Id, a.UserName, a.Action, a.EntityName, a.EntityId, a.CreatedAt), ct);
    }
}

// ---------- Users (read-only; accounts are managed by an admin tool or seeding) ----------
public sealed record GetUsersQuery(PageQuery Page) : IRequest<PagedResult<UserDto>>;

public sealed class GetUsersHandler(IIdentityService identity) : IRequestHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public Task<PagedResult<UserDto>> Handle(GetUsersQuery r, CancellationToken ct) => identity.GetUsersAsync(r.Page, ct);
}
