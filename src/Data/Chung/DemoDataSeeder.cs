using QuanLyChuoiCafe.Domain.BanHang;
using QuanLyChuoiCafe.Domain.Chung;
using QuanLyChuoiCafe.Domain.Kho;

namespace QuanLyChuoiCafe.Data;

public sealed record SeedSummary(IReadOnlyDictionary<string, long> RowCounts, int OrdersPaid, int OrdersCancelled,
    int OrdersBlocked)
{
    public long TotalRows => RowCounts.Values.Sum();
}

/// <summary>
/// Nạp dữ liệu mẫu nhiều tháng bằng chính các dịch vụ của chương trình (mở ca, bán hàng, nhập kho, kiểm kê...),
/// nên số liệu giữa Bán hàng và Kho luôn khớp nhau. Dùng bộ sinh số ngẫu nhiên cố định nên chạy lại cho kết quả giống nhau.
/// </summary>
public sealed class DemoDataSeeder
{
    // Mức dùng mỗi tuần của chi nhánh 1 (chi nhánh 2 bằng khoảng một nửa), nhà cung cấp và giá nhập một đơn vị.
    private static readonly Dictionary<string, (int WeeklyUse, int SupplierId, decimal Price)> Plan = new()
    {
        ["Hạt cà phê"] = (900, 1, 250), ["Đường"] = (180, 1, 22), ["Trà đen"] = (300, 1, 220), ["Bột matcha"] = (102, 1, 1100),
        ["Sữa đặc"] = (1080, 2, 58), ["Sữa tươi"] = (4800, 2, 28),
        ["Trân châu"] = (900, 3, 40), ["Đào ngâm"] = (1020, 3, 70), ["Cam tươi"] = (660, 3, 35), ["Sả"] = (90, 3, 25),
        ["Vải ngâm"] = (1200, 3, 60), ["Đá viên"] = (16800, 3, 3), ["Syrup đường"] = (2100, 3, 45), ["Ly nhựa"] = (108, 3, 700)
    };

    private readonly SqliteDatabase _db;
    private DateTime _now;
    private int _paid, _cancelled, _blocked;

    public DemoDataSeeder(SqliteDatabase database) => _db = database;

    public SeedSummary Run(DateTime from, DateTime to, int seed = 2026)
    {
        if (CountRows("orders") > 0)
            throw new ValidationException("Cơ sở dữ liệu đã có đơn hàng, không nạp thêm dữ liệu mẫu.");

        _db.FastWrites = true;
        try
        {
            Simulate(from.Date, to.Date, new Random(seed));
        }
        finally
        {
            _db.FastWrites = false;
        }
        return new SeedSummary(CountAll(), _paid, _cancelled, _blocked);
    }

    private void Simulate(DateTime from, DateTime to, Random rng)
    {
        _now = from.AddHours(6);
        var graph = new ServiceGraph(_db, () => _now);
        var password = SqliteDatabase.DemoPassword;
        var manager = graph.Auth.Login("quanly", password);
        var cashiers = new Dictionary<int, User>
        {
            [1] = graph.Auth.Login("thungan", password), [2] = graph.Auth.Login("thungan2", password)
        };
        var keepers = new Dictionary<int, User>
        {
            [1] = graph.Auth.Login("thukho", password), [2] = graph.Auth.Login("thukho2", password)
        };

        var menu = graph.Products.Search(null, null, true)
            .SelectMany(p => p.Sizes.Select(s => (Product: p, Size: s))).ToList();
        var promotions = graph.Promotions.GetValidOn(from);

        for (var day = from; day <= to; day = day.AddDays(1))
        {
            _now = day.AddHours(6);
            var restockDay = day == from || day.DayOfWeek == DayOfWeek.Monday;
            if (restockDay && day <= to.AddDays(-6))
            {
                Restock(graph, manager, 1, day == from ? 1.3 : 1, rng);
                Restock(graph, manager, 2, day == from ? 0.7 : 0.55, rng);
            }

            SellDay(graph, manager, cashiers[1], 1, day, rng.Next(3, 6), menu, promotions, rng);
            SellDay(graph, manager, cashiers[2], 2, day, rng.Next(1, 4), menu, promotions, rng);

            _now = day.AddHours(22).AddMinutes(30);
            if (day.DayOfYear % 6 == 0) Waste(graph, keepers[1], 1, rng);
            if (day.AddDays(1).Day == 1)
            {
                StockTake(graph, manager, 1, rng);
                StockTake(graph, manager, 2, rng);
            }
        }

        // Để lại một phiếu nhập đang chờ duyệt cho phần minh họa.
        _now = to.AddHours(23);
        var draft = graph.Inventory.CreateReceipt(manager, 1, 1);
        graph.Inventory.AddReceiptLine(manager, draft.Id, 1, 1000, 250);
    }

    private static void Restock(ServiceGraph graph, User manager, int branchId, double factor, Random rng)
    {
        // Mỗi nhà cung cấp một phiếu, nhập đủ dùng 1,5 tuần.
        foreach (var group in graph.Inventory.GetStockOverview(branchId).GroupBy(r => Plan[r.Ingredient.Name].SupplierId))
        {
            var missing = group.Select(r => (r.Ingredient, Quantity: (int)(Plan[r.Ingredient.Name].WeeklyUse * 1.5 * factor) - r.Quantity))
                .Where(x => x.Quantity > 0).ToList();
            if (missing.Count == 0) continue;

            var receipt = graph.Inventory.CreateReceipt(manager, group.Key, branchId);
            foreach (var (ingredient, quantity) in missing)
            {
                var price = Math.Round(Plan[ingredient.Name].Price * (decimal)(0.95 + rng.NextDouble() * 0.1), 1);
                graph.Inventory.AddReceiptLine(manager, receipt.Id, ingredient.Id, quantity, price);
            }
            graph.Inventory.ApproveReceipt(manager, receipt.Id);
        }
    }

    private void SellDay(ServiceGraph graph, User manager, User cashier, int branchId, DateTime day, int orderCount,
        List<(Product Product, ProductSize Size)> menu, IReadOnlyList<Promotion> promotions, Random rng)
    {
        _now = day.AddHours(7);
        var openingCash = branchId == 1 ? 500_000m : 300_000m;
        var shift = graph.Shifts.Open(cashier, openingCash);

        var times = Enumerable.Range(0, orderCount).Select(_ => day.AddHours(7).AddMinutes(rng.Next(10, 14 * 60)))
            .OrderBy(t => t).ToList();
        foreach (var time in times)
        {
            _now = time;
            try
            {
                var order = graph.Sales.NewOrder(cashier);
                foreach (var pick in Enumerable.Range(0, rng.Next(1, 4)).Select(_ => menu[rng.Next(menu.Count)]).DistinctBy(x => x.Size.Id))
                    order.AddItem(pick.Product, pick.Size, rng.Next(1, 3));

                if (rng.NextDouble() < 0.35)
                    order.ApplyDiscount(DiscountSelector.For(promotions[rng.Next(promotions.Count)], _now));

                var cash = rng.NextDouble() < 0.7;
                var received = cash ? Math.Ceiling(order.Total / 10_000m) * 10_000m : order.Total;
                graph.Sales.Checkout(cashier, order, cash ? PaymentMethod.Cash : PaymentMethod.BankTransfer, received);
                _paid++;

                if (rng.NextDouble() < 0.04)
                {
                    _now = time.AddMinutes(10);
                    graph.Sales.Cancel(manager, order.Id, "Khách đổi ý, hủy đơn");
                    _cancelled++;
                }
            }
            catch (DomainException)
            {
                _blocked++;   // ví dụ hết nguyên liệu: đơn bị chặn và hoàn tác, đúng quy tắc QT7, QT9
            }
        }

        _now = day.AddHours(22);
        var cashSales = new ShiftRepository(_db).GetCashSales(shift.Id);
        var difference = rng.NextDouble() < 0.1 ? -10_000m : 0m;
        graph.Shifts.Close(cashier, openingCash + cashSales + difference);
    }

    private static void Waste(ServiceGraph graph, User keeper, int branchId, Random rng)
    {
        var rows = graph.Inventory.GetStockOverview(branchId).Where(r => r.Quantity > 100).ToList();
        if (rows.Count == 0) return;
        var row = rows[rng.Next(rows.Count)];
        var quantity = Math.Max(1, (int)(row.Quantity * (0.01 + rng.NextDouble() * 0.02)));
        var reasons = new[] { "Hết hạn sử dụng", "Đổ vỡ khi pha chế", "Hư hỏng do bảo quản" };
        graph.Inventory.RecordWaste(keeper, branchId, row.Ingredient.Id, quantity, reasons[rng.Next(reasons.Length)]);
    }

    private static void StockTake(ServiceGraph graph, User manager, int branchId, Random rng)
    {
        var counts = graph.Inventory.GetStockOverview(branchId).Select(row =>
        {
            var loss = rng.NextDouble() < 0.35 ? (int)(row.Quantity * (0.005 + rng.NextDouble() * 0.025)) : 0;
            return new StockCount(row.Ingredient.Id, row.Quantity - loss, "Hao hụt tự nhiên khi bảo quản");
        }).ToList();
        graph.Inventory.RecordStockTake(manager, branchId, counts);
    }

    private long CountRows(string table)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {table}";   // tên bảng lấy từ danh sách cố định bên dưới
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static readonly string[] Tables =
    {
        "roles", "branches", "users", "categories", "products", "product_sizes", "promotions", "shifts",
        "orders", "order_lines", "payments", "ingredients", "suppliers", "recipe_lines",
        "stock_levels", "purchase_receipts", "purchase_lines", "stock_movements"
    };

    private IReadOnlyDictionary<string, long> CountAll() => Tables.ToDictionary(t => t, CountRows);
}
