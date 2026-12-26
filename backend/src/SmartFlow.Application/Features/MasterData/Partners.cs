using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Application.Features.MasterData;

// ---------- Suppliers ----------
public sealed record SupplierDto(Guid Id, string Name, string? Email, string? Phone, string? Address);
public sealed record GetSuppliersQuery(PageQuery Page) : IRequest<PagedResult<SupplierDto>>;
public sealed record GetSupplierQuery(Guid Id) : IRequest<SupplierDto>;
public sealed record CreateSupplierCommand(string Name, string? Email, string? Phone, string? Address) : IRequest<SupplierDto>;
public sealed record UpdateSupplierCommand(string Name, string? Email, string? Phone, string? Address) : IRequest<SupplierDto> { public Guid Id { get; init; } }
public sealed record DeleteSupplierCommand(Guid Id) : IRequest;

public sealed class CreateSupplierValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
    }
}
public sealed class UpdateSupplierValidator : AbstractValidator<UpdateSupplierCommand>
{
    public UpdateSupplierValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
    }
}

internal static class SupplierMap
{
    public static readonly Expression<Func<Supplier, SupplierDto>> ToDto = s => new SupplierDto(s.Id, s.Name, s.Email, s.Phone, s.Address);
}

public sealed class GetSuppliersHandler(IApplicationDbContext db) : IRequestHandler<GetSuppliersQuery, PagedResult<SupplierDto>>
{
    private static readonly Dictionary<string, Expression<Func<Supplier, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["name"] = s => s.Name, ["email"] = s => s.Email, ["phone"] = s => s.Phone, ["address"] = s => s.Address };

    public async Task<PagedResult<SupplierDto>> Handle(GetSuppliersQuery r, CancellationToken ct)
    {
        var q = db.Suppliers.AsNoTracking();
        if (r.Page.Term() is { } t) q = q.Where(s => s.Name.Contains(t) || (s.Email != null && s.Email.Contains(t)) || (s.Phone != null && s.Phone.Contains(t)));
        return await q.ApplySort(r.Page, Sort, "name").ToPagedAsync(r.Page, SupplierMap.ToDto, ct);
    }
}

public sealed class GetSupplierHandler(IApplicationDbContext db) : IRequestHandler<GetSupplierQuery, SupplierDto>
{
    public async Task<SupplierDto> Handle(GetSupplierQuery r, CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().Where(s => s.Id == r.Id).Select(SupplierMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Supplier), r.Id);
}

public sealed class CreateSupplierHandler(IApplicationDbContext db) : IRequestHandler<CreateSupplierCommand, SupplierDto>
{
    public async Task<SupplierDto> Handle(CreateSupplierCommand r, CancellationToken ct)
    {
        var e = new Supplier { Name = r.Name.Trim(), Email = r.Email, Phone = r.Phone, Address = r.Address };
        db.Suppliers.Add(e);
        await db.SaveChangesAsync(ct);
        return new SupplierDto(e.Id, e.Name, e.Email, e.Phone, e.Address);
    }
}

public sealed class UpdateSupplierHandler(IApplicationDbContext db) : IRequestHandler<UpdateSupplierCommand, SupplierDto>
{
    public async Task<SupplierDto> Handle(UpdateSupplierCommand r, CancellationToken ct)
    {
        var e = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Supplier), r.Id);
        (e.Name, e.Email, e.Phone, e.Address) = (r.Name.Trim(), r.Email, r.Phone, r.Address);
        await db.SaveChangesAsync(ct);
        return new SupplierDto(e.Id, e.Name, e.Email, e.Phone, e.Address);
    }
}

public sealed class DeleteSupplierHandler(IApplicationDbContext db) : IRequestHandler<DeleteSupplierCommand>
{
    public async Task Handle(DeleteSupplierCommand r, CancellationToken ct)
    {
        var e = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Supplier), r.Id);
        if (await db.PurchaseOrders.AnyAsync(o => o.SupplierId == r.Id, ct)) throw new ConflictException("This supplier has purchase orders and cannot be deleted.");
        db.Suppliers.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}

// ---------- Customers ----------
public sealed record CustomerDto(Guid Id, string Name, string? Email, string? Phone, string? Address);
public sealed record GetCustomersQuery(PageQuery Page) : IRequest<PagedResult<CustomerDto>>;
public sealed record GetCustomerQuery(Guid Id) : IRequest<CustomerDto>;
public sealed record CreateCustomerCommand(string Name, string? Email, string? Phone, string? Address) : IRequest<CustomerDto>;
public sealed record UpdateCustomerCommand(string Name, string? Email, string? Phone, string? Address) : IRequest<CustomerDto> { public Guid Id { get; init; } }
public sealed record DeleteCustomerCommand(Guid Id) : IRequest;

public sealed class CreateCustomerValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
    }
}
public sealed class UpdateCustomerValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
    }
}

internal static class CustomerMap
{
    public static readonly Expression<Func<Customer, CustomerDto>> ToDto = c => new CustomerDto(c.Id, c.Name, c.Email, c.Phone, c.Address);
}

public sealed class GetCustomersHandler(IApplicationDbContext db) : IRequestHandler<GetCustomersQuery, PagedResult<CustomerDto>>
{
    private static readonly Dictionary<string, Expression<Func<Customer, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["name"] = c => c.Name, ["email"] = c => c.Email, ["phone"] = c => c.Phone, ["address"] = c => c.Address };

    public async Task<PagedResult<CustomerDto>> Handle(GetCustomersQuery r, CancellationToken ct)
    {
        var q = db.Customers.AsNoTracking();
        if (r.Page.Term() is { } t) q = q.Where(c => c.Name.Contains(t) || (c.Email != null && c.Email.Contains(t)) || (c.Phone != null && c.Phone.Contains(t)));
        return await q.ApplySort(r.Page, Sort, "name").ToPagedAsync(r.Page, CustomerMap.ToDto, ct);
    }
}

public sealed class GetCustomerHandler(IApplicationDbContext db) : IRequestHandler<GetCustomerQuery, CustomerDto>
{
    public async Task<CustomerDto> Handle(GetCustomerQuery r, CancellationToken ct) =>
        await db.Customers.AsNoTracking().Where(c => c.Id == r.Id).Select(CustomerMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Customer), r.Id);
}

public sealed class CreateCustomerHandler(IApplicationDbContext db) : IRequestHandler<CreateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(CreateCustomerCommand r, CancellationToken ct)
    {
        var e = new Customer { Name = r.Name.Trim(), Email = r.Email, Phone = r.Phone, Address = r.Address };
        db.Customers.Add(e);
        await db.SaveChangesAsync(ct);
        return new CustomerDto(e.Id, e.Name, e.Email, e.Phone, e.Address);
    }
}

public sealed class UpdateCustomerHandler(IApplicationDbContext db) : IRequestHandler<UpdateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(UpdateCustomerCommand r, CancellationToken ct)
    {
        var e = await db.Customers.FirstOrDefaultAsync(c => c.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Customer), r.Id);
        (e.Name, e.Email, e.Phone, e.Address) = (r.Name.Trim(), r.Email, r.Phone, r.Address);
        await db.SaveChangesAsync(ct);
        return new CustomerDto(e.Id, e.Name, e.Email, e.Phone, e.Address);
    }
}

public sealed class DeleteCustomerHandler(IApplicationDbContext db) : IRequestHandler<DeleteCustomerCommand>
{
    public async Task Handle(DeleteCustomerCommand r, CancellationToken ct)
    {
        var e = await db.Customers.FirstOrDefaultAsync(c => c.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Customer), r.Id);
        if (await db.SalesOrders.AnyAsync(o => o.CustomerId == r.Id, ct)) throw new ConflictException("This customer has sales orders and cannot be deleted.");
        db.Customers.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
