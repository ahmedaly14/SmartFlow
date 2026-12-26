using SmartFlow.Domain.Common;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Domain.Entities;

public class SalesOrder : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public Guid CustomerId { get; private set; }
    public Customer? Customer { get; set; }
    public DateTime OrderDate { get; private set; } = DateTime.UtcNow;
    public SalesOrderStatus Status { get; private set; } = SalesOrderStatus.PendingApproval;
    public decimal DiscountPercent { get; private set; }
    public decimal TaxPercent { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public List<SalesOrderItem> Lines { get; private set; } = new();

    private SalesOrder() { }

    public static SalesOrder Create(string number, Guid customerId, IEnumerable<SalesOrderItem> lines, decimal discountPercent, decimal taxPercent)
    {
        var items = lines.ToList();
        if (items.Count == 0) throw new DomainException("An order needs at least one line.");
        var order = new SalesOrder { Number = number, CustomerId = customerId, Lines = items, DiscountPercent = discountPercent, TaxPercent = taxPercent };
        var t = OrderTotals.Calculate(items.Select(i => (i.Quantity, i.UnitPrice)), discountPercent, taxPercent);
        (order.Subtotal, order.DiscountAmount, order.TaxAmount, order.Total) = (t.Subtotal, t.DiscountAmount, t.TaxAmount, t.Total);
        return order;
    }

    public void Confirm()
    {
        if (Status != SalesOrderStatus.PendingApproval) throw new DomainException($"Only PendingApproval orders can be confirmed; this order is {Status}.");
        Status = SalesOrderStatus.Confirmed;
    }

    public void Cancel()
    {
        if (Status is not (SalesOrderStatus.PendingApproval or SalesOrderStatus.Confirmed))
            throw new DomainException($"A {Status} order cannot be cancelled.");
        Status = SalesOrderStatus.Cancelled;
    }

    public void Complete()
    {
        if (Status != SalesOrderStatus.Confirmed) throw new DomainException($"Only Confirmed orders can be completed; this order is {Status}.");
        Status = SalesOrderStatus.Completed;
    }
}

public class SalesOrderItem : BaseEntity
{
    public Guid SalesOrderId { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    /// <summary>Product cost at the time of sale, used for profit reports.</summary>
    public decimal UnitCost { get; set; }
    public List<StockReservation> Reservations { get; set; } = new();
}

public class Invoice : AuditableEntity
{
    public string Number { get; set; } = string.Empty;
    public Guid SalesOrderId { get; set; }
    public SalesOrder? SalesOrder { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTime IssueDate { get; set; } = DateTime.UtcNow;
    public decimal Total { get; set; }
    public decimal PaidAmount { get; private set; }
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Open;
    public List<InvoiceItem> Items { get; set; } = new();
    public decimal Balance => Total - PaidAmount;

    public void ApplyPayment(decimal amount)
    {
        if (Status == InvoiceStatus.Cancelled) throw new DomainException("This invoice is cancelled.");
        if (amount <= 0) throw new DomainException("Payment amount must be greater than zero.");
        if (amount > Balance) throw new DomainException($"Payment ({amount:0.##}) exceeds the remaining balance ({Balance:0.##}).");
        PaidAmount += amount;
        Status = Balance == 0 ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
    }

    public void Cancel()
    {
        if (PaidAmount > 0) throw new DomainException("An invoice with payments cannot be cancelled.");
        Status = InvoiceStatus.Cancelled;
    }
}

public class InvoiceItem : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
