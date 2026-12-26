using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Application.Features.Catalog;

public sealed record ProductDto(Guid Id, string Name, string Sku, string? Barcode, string? Description, Guid CategoryId, string CategoryName,
    Guid? UnitId, string? UnitName, decimal PurchasePrice, decimal SellingPrice, decimal MinimumStock, bool IsActive);

public sealed record GetProductsQuery(PageQuery Page) : IRequest<PagedResult<ProductDto>>;
public sealed record GetProductQuery(Guid Id) : IRequest<ProductDto>;
public sealed record CreateProductCommand(string Name, string Sku, string? Barcode, string? Description, Guid CategoryId, Guid? UnitId,
    decimal PurchasePrice, decimal SellingPrice, decimal MinimumStock, bool IsActive = true) : IRequest<ProductDto>;
public sealed record UpdateProductCommand(string Name, string Sku, string? Barcode, string? Description, Guid CategoryId, Guid? UnitId,
    decimal PurchasePrice, decimal SellingPrice, decimal MinimumStock, bool IsActive = true) : IRequest<ProductDto> { public Guid Id { get; init; } }
public sealed record DeleteProductCommand(Guid Id) : IRequest;

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.PurchasePrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumStock).GreaterThanOrEqualTo(0);
    }
}
public sealed class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.PurchasePrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumStock).GreaterThanOrEqualTo(0);
    }
}

internal static class ProductMap
{
    public static readonly Expression<Func<Product, ProductDto>> ToDto = p => new ProductDto(p.Id, p.Name, p.Sku, p.Barcode, p.Description,
        p.CategoryId, p.Category!.Name, p.UnitId, p.Unit != null ? p.Unit.Name : null, p.PurchasePrice, p.SellingPrice, p.MinimumStock, p.IsActive);

    public static async Task EnsureReferencesAsync(IApplicationDbContext db, Guid categoryId, Guid? unitId, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId, ct)) throw Fail.Field("categoryId", "Select a valid category.");
        if (unitId is { } u && !await db.Units.AnyAsync(x => x.Id == u, ct)) throw Fail.Field("unitId", "Select a valid unit.");
    }
}

public sealed class GetProductsHandler(IApplicationDbContext db) : IRequestHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    private static readonly Dictionary<string, Expression<Func<Product, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = p => p.Name, ["sku"] = p => p.Sku, ["categoryName"] = p => p.Category!.Name, ["unitName"] = p => p.Unit!.Name,
        ["purchasePrice"] = p => p.PurchasePrice, ["sellingPrice"] = p => p.SellingPrice, ["minimumStock"] = p => p.MinimumStock,
    };

    public async Task<PagedResult<ProductDto>> Handle(GetProductsQuery r, CancellationToken ct)
    {
        var q = db.Products.AsNoTracking();
        if (r.Page.Term() is { } t) q = q.Where(p => p.Name.Contains(t) || p.Sku.Contains(t) || (p.Barcode != null && p.Barcode.Contains(t)));
        return await q.ApplySort(r.Page, Sort, "name").ToPagedAsync(r.Page, ProductMap.ToDto, ct);
    }
}

public sealed class GetProductHandler(IApplicationDbContext db) : IRequestHandler<GetProductQuery, ProductDto>
{
    public async Task<ProductDto> Handle(GetProductQuery r, CancellationToken ct) =>
        await db.Products.AsNoTracking().Where(p => p.Id == r.Id).Select(ProductMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Product), r.Id);
}

public sealed class CreateProductHandler(IApplicationDbContext db) : IRequestHandler<CreateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(CreateProductCommand r, CancellationToken ct)
    {
        var sku = r.Sku.Trim();
        if (await db.Products.AnyAsync(p => p.Sku == sku, ct)) throw Fail.Field("sku", "SKU already exists.");
        if (!string.IsNullOrWhiteSpace(r.Barcode) && await db.Products.AnyAsync(p => p.Barcode == r.Barcode, ct)) throw Fail.Field("barcode", "Barcode already exists.");
        await ProductMap.EnsureReferencesAsync(db, r.CategoryId, r.UnitId, ct);

        var e = new Product
        {
            Name = r.Name.Trim(), Sku = sku, Barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim(), Description = r.Description,
            CategoryId = r.CategoryId, UnitId = r.UnitId, PurchasePrice = r.PurchasePrice, SellingPrice = r.SellingPrice,
            MinimumStock = r.MinimumStock, IsActive = r.IsActive,
        };
        db.Products.Add(e);
        await db.SaveChangesAsync(ct);
        return await db.Products.AsNoTracking().Where(p => p.Id == e.Id).Select(ProductMap.ToDto).FirstAsync(ct);
    }
}

public sealed class UpdateProductHandler(IApplicationDbContext db) : IRequestHandler<UpdateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(UpdateProductCommand r, CancellationToken ct)
    {
        var e = await db.Products.FirstOrDefaultAsync(p => p.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Product), r.Id);
        var sku = r.Sku.Trim();
        if (await db.Products.AnyAsync(p => p.Sku == sku && p.Id != r.Id, ct)) throw Fail.Field("sku", "SKU already exists.");
        if (!string.IsNullOrWhiteSpace(r.Barcode) && await db.Products.AnyAsync(p => p.Barcode == r.Barcode && p.Id != r.Id, ct)) throw Fail.Field("barcode", "Barcode already exists.");
        await ProductMap.EnsureReferencesAsync(db, r.CategoryId, r.UnitId, ct);

        e.Name = r.Name.Trim(); e.Sku = sku; e.Barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim(); e.Description = r.Description;
        e.CategoryId = r.CategoryId; e.UnitId = r.UnitId; e.PurchasePrice = r.PurchasePrice; e.SellingPrice = r.SellingPrice;
        e.MinimumStock = r.MinimumStock; e.IsActive = r.IsActive;
        await db.SaveChangesAsync(ct);
        return await db.Products.AsNoTracking().Where(p => p.Id == e.Id).Select(ProductMap.ToDto).FirstAsync(ct);
    }
}

public sealed class DeleteProductHandler(IApplicationDbContext db) : IRequestHandler<DeleteProductCommand>
{
    public async Task Handle(DeleteProductCommand r, CancellationToken ct)
    {
        var e = await db.Products.FirstOrDefaultAsync(p => p.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Product), r.Id);
        var used = await db.WarehouseStocks.AnyAsync(s => s.ProductId == r.Id && s.Quantity > 0, ct)
                   || await db.PurchaseOrders.AnyAsync(o => o.Lines.Any(l => l.ProductId == r.Id), ct)
                   || await db.SalesOrders.AnyAsync(o => o.Lines.Any(l => l.ProductId == r.Id), ct);
        if (used) throw new ConflictException("This product has stock or order history. Mark it inactive instead of deleting it.");
        db.Products.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
