using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SmartFlow.Domain.Entities;
using SmartFlow.Domain.Security;
using SmartFlow.Infrastructure.Identity;
using Unit = SmartFlow.Domain.Entities.Unit;

namespace SmartFlow.Infrastructure.Persistence;

public sealed class DbSeeder(ApplicationDbContext db, UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles,
    IConfiguration config, ILogger<DbSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedSecurityAsync(ct);
        if (config.GetValue<bool>("Seed:DemoData")) await SeedDemoAsync(ct);
    }

    /// <summary>Roles, permissions and the role-permission matrix. Idempotent, runs on every start.</summary>
    private async Task SeedSecurityAsync(CancellationToken ct)
    {
        var existing = await db.Permissions.ToDictionaryAsync(p => p.Name, ct);
        foreach (var name in Permissions.All().Where(n => !existing.ContainsKey(n)))
        {
            var permission = new Permission { Name = name, Module = name.Split('.')[0] };
            db.Permissions.Add(permission);
            existing[name] = permission;
        }
        await db.SaveChangesAsync(ct);

        foreach (var roleName in Roles.All)
        {
            var role = await roles.FindByNameAsync(roleName);
            if (role is null)
            {
                await roles.CreateAsync(new ApplicationRole(roleName));
                role = await roles.FindByNameAsync(roleName);
            }
            var have = await db.RolePermissions.Where(rp => rp.RoleId == role!.Id).Select(rp => rp.PermissionId).ToListAsync(ct);
            foreach (var name in Permissions.ByRole[roleName])
            {
                var id = existing[name].Id;
                if (!have.Contains(id)) db.RolePermissions.Add(new RolePermission { RoleId = role!.Id, PermissionId = id });
            }
        }
        await db.SaveChangesAsync(ct);

        // Optional first admin for real deployments: Seed__AdminEmail / Seed__AdminPassword.
        var adminEmail = config["Seed:AdminEmail"];
        var adminPassword = config["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
            await EnsureUserAsync("Administrator", adminEmail, adminPassword, Roles.Admin);
    }

    private async Task EnsureUserAsync(string fullName, string email, string password, string role)
    {
        if (await users.FindByEmailAsync(email) is not null) return;
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded) { logger.LogError("Could not seed {Email}: {Errors}", email, string.Join("; ", result.Errors.Select(e => e.Description))); return; }
        await users.AddToRoleAsync(user, role);
    }

    private async Task SeedDemoAsync(CancellationToken ct)
    {
        var password = config["Seed:DemoPassword"] ?? "Pass123!";
        await EnsureUserAsync("Admin User", "admin@smartflow.com", password, Roles.Admin);
        await EnsureUserAsync("Mona Manager", "manager@smartflow.com", password, Roles.Manager);
        await EnsureUserAsync("Sami Sales", "sales@smartflow.com", password, Roles.SalesEmployee);
        await EnsureUserAsync("Ines Inventory", "inventory@smartflow.com", password, Roles.InventoryEmployee);
        await EnsureUserAsync("Adel Accountant", "accountant@smartflow.com", password, Roles.Accountant);

        if (await db.Products.AnyAsync(ct)) return;
        var rnd = new Random(42);

        var categories = new[] { "Electronics", "Office Supplies", "Furniture", "Networking", "Accessories", "Packaging" }
            .Select(n => new Category { Name = n, Description = $"{n} products" }).ToList();
        var units = new[] { ("Piece", "PCS"), ("Kilogram", "KG"), ("Meter", "M"), ("Box", "BOX") }
            .Select(u => new Unit { Name = u.Item1, Symbol = u.Item2 }).ToList();
        var warehouses = new[] { ("Cairo Central", "Cairo"), ("Alexandria Port", "Alexandria"), ("Delta Depot", "Gharbia") }
            .Select(w => new Warehouse { Name = w.Item1, Location = w.Item2 }).ToList();
        db.Categories.AddRange(categories); db.Units.AddRange(units); db.Warehouses.AddRange(warehouses);

        (string Name, int Cat, int Unit)[] catalog =
        [
            ("Wireless Mouse", 4, 0), ("Mechanical Keyboard", 4, 0), ("27\" Monitor", 0, 0), ("USB-C Hub", 4, 0), ("Laptop Stand", 4, 0),
            ("Webcam HD", 0, 0), ("Ethernet Cable 5m", 3, 2), ("Wi-Fi Router", 3, 0), ("Network Switch 8-port", 3, 0), ("Office Chair", 2, 0),
            ("Standing Desk", 2, 0), ("Desk Lamp", 2, 0), ("A4 Paper Box", 1, 3), ("Stapler", 1, 0), ("Whiteboard Markers", 1, 3),
            ("Packing Tape", 5, 0), ("Bubble Wrap Roll", 5, 0), ("Cardboard Box M", 5, 3), ("Laptop Sleeve", 4, 0), ("Headset", 0, 0),
        ];
        var products = catalog.Select((c, i) =>
        {
            var cost = rnd.Next(30, 400);
            return new Product
            {
                Name = c.Name, Sku = $"PRD-{i + 1:000}", Barcode = $"622001{100000 + i * 37}", CategoryId = categories[c.Cat].Id, UnitId = units[c.Unit].Id,
                PurchasePrice = cost, SellingPrice = Math.Round(cost * 1.35m, 2), MinimumStock = rnd.Next(10, 30),
            };
        }).ToList();
        db.Products.AddRange(products);

        foreach (var w in warehouses)
        foreach (var p in products)
        {
            var stock = new WarehouseStock { ProductId = p.Id, WarehouseId = w.Id };
            var qty = rnd.NextDouble() < 0.15 ? rnd.Next(1, 8) : rnd.Next(25, 140);
            stock.Increase(qty);
            db.WarehouseStocks.Add(stock);
            db.StockTransactions.Add(new StockTransaction { ProductId = p.Id, WarehouseId = w.Id, Quantity = qty, Type = SmartFlow.Domain.Enums.StockTransactionType.AdjustmentIn, Note = "Opening balance", CreatedBy = "seed" });
        }

        db.Suppliers.AddRange(new[] { "Nile Tech Supplies", "Delta Office Trading", "Pyramid Electronics", "Al-Amal Packaging", "Cairo Furniture Co.", "Red Sea Networks" }
            .Select((n, i) => new Supplier { Name = n, Email = $"sales{i + 1}@supplier.example", Phone = $"010{rnd.Next(10000000, 99999999)}", Address = "Egypt" }));
        db.Customers.AddRange(new[] { "Al-Noor Stores", "Horus Retail", "Sinai Offices", "Giza Digital Mart", "Mansoura Computers", "Luxor Stationery", "Aswan Trading", "Fayoum Tech Hub" }
            .Select((n, i) => new Customer { Name = n, Email = $"buy{i + 1}@customer.example", Phone = $"011{rnd.Next(10000000, 99999999)}", Address = "Egypt" }));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Demo data seeded");
    }
}
