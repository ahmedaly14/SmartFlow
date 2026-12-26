using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Infrastructure.Persistence;

namespace SmartFlow.Application.Tests;

public sealed class FakeUser : ICurrentUser
{
    public Guid? UserId { get; } = Guid.NewGuid();
    public string? UserName => "tester";
    public string? IpAddress => "127.0.0.1";
    public bool IsAuthenticated => true;
}

public sealed class FakeNotifications : INotificationService
{
    public List<string> Sent { get; } = [];
    public Task NotifyPermissionAsync(string permission, string title, string message, CancellationToken ct) { Sent.Add($"{permission}:{title}"); return Task.CompletedTask; }
    public Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Each test gets its own in-memory database. Open a second context on the same name to see what was really saved.</summary>
public sealed class TestDb
{
    public string Name { get; } = Guid.NewGuid().ToString();
    public FakeUser User { get; } = new();
    public FakeNotifications Notifications { get; } = new();

    public ApplicationDbContext NewContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Name)
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options);

    public async Task<Seeded> SeedAsync(decimal stockQuantity = 10, decimal minimumStock = 2)
    {
        await using var db = NewContext();
        var category = new Category { Name = "Electronics" };
        var product = new Product { Name = "Mouse", Sku = "PRD-1", CategoryId = category.Id, PurchasePrice = 60, SellingPrice = 100, MinimumStock = minimumStock };
        var warehouse = new Warehouse { Name = "Main" };
        var second = new Warehouse { Name = "Branch" };
        var customer = new Customer { Name = "Al-Noor" };
        var supplier = new Supplier { Name = "Nile Tech" };
        var stock = new WarehouseStock { ProductId = product.Id, WarehouseId = warehouse.Id };
        stock.Increase(stockQuantity);
        db.AddRange(category, product, warehouse, second, customer, supplier, stock);
        await db.SaveChangesAsync();
        return new Seeded(category.Id, product.Id, warehouse.Id, second.Id, customer.Id, supplier.Id);
    }
}

public sealed record Seeded(Guid CategoryId, Guid ProductId, Guid WarehouseId, Guid SecondWarehouseId, Guid CustomerId, Guid SupplierId);
