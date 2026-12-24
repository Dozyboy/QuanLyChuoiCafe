using Microsoft.Data.Sqlite;
using QuanLyChuoiCafe.Data;
using QuanLyChuoiCafe.Data.Demo;
using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Exceptions;

namespace QuanLyChuoiCafe.Tests.Kho;

/// <summary>Thế giới thử nghiệm: CSDL SQLite tạm, đồng hồ điều khiển được, đủ ba vai trò đã đăng nhập.</summary>
internal sealed class World : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"cafe_kho_{Guid.NewGuid():N}.db");
    public DateTime Now = new(2026, 10, 5, 9, 0, 0);
    public ServiceGraph Graph { get; }
    public User Manager { get; }
    public User Cashier { get; }
    public User Keeper { get; }
    public SqliteDatabase Db { get; }

    public World()
    {
        Db = new SqliteDatabase(_path);
        Db.Initialize(Path.Combine(AppContext.BaseDirectory, "Database"));
        Graph = new ServiceGraph(Db, () => Now);
        Manager = Graph.Auth.Login("quanly", SqliteDatabase.DemoPassword);
        Cashier = Graph.Auth.Login("thungan", SqliteDatabase.DemoPassword);
        Keeper = Graph.Auth.Login("thukho", SqliteDatabase.DemoPassword);
    }

    /// <summary>Nhập kho một nguyên liệu và duyệt phiếu.</summary>
    public void Stock(int branchId, int ingredientId, decimal quantity, decimal price, int supplierId = 1)
    {
        var receipt = Graph.Inventory.CreateReceipt(Manager, supplierId, branchId);
        Graph.Inventory.AddReceiptLine(Manager, receipt.Id, ingredientId, quantity, price);
        Graph.Inventory.ApproveReceipt(Manager, receipt.Id);
    }

    /// <summary>Nhập đủ nguyên liệu cho cà phê sữa size M (mã size 3): hạt cà phê, sữa đặc, đá, ly.</summary>
    public void StockForCoffeeMilk(decimal times)
    {
        Stock(1, 1, 18 * times, 250);
        Stock(1, 2, 30 * times, 58);
        Stock(1, 12, 150 * times, 3);
        Stock(1, 14, 1 * times, 700);
    }

    public Order OrderOf(int productId, int sizeId, int quantity)
    {
        var order = Graph.Sales.NewOrder(Cashier);
        var product = Graph.Products.Search(null, null, true).Single(p => p.Id == productId);
        order.AddItem(product, product.Sizes.Single(s => s.Id == sizeId), quantity);
        return order;
    }

    public long Scalar(string sql)
    {
        using var connection = Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public decimal Quantity(int branchId, int ingredientId) =>
        Graph.Inventory.GetStockOverview(branchId).Single(r => r.Ingredient.Id == ingredientId).Quantity;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}

public sealed class KhoIntegrationTests : IDisposable
{
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public void Paying_an_order_deducts_stock_by_recipe_in_the_same_transaction()      // QT8
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var order = _w.OrderOf(2, 3, 2);   // 2 cà phê sữa size M

        _w.Graph.Sales.Checkout(_w.Cashier, order, PaymentMethod.Cash, 100_000);

        Assert.Equal(180 - 36, _w.Quantity(1, 1));
        Assert.Equal(300 - 60, _w.Quantity(1, 2));
        Assert.Equal(1500 - 300, _w.Quantity(1, 12));
        Assert.Equal(10 - 2, _w.Quantity(1, 14));
        Assert.Equal(4, _w.Scalar("SELECT COUNT(*) FROM stock_movements WHERE type = 1"));
    }

    [Fact]
    public void Insufficient_stock_rolls_back_the_whole_order()                        // QT8 + QT10
    {
        _w.StockForCoffeeMilk(1);   // chỉ đủ 1 ly
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var order = _w.OrderOf(2, 3, 2);

        var ex = Assert.Throws<InsufficientStockException>(() =>
            _w.Graph.Sales.Checkout(_w.Cashier, order, PaymentMethod.Cash, 100_000));

        Assert.Contains("Hạt cà phê", ex.Message);
        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM orders"));
        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM stock_movements WHERE type = 1"));
        Assert.Equal(18, _w.Quantity(1, 1));
        Assert.Equal(OrderStatus.Draft, order.Status);
    }

    [Fact]
    public void Product_without_recipe_cannot_be_sold()                                // QT9
    {
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var product = new Product(0, "Món mới chưa có công thức", 1);
        _w.Graph.Products.Add(product);
        var size = new ProductSize(0, product.Id, "M", 30_000);
        _w.Graph.Products.AddSize(size);
        var order = _w.Graph.Sales.NewOrder(_w.Cashier);
        order.AddItem(product, size, 1);

        var ex = Assert.Throws<MissingRecipeException>(() => _w.Graph.Sales.Checkout(_w.Cashier, order, PaymentMethod.Cash, 30_000));

        Assert.Contains("Món mới chưa có công thức (M)", ex.Message);
        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM orders"));
    }

    [Fact]
    public void Cancelling_a_paid_order_records_waste_and_does_not_restock()           // QT14
    {
        _w.StockForCoffeeMilk(10);
        var shift = _w.Graph.Shifts.Open(_w.Cashier, 0);
        var order = _w.OrderOf(2, 3, 1);
        _w.Graph.Sales.Checkout(_w.Cashier, order, PaymentMethod.Cash, 30_000);
        var afterSale = _w.Quantity(1, 1);

        _w.Graph.Sales.Cancel(_w.Manager, order.Id, shift.Id, "Khách đổi ý");

        Assert.Equal(afterSale, _w.Quantity(1, 1));
        Assert.Equal(4, _w.Scalar("SELECT COUNT(*) FROM stock_movements WHERE type = 2"));
        Assert.Equal(0, _w.Scalar("SELECT SUM(delta) FROM stock_movements WHERE type = 2"));
    }

    [Fact]
    public void Approving_a_receipt_updates_stock_and_average_cost_and_locks_the_receipt()
    {
        _w.Stock(1, 1, 100, 200);
        _w.Stock(1, 1, 100, 300);

        var level = _w.Graph.Inventory.GetStockOverview(1).Single(r => r.Ingredient.Id == 1);
        Assert.Equal(200, level.Quantity);
        Assert.Equal(250, level.AvgCost);

        var receipt = _w.Graph.Inventory.GetReceipts(1, ReceiptStatus.Approved).First();
        Assert.Throws<ValidationException>(() => _w.Graph.Inventory.AddReceiptLine(_w.Manager, receipt.Id, 2, 1, 1));
    }

    [Fact]
    public void Transfer_between_branches_keeps_total_and_cost()
    {
        _w.Stock(1, 1, 1000, 250);
        _w.Graph.Inventory.Transfer(_w.Manager, 1, 2, 1, 400);

        Assert.Equal(600, _w.Quantity(1, 1));
        Assert.Equal(400, _w.Quantity(2, 1));
        Assert.Equal(250, _w.Graph.Inventory.GetStockOverview(2).Single(r => r.Ingredient.Id == 1).AvgCost);
        Assert.Throws<InsufficientStockException>(() => _w.Graph.Inventory.Transfer(_w.Manager, 1, 2, 1, 601));
    }

    [Fact]
    public void Stock_take_approval_corrects_stock_and_logs_adjustment()
    {
        _w.Stock(1, 1, 1000, 250);
        var take = _w.Graph.Inventory.StartStockTake(_w.Keeper, 1);
        foreach (var line in take.Lines)
            _w.Graph.Inventory.SetCount(_w.Keeper, take.Id, line.IngredientId, line.IngredientId == 1 ? 940 : line.BookQty,
                line.IngredientId == 1 ? "Rơi vãi khi đong" : null);

        _w.Graph.Inventory.ApproveStockTake(_w.Manager, take.Id);

        Assert.Equal(940, _w.Quantity(1, 1));
        Assert.Equal(-60, _w.Scalar("SELECT CAST(delta AS INTEGER) FROM stock_movements WHERE type = 6"));
        Assert.Equal(StockTakeStatus.Approved, _w.Graph.Inventory.GetStockTake(take.Id).Status);
    }

    [Fact]
    public void Stock_take_approval_keeps_sales_made_while_counting()                  // QT13
    {
        _w.StockForCoffeeMilk(10);                                  // 180 g cà phê
        var take = _w.Graph.Inventory.StartStockTake(_w.Keeper, 1);
        foreach (var line in take.Lines)
            _w.Graph.Inventory.SetCount(_w.Keeper, take.Id, line.IngredientId, line.IngredientId == 1 ? 170 : line.BookQty,
                line.IngredientId == 1 ? "Rơi vãi khi đong" : null);

        // Trong lúc chờ duyệt vẫn bán 1 ly (18 g cà phê).
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        _w.Graph.Sales.Checkout(_w.Cashier, _w.OrderOf(2, 3, 1), PaymentMethod.Cash, 30_000);
        _w.Graph.Inventory.ApproveStockTake(_w.Manager, take.Id);

        Assert.Equal(180 - 18 - 10, _w.Quantity(1, 1));
        Assert.Equal(_w.Quantity(1, 1), _w.Scalar("SELECT CAST(SUM(delta) AS INTEGER) FROM stock_movements WHERE branch_id = 1 AND ingredient_id = 1"));
    }

    [Fact]
    public void Two_stock_takes_of_the_same_moment_do_not_adjust_twice()               // QT13
    {
        _w.Stock(1, 1, 1000, 250);
        var first = _w.Graph.Inventory.StartStockTake(_w.Keeper, 1);
        var second = _w.Graph.Inventory.StartStockTake(_w.Keeper, 1);
        foreach (var take in new[] { first, second })
            foreach (var line in take.Lines)
                _w.Graph.Inventory.SetCount(_w.Keeper, take.Id, line.IngredientId, line.IngredientId == 1 ? 940 : line.BookQty,
                    line.IngredientId == 1 ? "Rơi vãi khi đong" : null);
        _w.Graph.Inventory.ApproveStockTake(_w.Manager, first.Id);

        Assert.Throws<ValidationException>(() => _w.Graph.Inventory.ApproveStockTake(_w.Manager, second.Id));

        Assert.Equal(940, _w.Quantity(1, 1));
    }

    [Fact]
    public void Gross_profit_title_shows_the_whole_months_it_covers()                  // BC05
    {
        var table = _w.Graph.StockReports.GrossProfit(_w.Manager, 1, new DateTime(2026, 10, 15), new DateTime(2026, 10, 20));

        Assert.Equal("BC05 Lãi gộp 01/10/2026 - 20/10/2026", table.Title);
    }

    [Fact]
    public void Cancelling_uses_the_amounts_and_costs_of_the_original_sale()           // QT14
    {
        _w.StockForCoffeeMilk(10);
        var shift = _w.Graph.Shifts.Open(_w.Cashier, 0);
        var order = _w.OrderOf(2, 3, 1);
        _w.Graph.Sales.Checkout(_w.Cashier, order, PaymentMethod.Cash, 30_000);

        // Sau khi bán, công thức và giá vốn đều đổi.
        _w.Graph.Inventory.SaveRecipe(_w.Manager, new Recipe(3, new[] { new RecipeLine(1, 25) }));
        _w.Stock(1, 1, 1000, 400);
        _w.Graph.Sales.Cancel(_w.Manager, order.Id, shift.Id, "Khách đổi ý");

        Assert.Equal(4, _w.Scalar("SELECT COUNT(*) FROM stock_movements WHERE type = 2"));
        Assert.Equal(18, _w.Scalar("SELECT CAST(amount AS INTEGER) FROM stock_movements WHERE type = 2 AND ingredient_id = 1"));
        Assert.Equal(250, _w.Scalar("SELECT CAST(unit_cost AS INTEGER) FROM stock_movements WHERE type = 2 AND ingredient_id = 1"));
        var profit = _w.Graph.StockReports.GrossProfit(_w.Manager, 1, _w.Now.Date, _w.Now.Date);
        Assert.Equal(0m, Assert.Single(profit.Rows)[2]);            // đơn duy nhất đã hủy nên giá vốn bằng 0
    }

    [Fact]
    public void Keeper_cannot_read_stock_reports_of_another_branch()
    {
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.StockReports.StockAndAlerts(_w.Keeper, 2));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.StockReports.ConsumptionVsNorm(_w.Keeper, 2, _w.Now, _w.Now));
        Assert.NotEmpty(_w.Graph.StockReports.StockAndAlerts(_w.Keeper, 1).Rows);
    }

    [Fact]
    public void Recipe_can_be_replaced_by_manager_only()
    {
        var recipe = new Recipe(1, new[] { new RecipeLine(1, 20), new RecipeLine(14, 1) });
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.Inventory.SaveRecipe(_w.Keeper, recipe));

        _w.Graph.Inventory.SaveRecipe(_w.Manager, recipe);

        Assert.Equal(2, _w.Graph.Inventory.GetRecipe(1).Lines.Count);
        Assert.Equal(20, _w.Graph.Inventory.GetRecipe(1).Lines.Single(l => l.IngredientId == 1).Quantity);
    }

    [Fact]
    public void Sales_and_stock_reports_agree_with_the_ledger()
    {
        _w.StockForCoffeeMilk(20);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var first = _w.OrderOf(2, 3, 2);
        var second = _w.OrderOf(2, 3, 1);
        _w.Graph.Sales.Checkout(_w.Cashier, first, PaymentMethod.Cash, 100_000);
        _w.Graph.Sales.Checkout(_w.Cashier, second, PaymentMethod.BankTransfer, 29_000);

        var daily = _w.Graph.SalesReports.DailyRevenue(_w.Manager, 1, _w.Now.Date, _w.Now.Date);
        var total = daily.Rows.Last();
        Assert.Equal(2, total[1]);
        Assert.Equal(87_000m, total[4]);

        var profit = _w.Graph.StockReports.GrossProfit(_w.Manager, 1, _w.Now.Date, _w.Now.Date);
        var row = Assert.Single(profit.Rows);
        Assert.Equal(87_000m, row[1]);
        // 3 ly: 54 g cà phê × 250 + 90 ml sữa × 58 + 450 g đá × 3 + 3 ly × 700
        Assert.Equal(13_500m + 5_220m + 1_350m + 2_100m, row[2]);

        var norm = _w.Graph.StockReports.ConsumptionVsNorm(_w.Manager, 1, _w.Now.Date, _w.Now.Date);
        Assert.Equal(54m, norm.Rows.Single(r => (string)r[0] == "Hạt cà phê")[2]);
    }
}

public sealed class DemoDataTests : IDisposable
{
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public void Seeder_builds_consistent_multi_month_data()
    {
        var summary = new DemoDataSeeder(_w.Db).Run(new DateTime(2026, 9, 1), new DateTime(2026, 10, 31));

        Assert.True(summary.TotalRows >= 120);
        Assert.True(summary.RowCounts.Count(t => t.Value > 0) >= 11);
        Assert.True(summary.OrdersPaid > 100);
        Assert.True(summary.OrdersCancelled > 0);

        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM stock_levels WHERE quantity < 0"));
        Assert.Equal(2, _w.Scalar("SELECT COUNT(DISTINCT strftime('%Y-%m', paid_at)) FROM payments"));
        Assert.True(_w.Scalar("SELECT COUNT(*) FROM purchase_receipts WHERE status = 0") >= 1);   // phiếu chờ duyệt
        Assert.True(_w.Scalar("SELECT COUNT(*) FROM stock_takes WHERE status = 1") >= 2);          // đã kiểm kê cuối tháng
        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM shifts WHERE closed_at IS NULL"));

        // Báo cáo trên dữ liệu thật chạy nhanh và khớp với sổ: tổng BC01 = tổng tiền các đơn chưa hủy.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var from = new DateTime(2026, 9, 1);
        var to = new DateTime(2026, 10, 31);
        var daily = _w.Graph.SalesReports.DailyRevenue(_w.Manager, 1, from, to);
        _w.Graph.SalesReports.TopProducts(_w.Manager, 1, from, to);
        _w.Graph.StockReports.ConsumptionVsNorm(_w.Manager, 1, from, to);
        _w.Graph.StockReports.GrossProfit(_w.Manager, 1, from, to);
        _w.Graph.StockReports.StockAndAlerts(_w.Manager, 1);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"Báo cáo chậm: {watch.Elapsed}");
        var expected = _w.Scalar(@"SELECT SUM(p.amount_due) FROM payments p JOIN orders o ON o.id = p.order_id
                                   JOIN shifts s ON s.id = o.shift_id WHERE o.status = 1 AND s.branch_id = 1");
        Assert.Equal((decimal)expected, daily.Rows.Last()[4]);

        // Tồn sổ khớp nhật ký: tồn hiện tại = tổng delta của mọi dòng nhật ký.
        Assert.Equal(0, _w.Scalar(@"
            SELECT COUNT(*) FROM stock_levels l
            WHERE ABS(l.quantity - COALESCE((SELECT SUM(delta) FROM stock_movements m
                      WHERE m.branch_id = l.branch_id AND m.ingredient_id = l.ingredient_id), 0)) > 0.01"));
    }

    [Fact]
    public void Rollback_and_permissions_hold_on_seeded_data()                         // QT8, QT10, RBAC
    {
        var from = new DateTime(2026, 9, 1);
        Assert.True(new DemoDataSeeder(_w.Db).Run(from, from.AddDays(6)).TotalRows >= 120);
        _w.Now = from.AddDays(7).AddHours(9);
        _w.Graph.Shifts.Open(_w.Cashier, 0);

        // Xả hết hạt cà phê rồi bán: đơn phải bị hoàn tác, mọi bảng của cả hai phân hệ giữ nguyên số dòng.
        _w.Graph.Inventory.RecordWaste(_w.Keeper, 1, 1, _w.Quantity(1, 1), "Hết hạn sử dụng");
        const string allRows = "SELECT (SELECT COUNT(*) FROM orders) + (SELECT COUNT(*) FROM order_lines) + (SELECT COUNT(*) FROM payments) + (SELECT COUNT(*) FROM stock_movements)";
        var before = _w.Scalar(allRows);
        Assert.Throws<InsufficientStockException>(() =>
            _w.Graph.Sales.Checkout(_w.Cashier, _w.OrderOf(2, 3, 1), PaymentMethod.Cash, 30_000));
        Assert.Equal(before, _w.Scalar(allRows));

        // Ba vai trò, gọi thẳng dịch vụ (không qua giao diện) vẫn bị chặn đúng quyền.
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.Sales.NewOrder(_w.Keeper));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.Inventory.StartStockTake(_w.Cashier, 1));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.StockReports.GrossProfit(_w.Keeper, 1, from, _w.Now));
        Assert.NotEmpty(_w.Graph.StockReports.GrossProfit(_w.Manager, 1, from, _w.Now).Rows);
    }

    [Fact]
    public void Seeder_refuses_to_run_twice()
    {
        var seeder = new DemoDataSeeder(_w.Db);
        seeder.Run(new DateTime(2026, 9, 1), new DateTime(2026, 9, 7));
        Assert.Throws<ValidationException>(() => seeder.Run(new DateTime(2026, 9, 1), new DateTime(2026, 9, 7)));
    }
}
