namespace SmartFlow.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
}

public abstract class AuditableEntity : BaseEntity
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }
}

/// <summary>A business rule was violated (maps to HTTP 409).</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

public readonly record struct OrderTotals(decimal Subtotal, decimal DiscountAmount, decimal TaxAmount, decimal Total)
{
    public static OrderTotals Calculate(IEnumerable<(decimal Quantity, decimal UnitPrice)> lines, decimal discountPercent, decimal taxPercent)
    {
        var subtotal = Round(lines.Sum(l => l.Quantity * l.UnitPrice));
        var discount = Round(subtotal * discountPercent / 100m);
        var tax = Round((subtotal - discount) * taxPercent / 100m);
        return new OrderTotals(subtotal, discount, tax, Round(subtotal - discount + tax));
    }

    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
