using SmartFlow.Domain.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;
using Xunit;

namespace SmartFlow.Domain.Tests;

public class OrderTotalsTests
{
    [Fact]
    public void Applies_discount_before_tax_and_rounds_to_two_decimals()
    {
        var t = OrderTotals.Calculate([(2m, 100m), (1m, 50.555m)], discountPercent: 10, taxPercent: 14);
        Assert.Equal(250.56m, t.Subtotal);
        Assert.Equal(25.06m, t.DiscountAmount);
        Assert.Equal(31.57m, t.TaxAmount);
        Assert.Equal(257.07m, t.Total);
    }
}

public class WarehouseStockTests
{
    private static WarehouseStock StockOf(decimal qty) { var s = new WarehouseStock(); s.Increase(qty); return s; }

    [Fact]
    public void Cannot_reserve_more_than_is_available()
    {
        var s = StockOf(10);
        s.Reserve(7);
        Assert.Throws<DomainException>(() => s.Reserve(4));
        Assert.Equal(3, s.Available);
    }

    [Fact]
    public void Reserved_stock_cannot_be_removed_or_transferred()
    {
        var s = StockOf(10);
        s.Reserve(8);
        Assert.Throws<DomainException>(() => s.Decrease(3));
    }

    [Fact]
    public void Fulfilling_a_reservation_removes_goods_and_reservation_together()
    {
        var s = StockOf(10);
        s.Reserve(4);
        s.Fulfil(4);
        Assert.Equal(6, s.Quantity);
        Assert.Equal(0, s.ReservedQuantity);
    }

    [Fact]
    public void Adjustment_cannot_drop_stock_below_the_reserved_quantity()
    {
        var s = StockOf(10);
        s.Reserve(6);
        Assert.Throws<DomainException>(() => s.Adjust(-5));
        s.Adjust(-4);
        Assert.Equal(6, s.Quantity);
    }
}

public class PurchaseOrderTests
{
    private static PurchaseOrder NewOrder() =>
        PurchaseOrder.Create("PO-1", Guid.NewGuid(), [(Guid.NewGuid(), 5m, 10m)], 0, 14);

    [Fact]
    public void Happy_path_draft_to_received()
    {
        var o = NewOrder();
        o.Submit(); o.Approve(); o.MarkReceived();
        Assert.Equal(PurchaseOrderStatus.Received, o.Status);
        Assert.Equal(57m, o.Total);
    }

    [Fact]
    public void An_already_approved_order_cannot_be_approved_again()
    {
        var o = NewOrder();
        o.Submit(); o.Approve();
        Assert.Throws<DomainException>(() => o.Approve());
    }

    [Fact]
    public void Goods_cannot_be_received_before_approval_or_twice()
    {
        var o = NewOrder();
        o.Submit();
        Assert.Throws<DomainException>(() => o.MarkReceived());
        o.Approve(); o.MarkReceived();
        Assert.Throws<DomainException>(() => o.MarkReceived());
    }

    [Fact]
    public void A_rejected_order_stays_rejected() 
    {
        var o = NewOrder();
        o.Submit(); o.Reject();
        Assert.Throws<DomainException>(() => o.Approve());
    }

    [Fact]
    public void An_order_needs_lines() =>
        Assert.Throws<DomainException>(() => PurchaseOrder.Create("PO-2", Guid.NewGuid(), [], 0, 0));
}

public class SalesOrderAndInvoiceTests
{
    private static SalesOrder NewOrder() => SalesOrder.Create("SO-1", Guid.NewGuid(),
        [new SalesOrderItem { ProductId = Guid.NewGuid(), Quantity = 2, UnitPrice = 100, UnitCost = 60 }], 0, 0);

    [Fact]
    public void Confirm_only_works_once()
    {
        var o = NewOrder();
        o.Confirm();
        Assert.Throws<DomainException>(() => o.Confirm());
    }

    [Fact]
    public void Completed_orders_cannot_be_cancelled()
    {
        var o = NewOrder();
        o.Confirm(); o.Complete();
        Assert.Throws<DomainException>(() => o.Cancel());
    }

    [Fact]
    public void Payment_cannot_exceed_the_remaining_balance()
    {
        var invoice = new Invoice { Total = 200 };
        invoice.ApplyPayment(150);
        Assert.Throws<DomainException>(() => invoice.ApplyPayment(60));
        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
        invoice.ApplyPayment(50);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0, invoice.Balance);
    }

    [Fact]
    public void Invoice_with_payments_cannot_be_cancelled()
    {
        var invoice = new Invoice { Total = 100 };
        invoice.ApplyPayment(10);
        Assert.Throws<DomainException>(() => invoice.Cancel());
    }
}
