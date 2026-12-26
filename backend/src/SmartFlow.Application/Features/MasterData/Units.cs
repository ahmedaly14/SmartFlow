using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using Unit = SmartFlow.Domain.Entities.Unit;

namespace SmartFlow.Application.Features.MasterData;

public sealed record UnitDto(Guid Id, string Name, string Symbol, string? Description, bool IsActive);
public sealed record GetUnitsQuery(PageQuery Page) : IRequest<PagedResult<UnitDto>>;
public sealed record GetUnitQuery(Guid Id) : IRequest<UnitDto>;
public sealed record CreateUnitCommand(string Name, string Symbol, string? Description, bool IsActive = true) : IRequest<UnitDto>;
public sealed record UpdateUnitCommand(string Name, string Symbol, string? Description, bool IsActive = true) : IRequest<UnitDto> { public Guid Id { get; init; } }
public sealed record DeleteUnitCommand(Guid Id) : IRequest;

public sealed class CreateUnitValidator : AbstractValidator<CreateUnitCommand>
{
    public CreateUnitValidator() { RuleFor(x => x.Name).NotEmpty().MaximumLength(50); RuleFor(x => x.Symbol).NotEmpty().MaximumLength(10); }
}
public sealed class UpdateUnitValidator : AbstractValidator<UpdateUnitCommand>
{
    public UpdateUnitValidator() { RuleFor(x => x.Name).NotEmpty().MaximumLength(50); RuleFor(x => x.Symbol).NotEmpty().MaximumLength(10); }
}

internal static class UnitMap
{
    public static readonly Expression<Func<Unit, UnitDto>> ToDto = u => new UnitDto(u.Id, u.Name, u.Symbol, u.Description, u.IsActive);
}

public sealed class GetUnitsHandler(IApplicationDbContext db) : IRequestHandler<GetUnitsQuery, PagedResult<UnitDto>>
{
    private static readonly Dictionary<string, Expression<Func<Unit, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["name"] = u => u.Name, ["symbol"] = u => u.Symbol, ["isActive"] = u => u.IsActive };

    public async Task<PagedResult<UnitDto>> Handle(GetUnitsQuery r, CancellationToken ct)
    {
        var q = db.Units.AsNoTracking();
        if (r.Page.Term() is { } s) q = q.Where(u => u.Name.Contains(s) || u.Symbol.Contains(s));
        return await q.ApplySort(r.Page, Sort, "name").ToPagedAsync(r.Page, UnitMap.ToDto, ct);
    }
}

public sealed class GetUnitHandler(IApplicationDbContext db) : IRequestHandler<GetUnitQuery, UnitDto>
{
    public async Task<UnitDto> Handle(GetUnitQuery r, CancellationToken ct) =>
        await db.Units.AsNoTracking().Where(u => u.Id == r.Id).Select(UnitMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Unit), r.Id);
}

public sealed class CreateUnitHandler(IApplicationDbContext db) : IRequestHandler<CreateUnitCommand, UnitDto>
{
    public async Task<UnitDto> Handle(CreateUnitCommand r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (await db.Units.AnyAsync(u => u.Name == name, ct)) throw Fail.Field("name", "A unit with this name already exists.");
        var e = new Unit { Name = name, Symbol = r.Symbol.Trim(), Description = r.Description, IsActive = r.IsActive };
        db.Units.Add(e);
        await db.SaveChangesAsync(ct);
        return new UnitDto(e.Id, e.Name, e.Symbol, e.Description, e.IsActive);
    }
}

public sealed class UpdateUnitHandler(IApplicationDbContext db) : IRequestHandler<UpdateUnitCommand, UnitDto>
{
    public async Task<UnitDto> Handle(UpdateUnitCommand r, CancellationToken ct)
    {
        var e = await db.Units.FirstOrDefaultAsync(u => u.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Unit), r.Id);
        var name = r.Name.Trim();
        if (await db.Units.AnyAsync(u => u.Name == name && u.Id != r.Id, ct)) throw Fail.Field("name", "A unit with this name already exists.");
        (e.Name, e.Symbol, e.Description, e.IsActive) = (name, r.Symbol.Trim(), r.Description, r.IsActive);
        await db.SaveChangesAsync(ct);
        return new UnitDto(e.Id, e.Name, e.Symbol, e.Description, e.IsActive);
    }
}

public sealed class DeleteUnitHandler(IApplicationDbContext db) : IRequestHandler<DeleteUnitCommand>
{
    public async Task Handle(DeleteUnitCommand r, CancellationToken ct)
    {
        var e = await db.Units.FirstOrDefaultAsync(u => u.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Unit), r.Id);
        if (await db.Products.AnyAsync(p => p.UnitId == r.Id, ct)) throw new ConflictException("This unit is used by products.");
        db.Units.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
