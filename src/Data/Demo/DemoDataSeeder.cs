using QuanLyChuoiCafe.Domain.Discounts;
using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Exceptions;

namespace QuanLyChuoiCafe.Data.Demo;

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
    // Mức tồn mục tiêu mỗi tuần của chi nhánh 1 (chi nhánh 2 bằng khoảng một nửa).
    private static readonly Dictionary<string, decimal> WeeklyTarget = new()
    {
        ["Hạt cà phê"] = 1500, ["Sữa đặc"] = 1800, ["Sữa tươi"] = 8000, ["Đường"] = 300, ["Trà đen"] = 500,
        ["Bột matcha"] = 170, ["Trân châu"] = 1500, ["Đào ngâm"] = 1700, ["Cam tươi"] = 1100, ["Sả"] = 150,
        ["Vải ngâm"] = 2000, ["Đá viên"] = 28000, ["Syrup đường"] = 3500, ["Ly nhựa"] = 180
    };

    private static readonly string[] CustomerNames =
    {
        "Nguyễn Văn An", "Trần Thị Bình", "Lê Hoàng Cường", "Phạm Thu Dung", "Hoàng Minh Đức",
        "Vũ Thị Giang", "Đặng Quang Huy", "Bùi Thị Lan", "Ngô Văn Long", "Đỗ Thị Mai"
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

        var customers = CustomerNames.Select((name, i) => new Customer(0, name, $"09123456{i + 1:00}")).ToList();
        foreach (var customer in customers) graph.MasterData.SaveCustomer(manager, customer);

        var menu = graph.Products.Search(null, null, true)
            .SelectMany(p => p.Sizes.Select(s => (Product: p, Size: s))).ToList();
        var promotions = graph.Promotions.GetValidOn(from);

        for (var day = from; day <= to; day = day.AddDays(1))
        {
            _now = day.AddHours(6);
            var restockDay = day == from || day.DayOfWeek == DayOfWeek.Monday;
            if (restockDay && day <= to.AddDays(-6))
            {
                Restock(graph, manager, 1, day == from ? 1.3m : 1m, rng);
                Restock(graph, manager, 2, day == from ? 0.7m : 0.55m, rng);
            }

            SellDay(graph, manager, cashiers[1], 1, day, rng.Next(5, 9), menu, customers, promotions, rng);
            SellDay(graph, manager, cashiers[2], 2, day, rng.Next(2, 5), menu, customers, promotions, rng);

            _now = day.AddHours(22).AddMinutes(30);
            if (day.DayOfYear % 6 == 0) Waste(graph, keepers[1], 1, rng);
            if (day.DayOfYear % 14 == 0) TransferToBranch2(graph, manager, rng);
            if (day.AddDays(1).Day == 1)
            {
                StockTake(graph, manager, 1, rng);
                StockTake(graph, manager, 2, rng);
            }
        }

        // Để lại một phiếu nhập và một phiếu kiểm kê đang chờ duyệt cho phần minh họa.
        _now = to.AddHours(23);
        var supplier = graph.Inventory.GetSuppliers()[0];
        var ingredient = graph.Inventory.GetIngredients()[0];
        var draft = graph.Inventory.CreateReceipt(manager, supplier.Id, 1);
        graph.Inventory.AddReceiptLine(manager, draft.Id, ingredient.Id, 1000, 250);
        graph.Inventory.StartStockTake(keepers[1], 1);
    }

    private void Restock(ServiceGraph graph, User manager, int branchId, decimal factor, Random rng)
    {
        var suppliers = graph.Inventory.GetSuppliers();
        var prices = suppliers.ToDictionary(s => s.Id, s => graph.Inventory.GetSupplierPrices(s.Id).ToDictionary(p => p.IngredientId, p => p.Price));

        var orders = new Dictionary<int, List<(int IngredientId, decimal Quantity, decimal Price)>>();
        foreach (var row in graph.Inventory.GetStockOverview(branchId))
        {
            if (!WeeklyTarget.TryGetValue(row.Ingredient.Name, out var target)) continue;
            var missing = Math.Ceiling(target * 1.5m * factor - row.Quantity);   // dự trữ 1,5 lần mức dùng hàng tuần
            if (missing <= 0) continue;

            var cheapest = suppliers.Where(s => prices[s.Id].ContainsKey(row.Ingredient.Id))
                .OrderBy(s => prices[s.Id][row.Ingredient.Id]).FirstOrDefault();
            if (cheapest == null) continue;

            var basePrice = prices[cheapest.Id][row.Ingredient.Id];
            var price = Math.Round(basePrice * (decimal)(0.95 + rng.NextDouble() * 0.1), 1);
            if (!orders.TryGetValue(cheapest.Id, out var list)) orders[cheapest.Id] = list = new();
            list.Add((row.Ingredient.Id, missing, price));
        }

        foreach (var (supplierId, lines) in orders)
        {
            var receipt = graph.Inventory.CreateReceipt(manager, supplierId, branchId);
            foreach (var line in lines)
                graph.Inventory.AddReceiptLine(manager, receipt.Id, line.IngredientId, line.Quantity, line.Price);
            graph.Inventory.ApproveReceipt(manager, receipt.Id);
        }
    }

    private void SellDay(ServiceGraph graph, User manager, User cashier, int branchId, DateTime day, int orderCount,
        List<(Product Product, ProductSize Size)> menu, List<Customer> customers, IReadOnlyList<Promotion> promotions, Random rng)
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
                if (rng.NextDouble() < 0.4)
                    order.AssignCustomer(customers[rng.Next(customers.Count)].Id);

                var cash = rng.NextDouble() < 0.7;
                var received = cash ? Math.Ceiling(order.Total / 10_000m) * 10_000m : order.Total;
                graph.Sales.Checkout(cashier, order, cash ? PaymentMethod.Cash : PaymentMethod.BankTransfer, received);
                _paid++;

                if (rng.NextDouble() < 0.04)
                {
                    _now = time.AddMinutes(10);
                    graph.Sales.Cancel(manager, order.Id, shift.Id, "Khách đổi ý, hủy đơn");
                    _cancelled++;
                }
            }
            catch (DomainException)
            {
                _blocked++;   // ví dụ hết nguyên liệu: đơn bị chặn và hoàn tác, đúng quy tắc QT8/QT10
            }
        }

        _now = day.AddHours(22);
        var cashSales = graph.ShiftRepository.GetCashSales(shift.Id);
        var difference = rng.NextDouble() < 0.1 ? -10_000m : 0m;
        graph.Shifts.Close(cashier, openingCash + cashSales + difference);
    }

    private void Waste(ServiceGraph graph, User keeper, int branchId, Random rng)
    {
        var rows = graph.Inventory.GetStockOverview(branchId).Where(r => r.Quantity > 100).ToList();
        if (rows.Count == 0) return;
        var row = rows[rng.Next(rows.Count)];
        var quantity = Math.Round(row.Quantity * (decimal)(0.01 + rng.NextDouble() * 0.02));
        if (quantity <= 0) return;
        var reasons = new[] { "Hết hạn sử dụng", "Đổ vỡ khi pha chế", "Hư hỏng do bảo quản" };
        graph.Inventory.RecordWaste(keeper, branchId, row.Ingredient.Id, quantity, reasons[rng.Next(reasons.Length)]);
    }

    private void TransferToBranch2(ServiceGraph graph, User manager, Random rng)
    {
        var rows = graph.Inventory.GetStockOverview(1).Where(r => r.Quantity > 500).ToList();
        if (rows.Count == 0) return;
        var row = rows[rng.Next(rows.Count)];
        graph.Inventory.Transfer(manager, 1, 2, row.Ingredient.Id, Math.Round(row.Quantity * 0.08m));
    }

    private void StockTake(ServiceGraph graph, User manager, int branchId, Random rng)
    {
        var take = graph.Inventory.StartStockTake(manager, branchId);
        foreach (var line in take.Lines)
        {
            var actual = line.BookQty;
            string reason = null;
            if (line.BookQty > 10 && rng.NextDouble() < 0.35)
            {
                actual = Math.Max(0, line.BookQty - Math.Max(1, Math.Round(line.BookQty * (decimal)(0.005 + rng.NextDouble() * 0.025))));
                reason = "Hao hụt tự nhiên khi bảo quản";
            }
            graph.Inventory.SetCount(manager, take.Id, line.IngredientId, actual, reason);
        }
        graph.Inventory.ApproveStockTake(manager, take.Id);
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
        "roles", "branches", "users", "categories", "products", "product_sizes", "customers", "promotions", "shifts",
        "orders", "order_lines", "payments", "ingredients", "suppliers", "supplier_ingredients", "recipe_lines",
        "stock_levels", "purchase_receipts", "purchase_lines", "stock_movements", "stock_takes", "stock_take_lines"
    };

    private IReadOnlyDictionary<string, long> CountAll() => Tables.ToDictionary(t => t, CountRows);
}
