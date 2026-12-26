using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Features.Catalog;
using SmartFlow.Application.Features.Finance;
using SmartFlow.Application.Features.Inventory;
using SmartFlow.Application.Features.Purchasing;
using SmartFlow.Application.Features.Sales;
using SmartFlow.Domain.Common;
using SmartFlow.Domain.Enums;
using Xunit;

namespace SmartFlow.Application.Tests;

public class ProductTests
{
    [Fact]
    public async Task Cannot_create_a_product_with_a_duplicate_sku()
    {
        var t = new TestDb(); var s = await t.SeedAsync();
        await using var db = t.NewContext();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => new CreateProductHandler(db).Handle(
            new CreateProductCommand("Other", "prd-1", null, null, s.CategoryId, null, 10, 20, 1), default));
        Assert.Contains(ex.Errors, e => e.PropertyName == "sku");
    }

    [Fact]
    public async Task Cannot_create_a_product_without_a_valid_category()
    {
        var t = new TestDb(); await t.SeedAsync();
        await using var db = t.NewContext();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => new CreateProductHandler(db).Handle(
            new CreateProductCommand("Other", "NEW-1", null, null, Guid.NewGuid(), null, 10, 20, 1), default));
        Assert.Contains(ex.Errors, e => e.PropertyName == "categoryId");
    }

    [Fact]
    public void Validator_rejects_negative_prices()
    {
        var result = new CreateProductValidator().Validate(new CreateProductCommand("A", "S", null, null, Guid.NewGuid(), null, -1, 5, 0));
        Assert.False(result.IsValid);
    }
}

public class SalesTests
{
    private static CreateSalesOrderCommand Order(Seeded s, decimal qty) =>
        new(s.CustomerId, 0, 14, [new SalesLineInput(s.ProductId, qty, 100)]);

    [Fact]
    public async Task Cannot_sell_more_stock_than_is_available_and_nothing_is_left_half_done()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 5);
        await using (var db = t.NewContext())
            await Assert.ThrowsAsync<DomainException>(() => new CreateSalesOrderHandler(db, t.Notifications).Handle(Order(s, 6), default));

        await using var check = t.NewContext();
        Assert.Empty(await check.SalesOrders.ToListAsync());
        Assert.Equal(0, (await check.WarehouseStocks.SingleAsync()).ReservedQuantity);
    }

    [Fact]
    public async Task Creating_an_order_reserves_stock_and_cancelling_releases_it()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 10);
        SalesOrderDto order;
        await using (var db = t.NewContext()) order = await new CreateSalesOrderHandler(db, t.Notifications).Handle(Order(s, 4), default);

        await using (var db = t.NewContext())
        {
            var stock = await db.WarehouseStocks.SingleAsync();
            Assert.Equal(4, stock.ReservedQuantity);
            Assert.Equal(6, stock.Available);
        }
        Assert.Equal(SalesOrderStatus.PendingApproval, order.Status);
        Assert.Equal(456m, order.Total);   // 4 x 100 + 14% tax

        await using (var db = t.NewContext()) await new CancelSalesOrderHandler(db).Handle(new CancelSalesOrderCommand(order.Id), default);
        await using var after = t.NewContext();
        Assert.Equal(0, (await after.WarehouseStocks.SingleAsync()).ReservedQuantity);
    }

    [Fact]
    public async Task An_order_cannot_be_confirmed_twice()
    {
        var t = new TestDb(); var s = await t.SeedAsync();
        SalesOrderDto order;
        await using (var db = t.NewContext()) order = await new CreateSalesOrderHandler(db, t.Notifications).Handle(Order(s, 1), default);
        await using (var db = t.NewContext()) await new ConfirmSalesOrderHandler(db).Handle(new ConfirmSalesOrderCommand(order.Id), default);
        await using var again = t.NewContext();
        await Assert.ThrowsAsync<DomainException>(() => new ConfirmSalesOrderHandler(again).Handle(new ConfirmSalesOrderCommand(order.Id), default));
    }

    [Fact]
    public async Task Paying_in_full_completes_the_order_and_ships_the_reserved_goods()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 10);
        SalesOrderDto order;
        await using (var db = t.NewContext()) order = await new CreateSalesOrderHandler(db, t.Notifications).Handle(Order(s, 3), default);
        await using (var db = t.NewContext()) await new ConfirmSalesOrderHandler(db).Handle(new ConfirmSalesOrderCommand(order.Id), default);
        Guid invoiceId; decimal total;
        await using (var db = t.NewContext()) { var i = await db.Invoices.SingleAsync(); invoiceId = i.Id; total = i.Total; }

        // Overpaying is a field error on "amount", and changes nothing.
        await using (var db = t.NewContext())
        {
            var ex = await Assert.ThrowsAsync<ValidationException>(() => new CreatePaymentHandler(db, t.User, t.Notifications)
                .Handle(new CreatePaymentCommand(invoiceId, total + 1, PaymentMethod.Cash), default));
            Assert.Contains(ex.Errors, e => e.PropertyName == "amount");
        }

        await using (var db = t.NewContext()) await new CreatePaymentHandler(db, t.User, t.Notifications)
            .Handle(new CreatePaymentCommand(invoiceId, total, PaymentMethod.Card), default);

        await using var check = t.NewContext();
        var stock = await check.WarehouseStocks.SingleAsync();
        Assert.Equal(7, stock.Quantity);
        Assert.Equal(0, stock.ReservedQuantity);
        Assert.Equal(SalesOrderStatus.Completed, (await check.SalesOrders.SingleAsync()).Status);
        Assert.Equal(InvoiceStatus.Paid, (await check.Invoices.SingleAsync()).Status);
        Assert.Single(await check.StockTransactions.Where(x => x.Type == StockTransactionType.SaleDispatch).ToListAsync());
    }
}

public class PurchasingTests
{
    private static async Task<PurchaseOrderDto> NewOrderAsync(TestDb t, Seeded s)
    {
        await using var db = t.NewContext();
        return await new CreatePurchaseOrderHandler(db).Handle(new CreatePurchaseOrderCommand(s.SupplierId, 0, 0, [new PurchaseLineInput(s.ProductId, 5, 60)]), default);
    }

    [Fact]
    public async Task An_already_approved_order_cannot_be_approved_again()
    {
        var t = new TestDb(); var s = await t.SeedAsync();
        var po = await NewOrderAsync(t, s);
        await using (var db = t.NewContext()) await new SubmitPurchaseOrderHandler(db, t.Notifications).Handle(new SubmitPurchaseOrderCommand(po.Id), default);
        await using (var db = t.NewContext()) await new ApprovePurchaseOrderHandler(db).Handle(new ApprovePurchaseOrderCommand(po.Id), default);
        await using var again = t.NewContext();
        await Assert.ThrowsAsync<DomainException>(() => new ApprovePurchaseOrderHandler(again).Handle(new ApprovePurchaseOrderCommand(po.Id), default));
    }

    [Fact]
    public async Task Receiving_an_approved_order_adds_stock_and_writes_a_ledger_entry_once()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 10);
        var po = await NewOrderAsync(t, s);
        await using (var db = t.NewContext()) await new SubmitPurchaseOrderHandler(db, t.Notifications).Handle(new SubmitPurchaseOrderCommand(po.Id), default);
        await using (var db = t.NewContext()) await new ApprovePurchaseOrderHandler(db).Handle(new ApprovePurchaseOrderCommand(po.Id), default);
        await using (var db = t.NewContext()) await new ReceivePurchaseOrderHandler(db, t.User).Handle(new ReceivePurchaseOrderCommand(s.WarehouseId) { Id = po.Id }, default);

        await using (var check = t.NewContext())
        {
            Assert.Equal(15, (await check.WarehouseStocks.SingleAsync()).Quantity);
            Assert.Single(await check.StockTransactions.Where(x => x.Type == StockTransactionType.PurchaseReceipt).ToListAsync());
        }
        await using var again = t.NewContext();
        await Assert.ThrowsAsync<DomainException>(() => new ReceivePurchaseOrderHandler(again, t.User).Handle(new ReceivePurchaseOrderCommand(s.WarehouseId) { Id = po.Id }, default));
    }
}

public class InventoryTests
{
    [Fact]
    public async Task Transfer_moves_stock_between_warehouses_and_records_both_sides()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 10);
        await using (var db = t.NewContext()) await new TransferStockHandler(db, t.User, t.Notifications)
            .Handle(new TransferStockCommand(s.WarehouseId, s.SecondWarehouseId, s.ProductId, 4), default);

        await using var check = t.NewContext();
        var rows = await check.WarehouseStocks.ToListAsync();
        Assert.Equal(6, rows.Single(r => r.WarehouseId == s.WarehouseId).Quantity);
        Assert.Equal(4, rows.Single(r => r.WarehouseId == s.SecondWarehouseId).Quantity);
        Assert.Equal(2, await check.StockTransactions.CountAsync(x => x.ReferenceType == "StockTransfer"));
    }

    [Fact]
    public async Task Transfer_of_more_than_is_available_changes_nothing()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 3);
        await using (var db = t.NewContext())
            await Assert.ThrowsAsync<DomainException>(() => new TransferStockHandler(db, t.User, t.Notifications)
                .Handle(new TransferStockCommand(s.WarehouseId, s.SecondWarehouseId, s.ProductId, 4), default));

        await using var check = t.NewContext();
        Assert.Equal(3, (await check.WarehouseStocks.SingleAsync()).Quantity);
        Assert.Empty(await check.StockTransfers.ToListAsync());
    }

    [Fact]
    public async Task Adjustment_below_the_reserved_quantity_is_a_field_error()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 10);
        await using (var db = t.NewContext()) await new CreateSalesOrderHandler(db, t.Notifications)
            .Handle(new CreateSalesOrderCommand(s.CustomerId, 0, 0, [new SalesLineInput(s.ProductId, 8, 100)]), default);
        await using var adjust = t.NewContext();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => new AdjustStockHandler(adjust, t.User, t.Notifications)
            .Handle(new AdjustStockCommand(s.WarehouseId, s.ProductId, -5, "count"), default));
        Assert.Contains(ex.Errors, e => e.PropertyName == "quantity");
    }

    [Fact]
    public async Task Taking_stock_down_to_the_minimum_raises_a_low_stock_alert()
    {
        var t = new TestDb(); var s = await t.SeedAsync(stockQuantity: 10, minimumStock: 5);
        await using var db = t.NewContext();
        await new AdjustStockHandler(db, t.User, t.Notifications).Handle(new AdjustStockCommand(s.WarehouseId, s.ProductId, -6, "damaged"), default);
        Assert.Contains(t.Notifications.Sent, x => x.EndsWith("Low stock"));
    }
}
