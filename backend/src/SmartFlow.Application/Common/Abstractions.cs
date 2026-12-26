using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Application.Common;

/// <summary>Requests that implement this run inside one database transaction (see UnitOfWorkBehavior).</summary>
public interface ITransactionalRequest { }

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}

public interface IApplicationDbContext
{
    DbSet<Category> Categories { get; }
    DbSet<Unit> Units { get; }
    DbSet<Product> Products { get; }
    DbSet<Warehouse> Warehouses { get; }
    DbSet<WarehouseStock> WarehouseStocks { get; }
    DbSet<StockTransaction> StockTransactions { get; }
    DbSet<StockAdjustment> StockAdjustments { get; }
    DbSet<StockTransfer> StockTransfers { get; }
    DbSet<StockReservation> StockReservations { get; }
    DbSet<Supplier> Suppliers { get; }
    DbSet<Customer> Customers { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<GoodsReceipt> GoodsReceipts { get; }
    DbSet<SalesOrder> SalesOrders { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Expense> Expenses { get; }
    DbSet<FinancialTransaction> FinancialTransactions { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<BackgroundJobLog> BackgroundJobLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);
}

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? UserName { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }
}

public sealed record UserInfo(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
public sealed record AuthResult(string AccessToken, string RefreshToken, DateTime ExpiresAt, UserInfo User);
public sealed record UserDto(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles, bool IsActive);

public interface IIdentityService
{
    Task<AuthResult> LoginAsync(string email, string password, string? ipAddress, CancellationToken ct);
    Task<AuthResult> RefreshAsync(string refreshToken, string? ipAddress, CancellationToken ct);
    Task LogoutAsync(string? refreshToken, CancellationToken ct);
    Task<PagedResult<UserDto>> GetUsersAsync(PageQuery page, CancellationToken ct);
    Task<IReadOnlyList<Guid>> GetUserIdsWithPermissionAsync(string permission, CancellationToken ct);
}

public interface INotificationService
{
    /// <summary>Queues a notification for every user holding the permission. Saved with the handler's SaveChanges, pushed after commit.</summary>
    Task NotifyPermissionAsync(string permission, string title, string message, CancellationToken ct);
    Task FlushAsync(CancellationToken ct);
}

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default);
}

public class NotFoundException(string entity, object key) : Exception($"{entity} '{key}' was not found.");
public class ConflictException(string message) : Exception(message);
public class UnauthorizedException(string message) : Exception(message);

public static class Fail
{
    /// <summary>Validation error shown next to a form field (400 with an `errors` dictionary).</summary>
    public static ValidationException Field(string field, string message) =>
        new(new[] { new ValidationFailure(field, message) });
}

public class PageQuery
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
}
