using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using FluentValidation;
using MediatR;

namespace SmartFlow.Application.Common;

public static class PagingExtensions
{
    public static IQueryable<T> ApplySort<T>(this IQueryable<T> query, PageQuery page,
        IReadOnlyDictionary<string, Expression<Func<T, object?>>> map, string defaultKey, bool defaultDescending = false)
    {
        var hasSort = page.SortBy is not null && map.ContainsKey(page.SortBy);
        var key = hasSort ? page.SortBy! : defaultKey;
        var desc = hasSort ? string.Equals(page.SortDir, "desc", StringComparison.OrdinalIgnoreCase) : defaultDescending;
        return desc ? query.OrderByDescending(map[key]) : query.OrderBy(map[key]);
    }

    public static async Task<PagedResult<TDto>> ToPagedAsync<T, TDto>(this IQueryable<T> query, PageQuery page,
        Expression<Func<T, TDto>> select, CancellationToken ct)
    {
        var size = Math.Clamp(page.PageSize, 1, 500);
        var number = Math.Max(1, page.PageNumber);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((number - 1) * size).Take(size).Select(select).ToListAsync(ct);
        return new PagedResult<TDto>(items, number, size, total);
    }

    public static string? Term(this PageQuery page) => string.IsNullOrWhiteSpace(page.Search) ? null : page.Search.Trim();
}

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(ApplicationServiceRegistration).Assembly;
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(UnitOfWorkBehavior<,>));
        });
        services.AddValidatorsFromAssembly(assembly);
        return services;
    }
}
