namespace QuanLyChuoiCafe.Tests;

/// <summary>Môi trường test tích hợp: CSDL SQLite tạm, đồng hồ điều khiển được, ba vai trò đã đăng nhập.</summary>
internal sealed class World : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"cafe_test_{Guid.NewGuid():N}.db");

    public World()
    {
        Db = new SqliteDatabase(_path);
        Db.Initialize(Path.Combine(AppContext.BaseDirectory, "Database"));
        Graph = new ServiceGraph(Db, () => Now);
        Manager = Graph.Auth.Login("quanly", SqliteDatabase.DemoPassword);
        Cashier = Graph.Auth.Login("thungan", SqliteDatabase.DemoPassword);
        Keeper = Graph.Auth.Login("thukho", SqliteDatabase.DemoPassword);
    }

    public DateTime Now { get; set; } = new(2026, 10, 5, 9, 0, 0);
    public SqliteDatabase Db { get; }
    public ServiceGraph Graph { get; }
    public User Manager { get; }
    public User Cashier { get; }
    public User Keeper { get; }

    /// <summary>Nhập kho một nguyên liệu cho chi nhánh 1 và duyệt phiếu.</summary>
    public PurchaseReceipt Stock(int ingredientId, int quantity, decimal price)
    {
        var receipt = Graph.Inventory.CreateReceipt(Manager, 1, 1);
        Graph.Inventory.AddReceiptLine(Manager, receipt.Id, ingredientId, quantity, price);
        Graph.Inventory.ApproveReceipt(Manager, receipt.Id);
        return receipt;
    }

    /// <summary>Nhập đủ nguyên liệu cho một số ly cà phê sữa size M: hạt cà phê, sữa đặc, đá, ly.</summary>
    public void StockForCoffeeMilk(int cups)
    {
        Stock(1, 18 * cups, 250);
        Stock(2, 30 * cups, 58);
        Stock(12, 150 * cups, 3);
        Stock(14, cups, 700);
    }

    /// <summary>Đơn nháp cà phê sữa size M (29.000 đ một ly) của thu ngân đang mở ca.</summary>
    public Order CoffeeMilk(int cups)
    {
        var order = Graph.Sales.NewOrder(Cashier);
        var product = Graph.Products.Search(null, "Cà phê sữa", true).Single();
        order.AddItem(product, product.Sizes.Single(s => s.Name == "M"), cups);
        return order;
    }

    /// <summary>Bán và thu đúng số tiền.</summary>
    public Order Sell(int cups, PaymentMethod method = PaymentMethod.Cash)
    {
        var order = CoffeeMilk(cups);
        Graph.Sales.Checkout(Cashier, order, method, order.Total);
        return order;
    }

    public int Quantity(int ingredientId) =>
        Graph.Inventory.GetStockOverview(1).Single(r => r.Ingredient.Id == ingredientId).Quantity;

    public long Scalar(string sql)
    {
        using var connection = Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void Dispose() => File.Delete(_path);
}
