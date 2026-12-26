using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace SmartFlow.IntegrationTests;

/// <summary>Boots the real API against an in-memory database seeded with the demo users and catalog.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public ApiFactory()
    {
        // Environment variables are visible to Program.cs before the host is built, which is when it reads its settings.
        Environment.SetEnvironmentVariable("Database__Provider", "InMemory");
        Environment.SetEnvironmentVariable("Database__InMemoryName", Guid.NewGuid().ToString());
        Environment.SetEnvironmentVariable("Hangfire__Enabled", "false");
        Environment.SetEnvironmentVariable("Seed__DemoData", "true");
        Environment.SetEnvironmentVariable("RateLimiting__AuthPermitLimit", "10000");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Pass123!";

    private async Task<(HttpClient Client, JsonElement Auth)> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return (client, auth);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_401()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@smartflow.com", password = "nope-nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_can_list_products_with_paging_metadata()
    {
        var (client, auth) = await SignInAsync("admin@smartflow.com");
        Assert.Contains("products.write", auth.GetProperty("user").GetProperty("permissions").EnumerateArray().Select(x => x.GetString()));

        var page = await Json(await client.GetAsync("/api/v1/products?pageNumber=1&pageSize=5&sortBy=sku"));
        Assert.Equal(5, page.GetProperty("items").GetArrayLength());
        Assert.Equal(20, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(4, page.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Sales_employee_cannot_use_admin_endpoints_or_change_warehouses()
    {
        var (client, _) = await SignInAsync("sales@smartflow.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/warehouses")).StatusCode);
        var create = await client.PostAsJsonAsync("/api/v1/warehouses", new { name = "Secret depot" });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Duplicate_sku_returns_a_field_error()
    {
        var (client, _) = await SignInAsync("admin@smartflow.com");
        var categories = await Json(await client.GetAsync("/api/v1/categories?pageSize=1"));
        var categoryId = categories.GetProperty("items")[0].GetProperty("id").GetString();
        var response = await client.PostAsJsonAsync("/api/v1/products", new { name = "Dup", sku = "PRD-001", categoryId, purchasePrice = 1, sellingPrice = 2, minimumStock = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("sku", out _));
    }

    [Fact]
    public async Task Refresh_tokens_rotate_and_reuse_revokes_the_session()
    {
        var (_, auth) = await SignInAsync("manager@smartflow.com");
        var first = auth.GetProperty("refreshToken").GetString();
        var client = factory.CreateClient();

        var rotated = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first });
        rotated.EnsureSuccessStatusCode();
        var second = (await Json(rotated)).GetProperty("refreshToken").GetString();
        Assert.NotEqual(first, second);

        // The old token is now spent. Presenting it again is treated as theft: everything is revoked.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = second })).StatusCode);
    }

    [Fact]
    public async Task Sales_workflow_end_to_end_with_roles_and_idempotency()
    {
        var (sales, _) = await SignInAsync("sales@smartflow.com");
        var (manager, _) = await SignInAsync("manager@smartflow.com");
        var (accountant, _) = await SignInAsync("accountant@smartflow.com");

        var stock = await Json(await sales.GetAsync("/api/v1/inventory/stock?pageSize=500"));
        var row = stock.GetProperty("items").EnumerateArray().First(r => r.GetProperty("available").GetDecimal() >= 20);
        var customer = (await Json(await sales.GetAsync("/api/v1/customers?pageSize=1"))).GetProperty("items")[0].GetProperty("id").GetString();
        var body = new { customerId = customer, discountPercent = 0, taxPercent = 14, lines = new[] { new { productId = row.GetProperty("productId").GetString(), quantity = 2, unitPrice = 100 } } };

        // The same Idempotency-Key must not create two orders.
        var request1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sales-orders") { Content = JsonContent.Create(body) };
        request1.Headers.Add("Idempotency-Key", "order-1");
        var created = await sales.SendAsync(request1);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var order = await Json(created);
        var orderId = order.GetProperty("id").GetString();
        Assert.Equal("PendingApproval", order.GetProperty("status").GetString());

        var request2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sales-orders") { Content = JsonContent.Create(body) };
        request2.Headers.Add("Idempotency-Key", "order-1");
        var replay = await sales.SendAsync(request2);
        Assert.Equal(orderId, (await Json(replay)).GetProperty("id").GetString());

        // Only a manager may approve.
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"/api/v1/sales-orders/{orderId}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.PostAsync($"/api/v1/sales-orders/{orderId}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsync($"/api/v1/sales-orders/{orderId}/confirm", null)).StatusCode);

        var invoice = (await Json(await accountant.GetAsync("/api/v1/invoices?status=Open&pageSize=100"))).GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("salesOrderId").GetString() == orderId);
        var invoiceId = invoice.GetProperty("id").GetString();
        var balance = invoice.GetProperty("balance").GetDecimal();

        var tooMuch = await accountant.PostAsJsonAsync("/api/v1/payments", new { invoiceId, amount = balance + 1, method = "Cash" });
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);
        Assert.True((await Json(tooMuch)).GetProperty("errors").TryGetProperty("amount", out _));

        Assert.Equal(HttpStatusCode.Created, (await accountant.PostAsJsonAsync("/api/v1/payments", new { invoiceId, amount = balance, method = "Card" })).StatusCode);
        var finished = await Json(await sales.GetAsync($"/api/v1/sales-orders/{orderId}"));
        Assert.Equal("Completed", finished.GetProperty("status").GetString());
    }
}
