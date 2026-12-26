using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Application.Features.MasterData;

public sealed record WarehouseDto(Guid Id, string Name, string? Location, bool IsActive);
public sealed record GetWarehousesQuery(PageQuery Page) : IRequest<PagedResult<WarehouseDto>>;
public sealed record GetWarehouseQuery(Guid Id) : IRequest<WarehouseDto>;
public sealed record CreateWarehouseCommand(string Name, string? Location, bool IsActive = true) : IRequest<WarehouseDto>;
public sealed record UpdateWarehouseCommand(string Name, string? Location, bool IsActive = true) : IRequest<WarehouseDto> { public Guid Id { get; init; } }
public sealed record DeleteWarehouseCommand(Guid Id) : IRequest;

public sealed class CreateWarehouseValidator : AbstractValidator<CreateWarehouseCommand>
{
    public CreateWarehouseValidator() { RuleFor(x => x.Name).NotEmpty().MaximumLength(100); RuleFor(x => x.Location).MaximumLength(200); }
}
public sealed class UpdateWarehouseValidator : AbstractValidator<UpdateWarehouseCommand>
{
    public UpdateWarehouseValidator() { RuleFor(x => x.Name).NotEmpty().MaximumLength(100); RuleFor(x => x.Location).MaximumLength(200); }
}

internal static class WarehouseMap
{
    public static readonly Expression<Func<Warehouse, WarehouseDto>> ToDto = w => new WarehouseDto(w.Id, w.Name, w.Location, w.IsActive);
}

public sealed class GetWarehousesHandler(IApplicationDbContext db) : IRequestHandler<GetWarehousesQuery, PagedResult<WarehouseDto>>
{
    private static readonly Dictionary<string, Expression<Func<Warehouse, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["name"] = w => w.Name, ["location"] = w => w.Location, ["isActive"] = w => w.IsActive };

    public async Task<PagedResult<WarehouseDto>> Handle(GetWarehousesQuery r, CancellationToken ct)
    {
        var q = db.Warehouses.AsNoTracking();
        if (r.Page.Term() is { } s) q = q.Where(w => w.Name.Contains(s) || (w.Location != null && w.Location.Contains(s)));
        return await q.ApplySort(r.Page, Sort, "name").ToPagedAsync(r.Page, WarehouseMap.ToDto, ct);
    }
}

public sealed class GetWarehouseHandler(IApplicationDbContext db) : IRequestHandler<GetWarehouseQuery, WarehouseDto>
{
    public async Task<WarehouseDto> Handle(GetWarehouseQuery r, CancellationToken ct) =>
        await db.Warehouses.AsNoTracking().Where(w => w.Id == r.Id).Select(WarehouseMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Warehouse), r.Id);
}

public sealed class CreateWarehouseHandler(IApplicationDbContext db) : IRequestHandler<CreateWarehouseCommand, WarehouseDto>
{
    public async Task<WarehouseDto> Handle(CreateWarehouseCommand r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (await db.Warehouses.AnyAsync(w => w.Name == name, ct)) throw Fail.Field("name", "A warehouse with this name already exists.");
        var e = new Warehouse { Name = name, Location = r.Location, IsActive = r.IsActive };
        db.Warehouses.Add(e);
        await db.SaveChangesAsync(ct);
        return new WarehouseDto(e.Id, e.Name, e.Location, e.IsActive);
    }
}

public sealed class UpdateWarehouseHandler(IApplicationDbContext db) : IRequestHandler<UpdateWarehouseCommand, WarehouseDto>
{
    public async Task<WarehouseDto> Handle(UpdateWarehouseCommand r, CancellationToken ct)
    {
        var e = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Warehouse), r.Id);
        var name = r.Name.Trim();
        if (await db.Warehouses.AnyAsync(w => w.Name == name && w.Id != r.Id, ct)) throw Fail.Field("name", "A warehouse with this name already exists.");
        (e.Name, e.Location, e.IsActive) = (name, r.Location, r.IsActive);
        await db.SaveChangesAsync(ct);
        return new WarehouseDto(e.Id, e.Name, e.Location, e.IsActive);
    }
}

public sealed class DeleteWarehouseHandler(IApplicationDbContext db) : IRequestHandler<DeleteWarehouseCommand>
{
    public async Task Handle(DeleteWarehouseCommand r, CancellationToken ct)
    {
        var e = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Warehouse), r.Id);
        if (await db.WarehouseStocks.AnyAsync(s => s.WarehouseId == r.Id && s.Quantity > 0, ct)) throw new ConflictException("This warehouse still holds stock.");
        db.Warehouses.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
