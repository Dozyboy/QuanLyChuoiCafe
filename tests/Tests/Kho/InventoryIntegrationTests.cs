namespace QuanLyChuoiCafe.Tests.Kho;

/// <summary>Test tích hợp của Kho và phần ghép nối với Bán hàng, trên CSDL SQLite thật.</summary>
public sealed class InventoryIntegrationTests : IDisposable
{
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public void Flow_purchase_then_sell_deducts_stock_by_recipe()                // luồng: nhập kho → bán → trừ kho (QT7)
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 0);

        _w.Sell(2);

        Assert.Equal(180 - 36, _w.Quantity(1));
        Assert.Equal(300 - 60, _w.Quantity(2));
        Assert.Equal(1500 - 300, _w.Quantity(12));
        Assert.Equal(10 - 2, _w.Quantity(14));
    }

    [Fact]
    public void Insufficient_stock_rolls_back_the_whole_order()                  // QT7, QT9: rollback
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Inventory.RecordWaste(_w.Keeper, 1, 14, 9, "Ly nứt");           // chỉ còn 1 ly nhựa, các thứ khác vẫn đủ
        _w.Graph.Shifts.Open(_w.Cashier, 0);

        var ex = Assert.Throws<InsufficientStockException>(() => _w.Sell(2));

        Assert.Contains("Ly nhựa", ex.Message);
        Assert.Equal(180, _w.Quantity(1));   // cà phê đã trừ trước đó được hoàn lại
        Assert.Equal(0, _w.Scalar("SELECT (SELECT COUNT(*) FROM orders) + (SELECT COUNT(*) FROM order_lines) + (SELECT COUNT(*) FROM payments)"));
        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM stock_movements WHERE type = 1"));
    }

    [Fact]
    public void Product_without_recipe_cannot_be_sold()                          // QT8: rollback
    {
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var product = new Product(0, "Món mới", 1);
        _w.Graph.MasterData.SaveProduct(_w.Manager, product);
        var size = new ProductSize(0, product.Id, "M", 30_000);
        _w.Graph.MasterData.SaveSize(_w.Manager, size);
        var order = _w.Graph.Sales.NewOrder(_w.Cashier);
        order.AddItem(product, size, 1);

        Assert.Throws<MissingRecipeException>(() => _w.Graph.Sales.Checkout(_w.Cashier, order, PaymentMethod.Cash, 30_000));

        Assert.Equal(0, _w.Scalar("SELECT COUNT(*) FROM orders"));
    }

    [Fact]
    public void Failed_stock_take_changes_nothing()                              // QT12: rollback
    {
        _w.StockForCoffeeMilk(10);

        Assert.Throws<ValidationException>(() => _w.Graph.Inventory.RecordStockTake(_w.Manager, 1,
            new[] { new StockCount(1, 170, "Rơi vãi"), new StockCount(2, 290, null) }));   // dòng thứ hai thiếu lý do

        Assert.Equal(180, _w.Quantity(1));
    }

    [Fact]
    public void Approving_receipts_updates_stock_and_average_cost_then_locks_them()   // QT11
    {
        _w.Stock(1, 100, 200);
        var receipt = _w.Stock(1, 100, 300);

        var row = _w.Graph.Inventory.GetStockOverview(1).Single(r => r.Ingredient.Id == 1);
        Assert.Equal(200, row.Quantity);
        Assert.Equal(250, row.AvgCost);
        Assert.Throws<ValidationException>(() => _w.Graph.Inventory.AddReceiptLine(_w.Manager, receipt.Id, 2, 1, 1));
        Assert.Throws<ValidationException>(() => _w.Graph.Inventory.ApproveReceipt(_w.Manager, receipt.Id));
    }

    [Fact]
    public void Cross_module_reports_agree_with_orders_and_ledger()              // BC04, BC05
    {
        _w.StockForCoffeeMilk(20);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        _w.Sell(2);
        var cancelled = _w.Sell(1);
        _w.Graph.Sales.Cancel(_w.Manager, cancelled.Id, "Khách đổi ý");

        var profit = Assert.Single(_w.Graph.StockReports.GrossProfit(_w.Manager, 1, _w.Now, _w.Now).Rows);
        Assert.Equal(58_000m, profit[1]);   // đơn hủy không có doanh thu
        // 3 ly đã pha: 54 g cà phê × 250 + 90 ml sữa × 58 + 450 g đá × 3 + 3 ly × 700
        Assert.Equal(13_500m + 5_220m + 1_350m + 2_100m, profit[2]);
        var norm = _w.Graph.StockReports.ConsumptionVsNorm(_w.Manager, 1, _w.Now, _w.Now);
        Assert.Equal(54, norm.Rows.Single(r => (string)r[0] == "Hạt cà phê")[2]);
    }

    [Fact]
    public void Services_check_permissions_of_all_three_roles()                  // RBAC, gọi thẳng dịch vụ không qua giao diện
    {
        var recipe = new Recipe(1, new[] { new RecipeLine(1, 20), new RecipeLine(14, 1) });
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.Inventory.SaveRecipe(_w.Keeper, recipe));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.Inventory.CreateReceipt(_w.Cashier, 1, 1));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.StockReports.StockAndAlerts(_w.Keeper, 2));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.StockReports.GrossProfit(_w.Keeper, 1, _w.Now, _w.Now));

        _w.Graph.Inventory.SaveRecipe(_w.Manager, recipe);
        Assert.Equal(2, _w.Graph.Inventory.GetRecipes().Single(r => r.ProductSizeId == 1).Lines.Count);
    }
}
