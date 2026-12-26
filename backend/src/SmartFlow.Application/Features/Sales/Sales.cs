using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Application.Features.Sales;

public sealed record SalesLineInput(Guid ProductId, decimal Quantity, decimal UnitPrice);
public sealed record SalesLineDto(Guid ProductId, string ProductName, string Sku, decimal Quantity, decimal UnitPrice, decimal UnitCost);
public sealed record SalesOrderDto(Guid Id, string Number, Guid CustomerId, string CustomerName, string PartnerName, DateTime OrderDate,
    SalesOrderStatus Status, IReadOnlyList<SalesLineDto> Lines, decimal DiscountPercent, decimal TaxPercent,
    decimal Subtotal, decimal DiscountAmount, decimal TaxAmount, decimal Total);

public sealed record GetSalesOrdersQuery(PageQuery Page, string? Status) : IRequest<PagedResult<SalesOrderDto>>;
public sealed record GetSalesOrderQuery(Guid Id) : IRequest<SalesOrderDto>;
/// <summary>Creates the order and reserves stock in one transaction. Fails with 409 if stock is not available.</summary>
public sealed record CreateSalesOrderCommand(Guid CustomerId, decimal DiscountPercent, decimal TaxPercent, List<SalesLineInput> Lines)
    : IRequest<SalesOrderDto>, ITransactionalRequest;
public sealed record ConfirmSalesOrderCommand(Guid Id) : IRequest<SalesOrderDto>, ITransactionalRequest;
public sealed record CancelSalesOrderCommand(Guid Id) : IRequest<SalesOrderDto>, ITransactionalRequest;

public sealed class CreateSalesOrderValidator : AbstractValidator<CreateSalesOrderCommand>
{
    public CreateSalesOrderValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.TaxPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("Add at least one line.");
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(i => i.ProductId).NotEmpty();
            l.RuleFor(i => i.Quantity).GreaterThan(0).WithMessage("Quantity must be above zero.");
            l.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0);
        });
    }
}

internal static class SalesOrderQueries
{
    public static readonly Expression<Func<SalesOrder, SalesOrderDto>> ToDto = o => new SalesOrderDto(o.Id, o.Number, o.CustomerId,
        o.Customer!.Name, o.Customer!.Name, o.OrderDate, o.Status,
        o.Lines.Select(l => new SalesLineDto(l.ProductId, l.Product!.Name, l.Product!.Sku, l.Quantity, l.UnitPrice, l.UnitCost)).ToList(),
        o.DiscountPercent, o.TaxPercent, o.Subtotal, o.DiscountAmount, o.TaxAmount, o.Total);

    public static Task<SalesOrderDto> GetAsync(IApplicationDbContext db, Guid id, CancellationToken ct) =>
        db.SalesOrders.AsNoTracking().Where(o => o.Id == id).Select(ToDto).FirstAsync(ct);

    /// <summary>Loads the order with its lines, reservations and the stock rows they point at.</summary>
    public static async Task<SalesOrder> LoadWithReservationsAsync(IApplicationDbContext db, Guid id, CancellationToken ct) =>
        await db.SalesOrders.Include(o => o.Lines).ThenInclude(l => l.Reservations).ThenInclude(r => r.WarehouseStock)
            .FirstOrDefaultAsync(o => o.Id == id, ct)
        ?? throw new NotFoundException(nameof(SalesOrder), id);
}

public sealed class GetSalesOrdersHandler(IApplicationDbContext db) : IRequestHandler<GetSalesOrdersQuery, PagedResult<SalesOrderDto>>
{
    private static readonly Dictionary<string, Expression<Func<SalesOrder, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["number"] = o => o.Number, ["partnerName"] = o => o.Customer!.Name, ["orderDate"] = o => o.OrderDate, ["total"] = o => o.Total, ["status"] = o => o.Status,
    };

    public async Task<PagedResult<SalesOrderDto>> Handle(GetSalesOrdersQuery r, CancellationToken ct)
    {
        var q = db.SalesOrders.AsNoTracking().AsQueryable();
        if (Enum.TryParse<SalesOrderStatus>(r.Status, true, out var status)) q = q.Where(o => o.Status == status);
        if (r.Page.Term() is { } t) q = q.Where(o => o.Number.Contains(t) || o.Customer!.Name.Contains(t));
        return await q.ApplySort(r.Page, Sort, "orderDate", defaultDescending: true).ToPagedAsync(r.Page, SalesOrderQueries.ToDto, ct);
    }
}

public sealed class GetSalesOrderHandler(IApplicationDbContext db) : IRequestHandler<GetSalesOrderQuery, SalesOrderDto>
{
    public async Task<SalesOrderDto> Handle(GetSalesOrderQuery r, CancellationToken ct) =>
        await db.SalesOrders.AsNoTracking().Where(o => o.Id == r.Id).Select(SalesOrderQueries.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(SalesOrder), r.Id);
}

public sealed class CreateSalesOrderHandler(IApplicationDbContext db, INotificationService notifications)
    : IRequestHandler<CreateSalesOrderCommand, SalesOrderDto>
{
    public async Task<SalesOrderDto> Handle(CreateSalesOrderCommand r, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == r.CustomerId, ct)) throw Fail.Field("customerId", "Select a customer.");
        var ids = r.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != ids.Count) throw Fail.Field("lines", "One or more products do not exist.");

        var items = new List<SalesOrderItem>();
        foreach (var line in r.Lines)
        {
            var product = products[line.ProductId];
            var item = new SalesOrderItem { ProductId = line.ProductId, Quantity = line.Quantity, UnitPrice = line.UnitPrice, UnitCost = product.PurchasePrice };

            // Reserve from the warehouses with the most available stock first.
            var stocks = await db.WarehouseStocks.Where(s => s.ProductId == line.ProductId).ToListAsync(ct);
            var totalAvailable = stocks.Sum(s => s.Available);
            var need = line.Quantity;
            foreach (var stock in stocks.OrderByDescending(s => s.Available))
            {
                if (need <= 0) break;
                var take = Math.Min(need, stock.Available);
                if (take <= 0) continue;
                stock.Reserve(take);
                item.Reservations.Add(new StockReservation { WarehouseStockId = stock.Id, Quantity = take });
                need -= take;
            }
            if (need > 0) throw new DomainException($"Insufficient stock for {product.Name} (available: {totalAvailable:0.###}).");
            items.Add(item);
        }

        var number = $"SO-{5001 + await db.SalesOrders.IgnoreQueryFilters().CountAsync(ct)}";
        var order = SalesOrder.Create(number, r.CustomerId, items, r.DiscountPercent, r.TaxPercent);
        db.SalesOrders.Add(order);
        await notifications.NotifyPermissionAsync(SmartFlow.Domain.Security.Permissions.SalesApprove, "Approval needed", $"{order.Number} is waiting for manager approval.", ct);
        await db.SaveChangesAsync(ct);
        return await SalesOrderQueries.GetAsync(db, order.Id, ct);
    }
}

public sealed class ConfirmSalesOrderHandler(IApplicationDbContext db) : IRequestHandler<ConfirmSalesOrderCommand, SalesOrderDto>
{
    public async Task<SalesOrderDto> Handle(ConfirmSalesOrderCommand r, CancellationToken ct)
    {
        var order = await SalesOrderQueries.LoadWithReservationsAsync(db, r.Id, ct);
        order.Confirm();

        var count = await db.Invoices.IgnoreQueryFilters().CountAsync(ct);
        var invoice = new Invoice { Number = $"INV-{9001 + count}", SalesOrderId = order.Id, CustomerId = order.CustomerId, Total = order.Total };
        invoice.Items.AddRange(order.Lines.Select(l => new InvoiceItem { ProductId = l.ProductId, Quantity = l.Quantity, UnitPrice = l.UnitPrice }));
        db.Invoices.Add(invoice);

        await db.SaveChangesAsync(ct);
        return await SalesOrderQueries.GetAsync(db, order.Id, ct);
    }
}

public sealed class CancelSalesOrderHandler(IApplicationDbContext db) : IRequestHandler<CancelSalesOrderCommand, SalesOrderDto>
{
    public async Task<SalesOrderDto> Handle(CancelSalesOrderCommand r, CancellationToken ct)
    {
        var order = await SalesOrderQueries.LoadWithReservationsAsync(db, r.Id, ct);
        order.Cancel();

        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.SalesOrderId == order.Id, ct);
        invoice?.Cancel();   // DomainException if the customer already paid something

        foreach (var reservation in order.Lines.SelectMany(l => l.Reservations).Where(x => x.Status == ReservationStatus.Active))
        {
            reservation.WarehouseStock!.ReleaseReservation(reservation.Quantity);
            reservation.Status = ReservationStatus.Released;
        }

        await db.SaveChangesAsync(ct);
        return await SalesOrderQueries.GetAsync(db, order.Id, ct);
    }
}

/// <summary>Lets the Finance feature reuse the order loader without exposing the internal query class.</summary>
public static class SalesOrderQueriesAccessor
{
    public static Task<SalesOrder> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken ct) =>
        SalesOrderQueries.LoadWithReservationsAsync(db, id, ct);
}
