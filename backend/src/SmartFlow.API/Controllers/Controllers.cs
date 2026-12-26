using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartFlow.API.Infrastructure;
using SmartFlow.Application.Common;
using SmartFlow.Application.Features.Auth;
using SmartFlow.Application.Features.Catalog;
using SmartFlow.Application.Features.Finance;
using SmartFlow.Application.Features.Insights;
using SmartFlow.Application.Features.Inventory;
using SmartFlow.Application.Features.MasterData;
using SmartFlow.Application.Features.Purchasing;
using SmartFlow.Application.Features.Sales;
using SmartFlow.Application.Features.SystemFeatures;

namespace SmartFlow.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Produces("application/json")]
public abstract class ApiControllerBase(ISender sender) : ControllerBase
{
    protected ISender Sender { get; } = sender;
    protected ObjectResult CreatedJson<T>(T body) => StatusCode(StatusCodes.Status201Created, body);
}

[Route("api/v{version:apiVersion}/auth")]
[AllowAnonymous]
public sealed class AuthController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost("login"), EnableRateLimiting("auth")]
    public Task<AuthResult> Login(LoginCommand command, CancellationToken ct) => Sender.Send(command, ct);

    [HttpPost("refresh"), EnableRateLimiting("auth")]
    public Task<AuthResult> Refresh(RefreshTokenCommand command, CancellationToken ct) => Sender.Send(command, ct);

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutCommand command, CancellationToken ct) { await Sender.Send(command, ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/products")]
public sealed class ProductsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("products.read")]
    public Task<PagedResult<ProductDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetProductsQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("products.read")]
    public Task<ProductDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetProductQuery(id), ct);
    [HttpPost, HasPermission("products.write")]
    public async Task<IActionResult> Create(CreateProductCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("products.write")]
    public async Task<ProductDto> Update(Guid id, UpdateProductCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("products.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteProductCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/categories")]
public sealed class CategoriesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("categories.read")]
    public Task<PagedResult<CategoryDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetCategoriesQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("categories.read")]
    public Task<CategoryDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetCategoryQuery(id), ct);
    [HttpPost, HasPermission("categories.write")]
    public async Task<IActionResult> Create(CreateCategoryCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("categories.write")]
    public async Task<CategoryDto> Update(Guid id, UpdateCategoryCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("categories.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteCategoryCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/units")]
public sealed class UnitsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("units.read")]
    public Task<PagedResult<UnitDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetUnitsQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("units.read")]
    public Task<UnitDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetUnitQuery(id), ct);
    [HttpPost, HasPermission("units.write")]
    public async Task<IActionResult> Create(CreateUnitCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("units.write")]
    public async Task<UnitDto> Update(Guid id, UpdateUnitCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("units.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteUnitCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/warehouses")]
public sealed class WarehousesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("warehouses.read")]
    public Task<PagedResult<WarehouseDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetWarehousesQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("warehouses.read")]
    public Task<WarehouseDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetWarehouseQuery(id), ct);
    [HttpPost, HasPermission("warehouses.write")]
    public async Task<IActionResult> Create(CreateWarehouseCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("warehouses.write")]
    public async Task<WarehouseDto> Update(Guid id, UpdateWarehouseCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("warehouses.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteWarehouseCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/suppliers")]
public sealed class SuppliersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("suppliers.read")]
    public Task<PagedResult<SupplierDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetSuppliersQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("suppliers.read")]
    public Task<SupplierDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetSupplierQuery(id), ct);
    [HttpPost, HasPermission("suppliers.write")]
    public async Task<IActionResult> Create(CreateSupplierCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("suppliers.write")]
    public async Task<SupplierDto> Update(Guid id, UpdateSupplierCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("suppliers.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteSupplierCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/customers")]
public sealed class CustomersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("customers.read")]
    public Task<PagedResult<CustomerDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetCustomersQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("customers.read")]
    public Task<CustomerDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetCustomerQuery(id), ct);
    [HttpPost, HasPermission("customers.write")]
    public async Task<IActionResult> Create(CreateCustomerCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("customers.write")]
    public async Task<CustomerDto> Update(Guid id, UpdateCustomerCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("customers.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteCustomerCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/expenses")]
public sealed class ExpensesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("expenses.read")]
    public Task<PagedResult<ExpenseDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetExpensesQuery(page), ct);
    [HttpGet("{id:guid}"), HasPermission("expenses.read")]
    public Task<ExpenseDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetExpenseQuery(id), ct);
    [HttpPost, HasPermission("expenses.write")]
    public async Task<IActionResult> Create(CreateExpenseCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPut("{id:guid}"), HasPermission("expenses.write")]
    public async Task<ExpenseDto> Update(Guid id, UpdateExpenseCommand command, CancellationToken ct) => await Sender.Send(command with { Id = id }, ct);
    [HttpDelete("{id:guid}"), HasPermission("expenses.write")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await Sender.Send(new DeleteExpenseCommand(id), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/inventory")]
public sealed class InventoryController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet("stock"), HasPermission("inventory.read")]
    public Task<PagedResult<StockRowDto>> Stock([FromQuery] PageQuery page, [FromQuery] Guid? warehouseId, [FromQuery] bool lowOnly, CancellationToken ct) =>
        Sender.Send(new GetStockQuery(page, warehouseId, lowOnly), ct);

    [HttpPost("adjustments"), HasPermission("inventory.write")]
    public async Task<IActionResult> Adjust(AdjustStockCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));

    [HttpPost("transfers"), HasPermission("inventory.write")]
    public async Task<IActionResult> Transfer(TransferStockCommand command, CancellationToken ct) { await Sender.Send(command, ct); return StatusCode(StatusCodes.Status201Created); }
}

[Route("api/v{version:apiVersion}/purchase-orders")]
public sealed class PurchaseOrdersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("purchasing.read")]
    public Task<PagedResult<PurchaseOrderDto>> List([FromQuery] PageQuery page, [FromQuery] string? status, CancellationToken ct) => Sender.Send(new GetPurchaseOrdersQuery(page, status), ct);
    [HttpGet("{id:guid}"), HasPermission("purchasing.read")]
    public Task<PurchaseOrderDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetPurchaseOrderQuery(id), ct);
    [HttpPost, HasPermission("purchasing.write")]
    public async Task<IActionResult> Create(CreatePurchaseOrderCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPost("{id:guid}/submit"), HasPermission("purchasing.write")]
    public Task<PurchaseOrderDto> Submit(Guid id, CancellationToken ct) => Sender.Send(new SubmitPurchaseOrderCommand(id), ct);
    [HttpPost("{id:guid}/approve"), HasPermission("purchasing.approve")]
    public Task<PurchaseOrderDto> Approve(Guid id, CancellationToken ct) => Sender.Send(new ApprovePurchaseOrderCommand(id), ct);
    [HttpPost("{id:guid}/reject"), HasPermission("purchasing.approve")]
    public Task<PurchaseOrderDto> Reject(Guid id, CancellationToken ct) => Sender.Send(new RejectPurchaseOrderCommand(id), ct);
    [HttpPost("{id:guid}/receive"), HasPermission("purchasing.receive")]
    public Task<PurchaseOrderDto> Receive(Guid id, ReceivePurchaseOrderCommand command, CancellationToken ct) => Sender.Send(command with { Id = id }, ct);
}

[Route("api/v{version:apiVersion}/sales-orders")]
public sealed class SalesOrdersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("sales.read")]
    public Task<PagedResult<SalesOrderDto>> List([FromQuery] PageQuery page, [FromQuery] string? status, CancellationToken ct) => Sender.Send(new GetSalesOrdersQuery(page, status), ct);
    [HttpGet("{id:guid}"), HasPermission("sales.read")]
    public Task<SalesOrderDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetSalesOrderQuery(id), ct);
    [HttpPost, HasPermission("sales.write")]
    public async Task<IActionResult> Create(CreateSalesOrderCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
    [HttpPost("{id:guid}/confirm"), HasPermission("sales.approve")]
    public Task<SalesOrderDto> Confirm(Guid id, CancellationToken ct) => Sender.Send(new ConfirmSalesOrderCommand(id), ct);
    [HttpPost("{id:guid}/cancel"), HasPermission("sales.approve")]
    public Task<SalesOrderDto> Cancel(Guid id, CancellationToken ct) => Sender.Send(new CancelSalesOrderCommand(id), ct);
}

[Route("api/v{version:apiVersion}/invoices")]
public sealed class InvoicesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("invoices.read")]
    public Task<PagedResult<InvoiceDto>> List([FromQuery] PageQuery page, [FromQuery] string? status, CancellationToken ct) => Sender.Send(new GetInvoicesQuery(page, status), ct);
    [HttpGet("{id:guid}"), HasPermission("invoices.read")]
    public Task<InvoiceDto> Get(Guid id, CancellationToken ct) => Sender.Send(new GetInvoiceQuery(id), ct);
}

[Route("api/v{version:apiVersion}/payments")]
public sealed class PaymentsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("payments.read")]
    public Task<PagedResult<PaymentDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetPaymentsQuery(page), ct);
    [HttpPost, HasPermission("payments.write")]
    public async Task<IActionResult> Create(CreatePaymentCommand command, CancellationToken ct) => CreatedJson(await Sender.Send(command, ct));
}

[Route("api/v{version:apiVersion}/dashboard")]
public sealed class DashboardController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("dashboard.read")]
    public Task<DashboardDto> Get(CancellationToken ct) => Sender.Send(new GetDashboardQuery(), ct);
}

[Route("api/v{version:apiVersion}/reports")]
public sealed class ReportsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet("sales"), HasPermission("reports.read")]
    public Task<SalesReportDto> Sales([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct) => Sender.Send(new GetSalesReportQuery(from, to), ct);
    [HttpGet("inventory"), HasPermission("reports.read")]
    public Task<InventoryReportDto> Inventory(CancellationToken ct) => Sender.Send(new GetInventoryReportQuery(), ct);
}

[Route("api/v{version:apiVersion}/notifications")]
[Authorize]
public sealed class NotificationsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    public Task<PagedResult<NotificationDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetNotificationsQuery(page), ct);
    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) { await Sender.Send(new MarkNotificationReadCommand(id), ct); return NoContent(); }
    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken ct) { await Sender.Send(new MarkAllNotificationsReadCommand(), ct); return NoContent(); }
}

[Route("api/v{version:apiVersion}/users")]
public sealed class UsersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("users.read")]
    public Task<PagedResult<UserDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetUsersQuery(page), ct);
}

[Route("api/v{version:apiVersion}/audit-logs")]
public sealed class AuditLogsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet, HasPermission("audit.read")]
    public Task<PagedResult<AuditLogDto>> List([FromQuery] PageQuery page, CancellationToken ct) => Sender.Send(new GetAuditLogsQuery(page), ct);
}
