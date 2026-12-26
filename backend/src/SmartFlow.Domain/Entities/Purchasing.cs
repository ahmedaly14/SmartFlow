using SmartFlow.Domain.Common;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Domain.Entities;

public class PurchaseOrder : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public Supplier? Supplier { get; set; }
    public DateTime OrderDate { get; private set; } = DateTime.UtcNow;
    public PurchaseOrderStatus Status { get; private set; } = PurchaseOrderStatus.Draft;
    public decimal DiscountPercent { get; private set; }
    public decimal TaxPercent { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public List<PurchaseOrderItem> Lines { get; private set; } = new();

    private PurchaseOrder() { }

    public static PurchaseOrder Create(string number, Guid supplierId, IEnumerable<(Guid ProductId, decimal Quantity, decimal UnitCost)> lines,
        decimal discountPercent, decimal taxPercent)
    {
        var items = lines.Select(l => new PurchaseOrderItem { ProductId = l.ProductId, Quantity = l.Quantity, UnitCost = l.UnitCost }).ToList();
        if (items.Count == 0) throw new DomainException("An order needs at least one line.");
        var order = new PurchaseOrder { Number = number, SupplierId = supplierId, Lines = items, DiscountPercent = discountPercent, TaxPercent = taxPercent };
        var t = OrderTotals.Calculate(items.Select(i => (i.Quantity, i.UnitCost)), discountPercent, taxPercent);
        (order.Subtotal, order.DiscountAmount, order.TaxAmount, order.Total) = (t.Subtotal, t.DiscountAmount, t.TaxAmount, t.Total);
        return order;
    }

    public void Submit() => Move(PurchaseOrderStatus.Draft, PurchaseOrderStatus.PendingApproval, "submitted");
    public void Approve() => Move(PurchaseOrderStatus.PendingApproval, PurchaseOrderStatus.Approved, "approved");
    public void Reject() => Move(PurchaseOrderStatus.PendingApproval, PurchaseOrderStatus.Rejected, "rejected");
    public void MarkReceived() => Move(PurchaseOrderStatus.Approved, PurchaseOrderStatus.Received, "received");

    private void Move(PurchaseOrderStatus from, PurchaseOrderStatus to, string verb)
    {
        if (Status != from) throw new DomainException($"Only {from} orders can be {verb}; this order is {Status}.");
        Status = to;
    }
}

public class PurchaseOrderItem : BaseEntity
{
    public Guid PurchaseOrderId { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
}

public class GoodsReceipt : AuditableEntity
{
    public Guid PurchaseOrderId { get; set; }
    public Guid WarehouseId { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public List<GoodsReceiptItem> Items { get; set; } = new();
}

public class GoodsReceiptItem : BaseEntity
{
    public Guid GoodsReceiptId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
}
