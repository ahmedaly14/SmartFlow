using System.Linq.Expressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Application.Features.Finance;

public sealed record InvoiceDto(Guid Id, string Number, Guid SalesOrderId, Guid CustomerId, string CustomerName, DateTime IssueDate,
    decimal Total, decimal Paid, decimal Balance, InvoiceStatus Status);
public sealed record PaymentDto(Guid Id, Guid InvoiceId, string InvoiceNumber, decimal Amount, PaymentMethod Method, DateTime PaymentDate);

public sealed record GetInvoicesQuery(PageQuery Page, string? Status) : IRequest<PagedResult<InvoiceDto>>;
public sealed record GetInvoiceQuery(Guid Id) : IRequest<InvoiceDto>;
public sealed record GetPaymentsQuery(PageQuery Page) : IRequest<PagedResult<PaymentDto>>;
/// <summary>Records a payment. When it settles the invoice, the sales order completes and reserved stock leaves the warehouse.</summary>
public sealed record CreatePaymentCommand(Guid InvoiceId, decimal Amount, PaymentMethod Method) : IRequest<PaymentDto>, ITransactionalRequest;

public sealed class CreatePaymentValidator : AbstractValidator<CreatePaymentCommand>
{
    public CreatePaymentValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty().WithMessage("Select an invoice.");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Amount must be above zero.");
        RuleFor(x => x.Method).IsInEnum();
    }
}

internal static class FinanceMap
{
    public static readonly Expression<Func<Invoice, InvoiceDto>> InvoiceToDto = i => new InvoiceDto(i.Id, i.Number, i.SalesOrderId, i.CustomerId,
        i.Customer!.Name, i.IssueDate, i.Total, i.PaidAmount, i.Total - i.PaidAmount, i.Status);
    public static readonly Expression<Func<Payment, PaymentDto>> PaymentToDto = p => new PaymentDto(p.Id, p.InvoiceId, p.Invoice!.Number, p.Amount, p.Method, p.PaymentDate);
}

public sealed class GetInvoicesHandler(IApplicationDbContext db) : IRequestHandler<GetInvoicesQuery, PagedResult<InvoiceDto>>
{
    private static readonly Dictionary<string, Expression<Func<Invoice, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["number"] = i => i.Number, ["customerName"] = i => i.Customer!.Name, ["issueDate"] = i => i.IssueDate, ["total"] = i => i.Total,
        ["paid"] = i => i.PaidAmount, ["balance"] = i => i.Total - i.PaidAmount, ["status"] = i => i.Status,
    };

    public async Task<PagedResult<InvoiceDto>> Handle(GetInvoicesQuery r, CancellationToken ct)
    {
        var q = db.Invoices.AsNoTracking().AsQueryable();
        if (Enum.TryParse<InvoiceStatus>(r.Status, true, out var status)) q = q.Where(i => i.Status == status);
        if (r.Page.Term() is { } t) q = q.Where(i => i.Number.Contains(t) || i.Customer!.Name.Contains(t));
        return await q.ApplySort(r.Page, Sort, "issueDate", defaultDescending: true).ToPagedAsync(r.Page, FinanceMap.InvoiceToDto, ct);
    }
}

public sealed class GetInvoiceHandler(IApplicationDbContext db) : IRequestHandler<GetInvoiceQuery, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(GetInvoiceQuery r, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().Where(i => i.Id == r.Id).Select(FinanceMap.InvoiceToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Invoice), r.Id);
}

public sealed class GetPaymentsHandler(IApplicationDbContext db) : IRequestHandler<GetPaymentsQuery, PagedResult<PaymentDto>>
{
    private static readonly Dictionary<string, Expression<Func<Payment, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    { ["paymentDate"] = p => p.PaymentDate, ["invoiceNumber"] = p => p.Invoice!.Number, ["amount"] = p => p.Amount, ["method"] = p => p.Method };

    public async Task<PagedResult<PaymentDto>> Handle(GetPaymentsQuery r, CancellationToken ct)
    {
        var q = db.Payments.AsNoTracking().AsQueryable();
        if (r.Page.Term() is { } t) q = q.Where(p => p.Invoice!.Number.Contains(t));
        return await q.ApplySort(r.Page, Sort, "paymentDate", defaultDescending: true).ToPagedAsync(r.Page, FinanceMap.PaymentToDto, ct);
    }
}

public sealed class CreatePaymentHandler(IApplicationDbContext db, ICurrentUser user, INotificationService notifications)
    : IRequestHandler<CreatePaymentCommand, PaymentDto>
{
    public async Task<PaymentDto> Handle(CreatePaymentCommand r, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == r.InvoiceId, ct) ?? throw Fail.Field("invoiceId", "Select an invoice.");
        if (r.Amount > invoice.Balance)
            throw Fail.Field("amount", $"Amount must be between 0.01 and the remaining balance ({invoice.Balance:0.##}).");

        invoice.ApplyPayment(r.Amount);
        var payment = new Payment { InvoiceId = invoice.Id, Amount = r.Amount, Method = r.Method };
        db.Payments.Add(payment);
        db.FinancialTransactions.Add(new FinancialTransaction { Type = FinancialTransactionType.Income, Amount = r.Amount, ReferenceType = nameof(Payment), ReferenceId = payment.Id });

        if (invoice.Status == InvoiceStatus.Paid)
        {
            // Fully paid: complete the order and dispatch the reserved goods.
            var order = await Sales.SalesOrderQueriesAccessor.LoadAsync(db, invoice.SalesOrderId, ct);
            order.Complete();
            foreach (var line in order.Lines)
            foreach (var reservation in line.Reservations.Where(x => x.Status == ReservationStatus.Active))
            {
                var stock = reservation.WarehouseStock!;
                stock.Fulfil(reservation.Quantity);
                reservation.Status = ReservationStatus.Fulfilled;
                StockOperations.Record(db, user, line.ProductId, stock.WarehouseId, -reservation.Quantity, StockTransactionType.SaleDispatch, nameof(SalesOrder), order.Id, order.Number);
                await StockOperations.NotifyIfLowAsync(db, notifications, stock, ct);
            }
        }

        await db.SaveChangesAsync(ct);
        return await db.Payments.AsNoTracking().Where(p => p.Id == payment.Id).Select(FinanceMap.PaymentToDto).FirstAsync(ct);
    }
}
