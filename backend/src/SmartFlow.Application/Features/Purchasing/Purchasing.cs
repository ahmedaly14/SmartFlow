using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;
using SmartFlow.Domain.Security;

namespace SmartFlow.Application.Features.Purchasing;

public sealed record PurchaseLineInput(Guid ProductId, decimal Quantity, decimal UnitCost);
public sealed record PurchaseLineDto(Guid ProductId, string ProductName, string Sku, decimal Quantity, decimal UnitCost);
public sealed record PurchaseOrderDto(Guid Id, string Number, Guid SupplierId, string SupplierName, string PartnerName, DateTime OrderDate,
    PurchaseOrderStatus Status, IReadOnlyList<PurchaseLineDto> Lines, decimal DiscountPercent, decimal TaxPercent,
    decimal Subtotal, decimal DiscountAmount, decimal TaxAmount, decimal Total);

public sealed record GetPurchaseOrdersQuery(PageQuery Page, string? Status) : IRequest<PagedResult<PurchaseOrderDto>>;
public sealed record GetPurchaseOrderQuery(Guid Id) : IRequest<PurchaseOrderDto>;
public sealed record CreatePurchaseOrderCommand(Guid SupplierId, decimal DiscountPercent, decimal TaxPercent, List<PurchaseLineInput> Lines) : IRequest<PurchaseOrderDto>;
public sealed record SubmitPurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>, ITransactionalRequest;
public sealed record ApprovePurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>;
public sealed record RejectPurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>;
public sealed record ReceivePurchaseOrderCommand(Guid WarehouseId) : IRequest<PurchaseOrderDto>, ITransactionalRequest { public Guid Id { get; init; } }

public sealed class CreatePurchaseOrderValidator : AbstractValidator<CreatePurchaseOrderCommand>
{
    public CreatePurchaseOrderValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty().WithName("supplierId");
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.TaxPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("Add at least one line.");
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(i => i.ProductId).NotEmpty();
            l.RuleFor(i => i.Quantity).GreaterThan(0).WithMessage("Quantity must be above zero.");
            l.RuleFor(i => i.UnitCost).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class ReceivePurchaseOrderValidator : AbstractValidator<ReceivePurchaseOrderCommand>
{
    public ReceivePurchaseOrderValidator() { RuleFor(x => x.WarehouseId).NotEmpty().WithMessage("Select a warehouse."); }
}

internal static class PurchaseOrderQueries
{
    public static readonly Expression<Func<PurchaseOrder, PurchaseOrderDto>> ToDto = o => new PurchaseOrderDto(o.Id, o.Number, o.SupplierId,
        o.Supplier!.Name, o.Supplier!.Name, o.OrderDate, o.Status,
        o.Lines.Select(l => new PurchaseLineDto(l.ProductId, l.Product!.Name, l.Product!.Sku, l.Quantity, l.UnitCost)).ToList(),
        o.DiscountPercent, o.TaxPercent, o.Subtotal, o.DiscountAmount, o.TaxAmount, o.Total);

    public static Task<PurchaseOrderDto> GetAsync(IApplicationDbContext db, Guid id, CancellationToken ct) =>
        db.PurchaseOrders.AsNoTracking().Where(o => o.Id == id).Select(ToDto).FirstAsync(ct);

    public static async Task<PurchaseOrder> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken ct) =>
        await db.PurchaseOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
        ?? throw new NotFoundException(nameof(PurchaseOrder), id);
}

public sealed class GetPurchaseOrdersHandler(IApplicationDbContext db) : IRequestHandler<GetPurchaseOrdersQuery, PagedResult<PurchaseOrderDto>>
{
    private static readonly Dictionary<string, Expression<Func<PurchaseOrder, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["number"] = o => o.Number, ["partnerName"] = o => o.Supplier!.Name, ["orderDate"] = o => o.OrderDate, ["total"] = o => o.Total, ["status"] = o => o.Status,
    };

    public async Task<PagedResult<PurchaseOrderDto>> Handle(GetPurchaseOrdersQuery r, CancellationToken ct)
    {
        var q = db.PurchaseOrders.AsNoTracking().AsQueryable();
        if (Enum.TryParse<PurchaseOrderStatus>(r.Status, true, out var status)) q = q.Where(o => o.Status == status);
        if (r.Page.Term() is { } t) q = q.Where(o => o.Number.Contains(t) || o.Supplier!.Name.Contains(t));
        return await q.ApplySort(r.Page, Sort, "orderDate", defaultDescending: true).ToPagedAsync(r.Page, PurchaseOrderQueries.ToDto, ct);
    }
}

public sealed class GetPurchaseOrderHandler(IApplicationDbContext db) : IRequestHandler<GetPurchaseOrderQuery, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(GetPurchaseOrderQuery r, CancellationToken ct) =>
        await db.PurchaseOrders.AsNoTracking().Where(o => o.Id == r.Id).Select(PurchaseOrderQueries.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(PurchaseOrder), r.Id);
}

public sealed class CreatePurchaseOrderHandler(IApplicationDbContext db) : IRequestHandler<CreatePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(CreatePurchaseOrderCommand r, CancellationToken ct)
    {
        if (!await db.Suppliers.AnyAsync(s => s.Id == r.SupplierId, ct)) throw Fail.Field("supplierId", "Select a supplier.");
        var ids = r.Lines.Select(l => l.ProductId).Distinct().ToList();
        if (await db.Products.CountAsync(p => ids.Contains(p.Id), ct) != ids.Count) throw Fail.Field("lines", "One or more products do not exist.");

        var number = $"PO-{1001 + await db.PurchaseOrders.IgnoreQueryFilters().CountAsync(ct)}";
        var order = PurchaseOrder.Create(number, r.SupplierId, r.Lines.Select(l => (l.ProductId, l.Quantity, l.UnitCost)), r.DiscountPercent, r.TaxPercent);
        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync(ct);
        return await PurchaseOrderQueries.GetAsync(db, order.Id, ct);
    }
}

public sealed class SubmitPurchaseOrderHandler(IApplicationDbContext db, INotificationService notifications) : IRequestHandler<SubmitPurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(SubmitPurchaseOrderCommand r, CancellationToken ct)
    {
        var order = await PurchaseOrderQueries.LoadAsync(db, r.Id, ct);
        order.Submit();
        await notifications.NotifyPermissionAsync(Permissions.PurchasingApprove, "Approval needed", $"{order.Number} is waiting for manager approval.", ct);
        await db.SaveChangesAsync(ct);
        return await PurchaseOrderQueries.GetAsync(db, order.Id, ct);
    }
}

public sealed class ApprovePurchaseOrderHandler(IApplicationDbContext db) : IRequestHandler<ApprovePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(ApprovePurchaseOrderCommand r, CancellationToken ct)
    {
        var order = await PurchaseOrderQueries.LoadAsync(db, r.Id, ct);
        order.Approve();
        await db.SaveChangesAsync(ct);
        return await PurchaseOrderQueries.GetAsync(db, order.Id, ct);
    }
}

public sealed class RejectPurchaseOrderHandler(IApplicationDbContext db) : IRequestHandler<RejectPurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(RejectPurchaseOrderCommand r, CancellationToken ct)
    {
        var order = await PurchaseOrderQueries.LoadAsync(db, r.Id, ct);
        order.Reject();
        await db.SaveChangesAsync(ct);
        return await PurchaseOrderQueries.GetAsync(db, order.Id, ct);
    }
}

public sealed class ReceivePurchaseOrderHandler(IApplicationDbContext db, ICurrentUser user) : IRequestHandler<ReceivePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<PurchaseOrderDto> Handle(ReceivePurchaseOrderCommand r, CancellationToken ct)
    {
        var order = await PurchaseOrderQueries.LoadAsync(db, r.Id, ct);
        if (!await db.Warehouses.AnyAsync(w => w.Id == r.WarehouseId, ct)) throw Fail.Field("warehouseId", "Select a valid warehouse.");

        order.MarkReceived();   // only Approved orders can be received, and only once
        var receipt = new GoodsReceipt { PurchaseOrderId = order.Id, WarehouseId = r.WarehouseId };
        foreach (var line in order.Lines)
        {
            var stock = await StockOperations.GetOrCreateAsync(db, line.ProductId, r.WarehouseId, ct);
            stock.Increase(line.Quantity);
            receipt.Items.Add(new GoodsReceiptItem { ProductId = line.ProductId, Quantity = line.Quantity });
            StockOperations.Record(db, user, line.ProductId, r.WarehouseId, line.Quantity, StockTransactionType.PurchaseReceipt, nameof(PurchaseOrder), order.Id, order.Number);
        }
        db.GoodsReceipts.Add(receipt);
        db.FinancialTransactions.Add(new FinancialTransaction { Type = FinancialTransactionType.Expense, Amount = order.Total, ReferenceType = nameof(PurchaseOrder), ReferenceId = order.Id });

        await db.SaveChangesAsync(ct);
        return await PurchaseOrderQueries.GetAsync(db, order.Id, ct);
    }
}
