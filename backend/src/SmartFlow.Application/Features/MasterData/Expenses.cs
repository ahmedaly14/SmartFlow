using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Application.Features.MasterData;

public sealed record ExpenseDto(Guid Id, string Description, string Category, decimal Amount, DateTime Date);
public sealed record GetExpensesQuery(PageQuery Page) : IRequest<PagedResult<ExpenseDto>>;
public sealed record GetExpenseQuery(Guid Id) : IRequest<ExpenseDto>;
public sealed record CreateExpenseCommand(string Description, string Category, decimal Amount, DateTime? Date) : IRequest<ExpenseDto>;
public sealed record UpdateExpenseCommand(string Description, string Category, decimal Amount, DateTime? Date) : IRequest<ExpenseDto> { public Guid Id { get; init; } }
public sealed record DeleteExpenseCommand(Guid Id) : IRequest;

public sealed class CreateExpenseValidator : AbstractValidator<CreateExpenseCommand>
{
    public CreateExpenseValidator() { RuleFor(x => x.Description).NotEmpty().MaximumLength(300); RuleFor(x => x.Category).NotEmpty().MaximumLength(60); RuleFor(x => x.Amount).GreaterThan(0); }
}
public sealed class UpdateExpenseValidator : AbstractValidator<UpdateExpenseCommand>
{
    public UpdateExpenseValidator() { RuleFor(x => x.Description).NotEmpty().MaximumLength(300); RuleFor(x => x.Category).NotEmpty().MaximumLength(60); RuleFor(x => x.Amount).GreaterThan(0); }
}

internal static class ExpenseMap
{
    public static readonly Expression<Func<Expense, ExpenseDto>> ToDto = e => new ExpenseDto(e.Id, e.Description, e.Category, e.Amount, e.Date);
}

public sealed class GetExpensesHandler(IApplicationDbContext db) : IRequestHandler<GetExpensesQuery, PagedResult<ExpenseDto>>
{
    private static readonly Dictionary<string, Expression<Func<Expense, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["date"] = e => e.Date, ["description"] = e => e.Description, ["category"] = e => e.Category, ["amount"] = e => e.Amount };

    public async Task<PagedResult<ExpenseDto>> Handle(GetExpensesQuery r, CancellationToken ct)
    {
        var q = db.Expenses.AsNoTracking();
        if (r.Page.Term() is { } t) q = q.Where(e => e.Description.Contains(t) || e.Category.Contains(t));
        return await q.ApplySort(r.Page, Sort, "date", defaultDescending: true).ToPagedAsync(r.Page, ExpenseMap.ToDto, ct);
    }
}

public sealed class GetExpenseHandler(IApplicationDbContext db) : IRequestHandler<GetExpenseQuery, ExpenseDto>
{
    public async Task<ExpenseDto> Handle(GetExpenseQuery r, CancellationToken ct) =>
        await db.Expenses.AsNoTracking().Where(e => e.Id == r.Id).Select(ExpenseMap.ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Expense), r.Id);
}

public sealed class CreateExpenseHandler(IApplicationDbContext db) : IRequestHandler<CreateExpenseCommand, ExpenseDto>
{
    public async Task<ExpenseDto> Handle(CreateExpenseCommand r, CancellationToken ct)
    {
        var e = new Expense { Description = r.Description.Trim(), Category = r.Category.Trim(), Amount = r.Amount, Date = r.Date ?? DateTime.UtcNow };
        db.Expenses.Add(e);
        db.FinancialTransactions.Add(new FinancialTransaction { Type = FinancialTransactionType.Expense, Amount = e.Amount, ReferenceType = nameof(Expense), ReferenceId = e.Id });
        await db.SaveChangesAsync(ct);
        return new ExpenseDto(e.Id, e.Description, e.Category, e.Amount, e.Date);
    }
}

public sealed class UpdateExpenseHandler(IApplicationDbContext db) : IRequestHandler<UpdateExpenseCommand, ExpenseDto>
{
    public async Task<ExpenseDto> Handle(UpdateExpenseCommand r, CancellationToken ct)
    {
        var e = await db.Expenses.FirstOrDefaultAsync(x => x.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Expense), r.Id);
        (e.Description, e.Category, e.Amount, e.Date) = (r.Description.Trim(), r.Category.Trim(), r.Amount, r.Date ?? e.Date);
        await db.SaveChangesAsync(ct);
        return new ExpenseDto(e.Id, e.Description, e.Category, e.Amount, e.Date);
    }
}

public sealed class DeleteExpenseHandler(IApplicationDbContext db) : IRequestHandler<DeleteExpenseCommand>
{
    public async Task Handle(DeleteExpenseCommand r, CancellationToken ct)
    {
        var e = await db.Expenses.FirstOrDefaultAsync(x => x.Id == r.Id, ct) ?? throw new NotFoundException(nameof(Expense), r.Id);
        db.Expenses.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
