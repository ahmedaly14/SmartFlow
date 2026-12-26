using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Application.Features.Inventory;

public sealed record StockRowDto(Guid Id, Guid ProductId, string ProductName, string Sku, Guid WarehouseId, string WarehouseName,
    decimal Quantity, decimal ReservedQuantity, decimal Available, decimal MinimumStock);

public sealed record GetStockQuery(PageQuery Page, Guid? WarehouseId, bool LowOnly) : IRequest<PagedResult<StockRowDto>>;
public sealed record AdjustStockCommand(Guid WarehouseId, Guid ProductId, decimal Quantity, string Reason) : IRequest<StockRowDto>, ITransactionalRequest;
public sealed record TransferStockCommand(Guid FromWarehouseId, Guid ToWarehouseId, Guid ProductId, decimal Quantity) : IRequest, ITransactionalRequest;

internal static class StockMap
{
    public static readonly Expression<Func<WarehouseStock, StockRowDto>> ToDto = s => new StockRowDto(s.Id, s.ProductId, s.Product!.Name, s.Product!.Sku,
        s.WarehouseId, s.Warehouse!.Name, s.Quantity, s.ReservedQuantity, s.Quantity - s.ReservedQuantity, s.Product!.MinimumStock);
}

public sealed class AdjustStockValidator : AbstractValidator<AdjustStockCommand>
{
    public AdjustStockValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).NotEqual(0).WithMessage("Enter a positive or negative quantity.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

public sealed class TransferStockValidator : AbstractValidator<TransferStockCommand>
{
    public TransferStockValidator()
    {
        RuleFor(x => x.FromWarehouseId).NotEmpty();
        RuleFor(x => x.ToWarehouseId).NotEmpty().NotEqual(x => x.FromWarehouseId).WithMessage("Choose a different destination warehouse.");
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

public sealed class GetStockHandler(IApplicationDbContext db) : IRequestHandler<GetStockQuery, PagedResult<StockRowDto>>
{
    private static readonly Dictionary<string, Expression<Func<WarehouseStock, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sku"] = s => s.Product!.Sku, ["productName"] = s => s.Product!.Name, ["warehouseName"] = s => s.Warehouse!.Name,
        ["quantity"] = s => s.Quantity, ["reservedQuantity"] = s => s.ReservedQuantity, ["available"] = s => s.Quantity - s.ReservedQuantity,
        ["minimumStock"] = s => s.Product!.MinimumStock,
    };

    public async Task<PagedResult<StockRowDto>> Handle(GetStockQuery r, CancellationToken ct)
    {
        var q = db.WarehouseStocks.AsNoTracking().AsQueryable();
        if (r.WarehouseId is { } w) q = q.Where(s => s.WarehouseId == w);
        if (r.LowOnly) q = q.Where(s => s.Quantity - s.ReservedQuantity <= s.Product!.MinimumStock);
        if (r.Page.Term() is { } t) q = q.Where(s => s.Product!.Name.Contains(t) || s.Product!.Sku.Contains(t));
        return await q.ApplySort(r.Page, Sort, "productName").ToPagedAsync(r.Page, StockMap.ToDto, ct);
    }
}

public sealed class AdjustStockHandler(IApplicationDbContext db, ICurrentUser user, INotificationService notifications)
    : IRequestHandler<AdjustStockCommand, StockRowDto>
{
    public async Task<StockRowDto> Handle(AdjustStockCommand r, CancellationToken ct)
    {
        if (!await db.Warehouses.AnyAsync(w => w.Id == r.WarehouseId, ct)) throw Fail.Field("warehouseId", "Select a valid warehouse.");
        if (!await db.Products.AnyAsync(p => p.Id == r.ProductId, ct)) throw Fail.Field("productId", "Select a valid product.");

        var stock = await StockOperations.GetOrCreateAsync(db, r.ProductId, r.WarehouseId, ct);
        if (stock.Quantity + r.Quantity < stock.ReservedQuantity)
            throw Fail.Field("quantity", "Adjustment would drop stock below the reserved quantity.");

        stock.Adjust(r.Quantity);
        var adjustment = new StockAdjustment { WarehouseId = r.WarehouseId, ProductId = r.ProductId, QuantityChange = r.Quantity, Reason = r.Reason.Trim() };
        db.StockAdjustments.Add(adjustment);
        StockOperations.Record(db, user, r.ProductId, r.WarehouseId, r.Quantity,
            r.Quantity > 0 ? StockTransactionType.AdjustmentIn : StockTransactionType.AdjustmentOut, nameof(StockAdjustment), adjustment.Id, adjustment.Reason);
        if (r.Quantity < 0) await StockOperations.NotifyIfLowAsync(db, notifications, stock, ct);

        await db.SaveChangesAsync(ct);
        return await db.WarehouseStocks.AsNoTracking().Where(s => s.Id == stock.Id).Select(StockMap.ToDto).FirstAsync(ct);
    }
}

public sealed class TransferStockHandler(IApplicationDbContext db, ICurrentUser user, INotificationService notifications)
    : IRequestHandler<TransferStockCommand>
{
    public async Task Handle(TransferStockCommand r, CancellationToken ct)
    {
        var warehouses = await db.Warehouses.Where(w => w.Id == r.FromWarehouseId || w.Id == r.ToWarehouseId).CountAsync(ct);
        if (warehouses != 2) throw Fail.Field("toWarehouseId", "Select valid warehouses.");
        if (!await db.Products.AnyAsync(p => p.Id == r.ProductId, ct)) throw Fail.Field("productId", "Select a valid product.");

        var from = await StockOperations.GetOrCreateAsync(db, r.ProductId, r.FromWarehouseId, ct);
        var to = await StockOperations.GetOrCreateAsync(db, r.ProductId, r.ToWarehouseId, ct);
        from.Decrease(r.Quantity);   // DomainException (409) when available stock is not enough
        to.Increase(r.Quantity);

        var transfer = new StockTransfer { FromWarehouseId = r.FromWarehouseId, ToWarehouseId = r.ToWarehouseId };
        transfer.Items.Add(new StockTransferItem { ProductId = r.ProductId, Quantity = r.Quantity });
        db.StockTransfers.Add(transfer);
        StockOperations.Record(db, user, r.ProductId, r.FromWarehouseId, -r.Quantity, StockTransactionType.TransferOut, nameof(StockTransfer), transfer.Id);
        StockOperations.Record(db, user, r.ProductId, r.ToWarehouseId, r.Quantity, StockTransactionType.TransferIn, nameof(StockTransfer), transfer.Id);
        await StockOperations.NotifyIfLowAsync(db, notifications, from, ct);

        await db.SaveChangesAsync(ct);
    }
}
