using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;

namespace SmartFlow.Application.Features.MasterData;

public sealed record CategoryDto(Guid Id, string Name, string? Description, bool IsActive);
public sealed record GetCategoriesQuery(PageQuery Page) : IRequest<PagedResult<CategoryDto>>;
public sealed record GetCategoryQuery(Guid Id) : IRequest<CategoryDto>;
public sealed record CreateCategoryCommand(string Name, string? Description, bool IsActive = true) : IRequest<CategoryDto>;
public sealed record UpdateCategoryCommand(string Name, string? Description, bool IsActive = true) : IRequest<CategoryDto> { public Guid Id { get; init; } }
public sealed record DeleteCategoryCommand(Guid Id) : IRequest;

public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator() { RuleFor(x => x.Name).NotEmpty().MaximumLength(80); RuleFor(x => x.Description).MaximumLength(500); }
}
public sealed class UpdateCategoryValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryValidator() { RuleFor(x => x.Name).NotEmpty().MaximumLength(80); RuleFor(x => x.Description).MaximumLength(500); }
}

internal static class CategoryMap
{
    public static readonly Expression<Func<Category, CategoryDto>> ToDto = c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive);
}

public sealed class GetCategoriesHandler(IApplicationDbContext db) : IRequestHandler<GetCategoriesQuery, PagedResult<CategoryDto>>
{
    private static readonly Dictionary<string, Expression<Func<Category, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["name"] = c => c.Name, ["description"] = c => c.Description, ["isActive"] = c => c.IsActive };

    public async Task<PagedResult<CategoryDto>> Handle(GetCategoriesQuery r, CancellationToken ct)
    {
        var q = db.Categories.AsNoTracking();
        if (r.Page.Term() is { } s) q = q.Where(c => c.Name.Contains(s) || (c.Description != null && c.Description.Contains(s)));
        return await q.ApplySort(r.Page, Sort, "name").ToPagedAsync(r.Page, CategoryMap.ToDto, ct);
    }
}

public sealed class GetCategoryHandler(IApplicationDbContext db) : IRequestHandler<GetCategoryQuery, CategoryDto>
{
    public async Task<CategoryDto> Handle(GetCategoryQuery r, CancellationToken ct) =>
        await db.Categories.AsNoTracking().Where(c => c.Id == r.Id).Select(CategoryMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Category), r.Id);
}

public sealed class CreateCategoryHandler(IApplicationDbContext db) : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(CreateCategoryCommand r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Name == name, ct)) throw Fail.Field("name", "A category with this name already exists.");
        var e = new Category { Name = name, Description = r.Description, IsActive = r.IsActive };
        db.Categories.Add(e);
        await db.SaveChangesAsync(ct);
        return new CategoryDto(e.Id, e.Name, e.Description, e.IsActive);
    }
}

public sealed class UpdateCategoryHandler(IApplicationDbContext db) : IRequestHandler<UpdateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(UpdateCategoryCommand r, CancellationToken ct)
    {
        var e = await db.Categories.FirstOrDefaultAsync(c => c.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Category), r.Id);
        var name = r.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Name == name && c.Id != r.Id, ct)) throw Fail.Field("name", "A category with this name already exists.");
        (e.Name, e.Description, e.IsActive) = (name, r.Description, r.IsActive);
        await db.SaveChangesAsync(ct);
        return new CategoryDto(e.Id, e.Name, e.Description, e.IsActive);
    }
}

public sealed class DeleteCategoryHandler(IApplicationDbContext db) : IRequestHandler<DeleteCategoryCommand>
{
    public async Task Handle(DeleteCategoryCommand r, CancellationToken ct)
    {
        var e = await db.Categories.FirstOrDefaultAsync(c => c.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Category), r.Id);
        if (await db.Products.AnyAsync(p => p.CategoryId == r.Id, ct)) throw new ConflictException("This category still has products.");
        db.Categories.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
