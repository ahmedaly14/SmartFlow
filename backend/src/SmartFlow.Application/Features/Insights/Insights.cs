using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartFlow.Application.Common;
using SmartFlow.Domain.Enums;

namespace SmartFlow.Application.Features.Insights;

public sealed record MonthlyPoint(string Month, decimal Revenue, decimal Purchases);
public sealed record LowStockDto(string ProductName, string WarehouseName, decimal Available, decimal MinimumStock);
public sealed record ActivityDto(string UserName, string Action, string EntityName, DateTime CreatedAt);
public sealed record DashboardDto(decimal TotalRevenue, decimal TotalPurchases, decimal GrossProfit, int PendingApprovals, int LowStockCount,
    decimal Outstanding, IReadOnlyList<MonthlyPoint> Monthly, IReadOnlyList<LowStockDto> LowStock, IReadOnlyList<ActivityDto> RecentActivity);

public sealed record GetDashboardQuery : IRequest<DashboardDto>;

public sealed class GetDashboardHandler(IApplicationDbContext db, ICacheService cache) : IRequestHandler<GetDashboardQuery, DashboardDto>
{
    private const string Key = "dashboard:v1";

    public async Task<DashboardDto> Handle(GetDashboardQuery request, CancellationToken ct)
    {
        if (await cache.GetAsync<DashboardDto>(Key, ct) is { } cached) return cached;

        var sold = db.SalesOrders.AsNoTracking().Where(o => o.Status == SalesOrderStatus.Confirmed || o.Status == SalesOrderStatus.Completed);
        var bought = db.PurchaseOrders.AsNoTracking().Where(o => o.Status == PurchaseOrderStatus.Approved || o.Status == PurchaseOrderStatus.Received);
        var revenue = await sold.SumAsync(o => o.Total, ct);
        var purchases = await bought.SumAsync(o => o.Total, ct);
        var cost = await sold.SelectMany(o => o.Lines).SumAsync(l => l.Quantity * l.UnitCost, ct);

        var pending = await db.PurchaseOrders.CountAsync(o => o.Status == PurchaseOrderStatus.PendingApproval, ct)
                      + await db.SalesOrders.CountAsync(o => o.Status == SalesOrderStatus.PendingApproval, ct);
        var outstanding = await db.Invoices.AsNoTracking().Where(i => i.Status != InvoiceStatus.Cancelled).SumAsync(i => i.Total - i.PaidAmount, ct);

        var low = db.WarehouseStocks.AsNoTracking().Where(s => s.Quantity - s.ReservedQuantity <= s.Product!.MinimumStock);
        var lowCount = await low.CountAsync(ct);
        var lowList = await low.OrderBy(s => s.Quantity - s.ReservedQuantity).Take(6)
            .Select(s => new LowStockDto(s.Product!.Name, s.Warehouse!.Name, s.Quantity - s.ReservedQuantity, s.Product!.MinimumStock)).ToListAsync(ct);

        var start = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-5);
        var sales = await sold.Where(o => o.OrderDate >= start).Select(o => new { o.OrderDate, o.Total }).ToListAsync(ct);
        var buys = await bought.Where(o => o.OrderDate >= start).Select(o => new { o.OrderDate, o.Total }).ToListAsync(ct);
        var monthly = Enumerable.Range(0, 6).Select(i => start.AddMonths(i)).Select(m => new MonthlyPoint(
            m.ToString("MMM", CultureInfo.InvariantCulture),
            sales.Where(s => s.OrderDate.Year == m.Year && s.OrderDate.Month == m.Month).Sum(s => s.Total),
            buys.Where(s => s.OrderDate.Year == m.Year && s.OrderDate.Month == m.Month).Sum(s => s.Total))).ToList();

        var activity = await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(6)
            .Select(a => new ActivityDto(a.UserName, a.Action, a.EntityName, a.CreatedAt)).ToListAsync(ct);

        var result = new DashboardDto(revenue, purchases, revenue - cost, pending, lowCount, outstanding, monthly, lowList, activity);
        await cache.SetAsync(Key, result, TimeSpan.FromSeconds(60), ct);
        return result;
    }
}

public sealed record SalesReportRow(DateOnly Date, int Orders, decimal Revenue, decimal Cost, decimal Profit);
public sealed record SalesReportTotals(int Orders, decimal Revenue, decimal Cost, decimal Profit);
public sealed record SalesReportDto(IReadOnlyList<SalesReportRow> Rows, SalesReportTotals Totals);
public sealed record GetSalesReportQuery(DateTime? From, DateTime? To) : IRequest<SalesReportDto>;

public sealed class GetSalesReportHandler(IApplicationDbContext db) : IRequestHandler<GetSalesReportQuery, SalesReportDto>
{
    public async Task<SalesReportDto> Handle(GetSalesReportQuery r, CancellationToken ct)
    {
        var q = db.SalesOrders.AsNoTracking().Where(o => o.Status == SalesOrderStatus.Confirmed || o.Status == SalesOrderStatus.Completed);
        if (r.From is { } from) q = q.Where(o => o.OrderDate >= from);
        if (r.To is { } to) { var end = to.Date.AddDays(1); q = q.Where(o => o.OrderDate < end); }

        var orders = await q.Select(o => new { o.OrderDate, o.Total, Cost = o.Lines.Sum(l => l.Quantity * l.UnitCost) }).ToListAsync(ct);
        var rows = orders.GroupBy(o => DateOnly.FromDateTime(o.OrderDate)).OrderBy(g => g.Key)
            .Select(g => new SalesReportRow(g.Key, g.Count(), g.Sum(x => x.Total), g.Sum(x => x.Cost), g.Sum(x => x.Total) - g.Sum(x => x.Cost))).ToList();
        var totals = new SalesReportTotals(rows.Sum(x => x.Orders), rows.Sum(x => x.Revenue), rows.Sum(x => x.Cost), rows.Sum(x => x.Profit));
        return new SalesReportDto(rows, totals);
    }
}

public sealed record InventoryReportRow(string WarehouseName, int Items, decimal Units, decimal Value);
public sealed record InventoryReportTotals(int Items, decimal Units, decimal Value);
public sealed record InventoryReportDto(IReadOnlyList<InventoryReportRow> Rows, InventoryReportTotals Totals);
public sealed record GetInventoryReportQuery : IRequest<InventoryReportDto>;

public sealed class GetInventoryReportHandler(IApplicationDbContext db) : IRequestHandler<GetInventoryReportQuery, InventoryReportDto>
{
    public async Task<InventoryReportDto> Handle(GetInventoryReportQuery request, CancellationToken ct)
    {
        var rows = await db.WarehouseStocks.AsNoTracking().GroupBy(s => s.Warehouse!.Name)
            .Select(g => new InventoryReportRow(g.Key, g.Count(), g.Sum(s => s.Quantity), g.Sum(s => s.Quantity * s.Product!.PurchasePrice)))
            .OrderBy(x => x.WarehouseName).ToListAsync(ct);
        return new InventoryReportDto(rows, new InventoryReportTotals(rows.Sum(x => x.Items), rows.Sum(x => x.Units), rows.Sum(x => x.Value)));
    }
}
