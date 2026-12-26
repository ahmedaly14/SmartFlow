using SmartFlow.Domain.Common;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Domain.Entities;

public class Warehouse : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Location { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Stock of one product in one warehouse. Available = Quantity - ReservedQuantity.</summary>
public class WarehouseStock : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public Guid WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal Quantity { get; private set; }
    public decimal ReservedQuantity { get; private set; }
    /// <summary>SQL Server rowversion: two concurrent writers cannot both win (optimistic concurrency).</summary>
    public byte[] RowVersion { get; set; } = [];

    public decimal Available => Quantity - ReservedQuantity;

    public void Increase(decimal qty)
    {
        if (qty <= 0) throw new DomainException("Quantity must be greater than zero.");
        Quantity += qty;
    }

    /// <summary>Remove stock that is not reserved by anyone.</summary>
    public void Decrease(decimal qty)
    {
        if (qty <= 0) throw new DomainException("Quantity must be greater than zero.");
        if (qty > Available) throw new DomainException($"Insufficient stock: requested {qty:0.###}, available {Available:0.###}.");
        Quantity -= qty;
    }

    public void Reserve(decimal qty)
    {
        if (qty <= 0) throw new DomainException("Quantity must be greater than zero.");
        if (qty > Available) throw new DomainException($"Insufficient stock: requested {qty:0.###}, available {Available:0.###}.");
        ReservedQuantity += qty;
    }

    public void ReleaseReservation(decimal qty)
    {
        if (qty <= 0 || qty > ReservedQuantity) throw new DomainException("Invalid reservation release.");
        ReservedQuantity -= qty;
    }

    /// <summary>Goods leave the warehouse against a reservation.</summary>
    public void Fulfil(decimal qty)
    {
        if (qty <= 0 || qty > ReservedQuantity) throw new DomainException("Invalid reservation fulfilment.");
        ReservedQuantity -= qty;
        Quantity -= qty;
    }

    public void Adjust(decimal delta)
    {
        if (delta == 0) throw new DomainException("Adjustment cannot be zero.");
        if (Quantity + delta < ReservedQuantity) throw new DomainException("Adjustment would drop stock below the reserved quantity.");
        Quantity += delta;
    }
}

/// <summary>Immutable ledger row. Mistakes are corrected with a reversing transaction, never an edit.</summary>
public class StockTransaction : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public Guid WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    /// <summary>Signed: positive = stock in, negative = stock out.</summary>
    public decimal Quantity { get; set; }
    public StockTransactionType Type { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
}

public class StockAdjustment : AuditableEntity
{
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public decimal QuantityChange { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class StockTransfer : AuditableEntity
{
    public Guid FromWarehouseId { get; set; }
    public Guid ToWarehouseId { get; set; }
    public string Status { get; set; } = "Completed";
    public ICollection<StockTransferItem> Items { get; set; } = new List<StockTransferItem>();
}

public class StockTransferItem : BaseEntity
{
    public Guid StockTransferId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
}

public class StockReservation : BaseEntity
{
    public Guid SalesOrderItemId { get; set; }
    public Guid WarehouseStockId { get; set; }
    public WarehouseStock? WarehouseStock { get; set; }
    public decimal Quantity { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;
}
