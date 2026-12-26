namespace SmartFlow.Domain.Security;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string SalesEmployee = "SalesEmployee";
    public const string InventoryEmployee = "InventoryEmployee";
    public const string Accountant = "Accountant";
    public static readonly string[] All = [Admin, Manager, SalesEmployee, InventoryEmployee, Accountant];
}

/// <summary>Permission names are "module.action". They are stored in the database and emitted as JWT claims.</summary>
public static class Permissions
{
    public static readonly string[] Modules =
        ["products", "categories", "units", "warehouses", "inventory", "suppliers", "customers", "purchasing", "sales",
         "invoices", "payments", "expenses", "reports", "audit", "dashboard", "users"];

    public static string Read(string module) => $"{module}.read";
    public static string Write(string module) => $"{module}.write";

    public const string PurchasingApprove = "purchasing.approve";
    public const string PurchasingReceive = "purchasing.receive";
    public const string SalesApprove = "sales.approve";

    public static IEnumerable<string> All() =>
        Modules.SelectMany(m => new[] { Read(m), Write(m) }).Concat([PurchasingApprove, PurchasingReceive, SalesApprove]);

    private static IEnumerable<string> Rw(params string[] m) => m.SelectMany(x => new[] { Read(x), Write(x) });
    private static IEnumerable<string> Ro(params string[] m) => m.Select(Read);

    public static IReadOnlyDictionary<string, string[]> ByRole { get; } = new Dictionary<string, string[]>
    {
        [Roles.Admin] = All().ToArray(),
        [Roles.Manager] = Ro("products", "categories", "units", "warehouses", "inventory", "suppliers", "customers", "purchasing", "sales",
            "invoices", "payments", "expenses", "reports", "audit", "dashboard")
            .Concat([Write("purchasing"), Write("sales"), PurchasingApprove, SalesApprove]).ToArray(),
        [Roles.SalesEmployee] = Rw("customers", "sales").Concat(Ro("products", "categories", "units", "warehouses", "inventory", "invoices", "dashboard")).ToArray(),
        [Roles.InventoryEmployee] = Rw("products", "categories", "units", "inventory")
            .Concat(Ro("warehouses", "suppliers", "purchasing", "dashboard")).Concat([PurchasingReceive]).ToArray(),
        [Roles.Accountant] = Rw("invoices", "payments", "expenses").Concat(Ro("reports", "sales", "purchasing", "customers", "suppliers", "dashboard")).ToArray(),
    };
}
