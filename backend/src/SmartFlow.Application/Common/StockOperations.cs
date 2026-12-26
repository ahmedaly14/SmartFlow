using Microsoft.EntityFrameworkCore;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;
using SmartFlow.Domain.Security;

namespace SmartFlow.Application.Common;

public static class StockOperations
{
    /// <summary>Finds the stock row (including rows added earlier in this unit of work) or creates an empty one.</summary>
    public static async Task<WarehouseStock> GetOrCreateAsync(IApplicationDbContext db, Guid productId, Guid warehouseId, CancellationToken ct)
    {
        var local = db.WarehouseStocks.Local.FirstOrDefault(s => s.ProductId == productId && s.WarehouseId == warehouseId);
        if (local is not null) return local;
        var stock = await db.WarehouseStocks.FirstOrDefaultAsync(s => s.ProductId == productId && s.WarehouseId == warehouseId, ct);
        if (stock is null)
        {
            stock = new WarehouseStock { ProductId = productId, WarehouseId = warehouseId };
            db.WarehouseStocks.Add(stock);
        }
        return stock;
    }

    public static void Record(IApplicationDbContext db, ICurrentUser user, Guid productId, Guid warehouseId, decimal signedQuantity,
        StockTransactionType type, string referenceType, Guid referenceId, string? note = null) =>
        db.StockTransactions.Add(new StockTransaction
        {
            ProductId = productId, WarehouseId = warehouseId, Quantity = signedQuantity, Type = type,
            ReferenceType = referenceType, ReferenceId = referenceId, Note = note, CreatedBy = user.UserName,
        });

    public static async Task NotifyIfLowAsync(IApplicationDbContext db, INotificationService notifications, WarehouseStock stock, CancellationToken ct)
    {
        var product = await db.Products.Where(p => p.Id == stock.ProductId).Select(p => new { p.Name, p.MinimumStock }).FirstOrDefaultAsync(ct);
        if (product is null || stock.Available > product.MinimumStock) return;
        var warehouse = await db.Warehouses.Where(w => w.Id == stock.WarehouseId).Select(w => w.Name).FirstOrDefaultAsync(ct);
        await notifications.NotifyPermissionAsync(Permissions.Write("inventory"), "Low stock",
            $"{product.Name} is down to {stock.Available:0.###} in {warehouse}.", ct);
    }
}
