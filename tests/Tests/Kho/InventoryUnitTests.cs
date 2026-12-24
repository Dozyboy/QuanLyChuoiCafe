namespace QuanLyChuoiCafe.Tests.Kho;

public class StockLevelTests
{
    [Fact]
    public void Receive_computes_weighted_average_cost()
    {
        var level = new StockLevel(1, 1, 100, 10);   // 100 đơn vị giá 10
        level.Receive(300, 20);                      // thêm 300 đơn vị giá 20 -> (1.000 + 6.000) / 400
        Assert.Equal(400, level.Quantity);
        Assert.Equal(17.5m, level.AvgCost);
    }

    [Fact]
    public void Deducting_more_than_stock_is_rejected_and_keeps_quantity()       // QT9
    {
        var level = new StockLevel(1, 1, 50, 10);
        var ex = Assert.Throws<InsufficientStockException>(() => level.Deduct(51, "Đường"));
        Assert.Contains("Đường", ex.Message);
        Assert.Equal(50, level.Quantity);
    }

    [Fact]
    public void Stock_can_be_used_up_exactly()                                   // QT9: đúng bằng tồn vẫn bán được
    {
        var level = new StockLevel(1, 1, 50, 10);
        level.Deduct(50, "Đường");
        Assert.Equal(0, level.Quantity);
    }
}

public class ReceiptTests
{
    [Fact]
    public void Approved_receipt_cannot_be_edited()                              // QT11
    {
        var receipt = new PurchaseReceipt(1, 1, 1, DateTime.Now);
        receipt.AddLine(1, 100, 10);
        receipt.Approve(DateTime.Now);
        Assert.Throws<ValidationException>(() => receipt.AddLine(2, 1, 1));
        Assert.Throws<ValidationException>(() => receipt.RemoveLine(1));
        Assert.Throws<ValidationException>(() => receipt.Approve(DateTime.Now));
    }

    [Fact]
    public void Empty_receipt_cannot_be_approved() =>
        Assert.Throws<ValidationException>(() => new PurchaseReceipt(1, 1, 1, DateTime.Now).Approve(DateTime.Now));
}

/// <summary>Trừ kho khi nhận sự kiện "đơn đã thanh toán" do test tự tạo, không cần phân hệ Bán hàng.</summary>
public class StockLedgerHandlerTests
{
    private readonly InMemoryInventory _data = new();

    public StockLedgerHandlerTests()
    {
        _data.Ingredients.AddRange(new[] { new Ingredient(1, "Hạt cà phê", "g", 0), new Ingredient(2, "Sữa đặc", "ml", 0) });
        _data.Recipes.Add(new Recipe(10, new[] { new RecipeLine(1, 18), new RecipeLine(2, 30) }));
        _data.Recipes.Add(new Recipe(11, new[] { new RecipeLine(1, 24) }));
        _data.Levels.AddRange(new[] { new StockLevel(1, 1, 100, 250), new StockLevel(1, 2, 70, 58) });
    }

    private void Pay(params SoldItem[] items) =>
        new StockLedgerHandler().OnOrderPaid(new OrderPaidEvent(7, 1, DateTime.Now, items), _data);

    [Fact]
    public void Recipe_is_multiplied_by_quantity_and_merged_per_ingredient()
    {
        Pay(new SoldItem(10, "Cà phê sữa (M)", 2), new SoldItem(11, "Cà phê đen (L)", 1));

        Assert.Equal(100 - 60, _data.Quantity(1));   // 2×18 + 1×24
        Assert.Equal(70 - 60, _data.Quantity(2));    // 2×30
        var movement = _data.Movements.Single(m => m.IngredientId == 1);
        Assert.Equal(StockMovementType.Sale, movement.Type);
        Assert.Equal(-60, movement.Delta);
        Assert.Equal(250, movement.UnitCost);
    }

    [Fact]
    public void Missing_recipe_blocks_the_sale()                                 // QT8
    {
        var ex = Assert.Throws<MissingRecipeException>(() => Pay(new SoldItem(99, "Món mới (M)", 1)));
        Assert.Contains("Món mới (M)", ex.Message);
    }

    [Fact]
    public void One_short_ingredient_blocks_the_sale()                           // QT9
    {
        var ex = Assert.Throws<InsufficientStockException>(() => Pay(new SoldItem(10, "Cà phê sữa (M)", 3)));
        Assert.Contains("Sữa đặc", ex.Message);   // cần 90, chỉ còn 70
    }
}

public class InventoryServiceTests
{
    private static readonly User Manager = new(1, "quanly", "Quản lý", "x", Role.Manager, 1);
    private static readonly User Keeper = new(3, "thukho", "Thủ kho", "x", Role.StockKeeper, 1);

    private readonly InMemoryInventory _data = new();
    private readonly InventoryService _service;

    public InventoryServiceTests()
    {
        _data.Ingredients.AddRange(new[] { new Ingredient(1, "Hạt cà phê", "g", 500), new Ingredient(2, "Sữa đặc", "ml", 600) });
        _data.Levels.AddRange(new[] { new StockLevel(1, 1, 500, 250), new StockLevel(1, 2, 300, 58) });
        _service = new InventoryService(_data, () => new DateTime(2026, 12, 1, 8, 0, 0));
    }

    [Fact]
    public void Low_stock_is_flagged_only_below_minimum()                        // QT10
    {
        var low = Assert.Single(_service.GetStockOverview(1), r => r.IsLow);     // hạt cà phê đúng bằng mức 500: chưa cảnh báo
        Assert.Equal("Sữa đặc", low.Ingredient.Name);
        Assert.Equal(900, low.SuggestedPurchase);                                // 2×600 - 300
    }

    [Fact]
    public void Stock_take_sets_the_counted_quantity_and_logs_the_difference()   // QT12
    {
        _service.RecordStockTake(Manager, 1, new[] { new StockCount(1, 450, "Rơi vãi"), new StockCount(2, 300, null) });

        Assert.Equal(450, _data.Quantity(1));
        var movement = Assert.Single(_data.Movements);   // dòng không lệch thì không ghi nhật ký
        Assert.Equal(StockMovementType.Adjustment, movement.Type);
        Assert.Equal(-50, movement.Delta);
    }

    [Fact]
    public void Stock_take_needs_a_reason_for_differences() =>                   // QT12
        Assert.Throws<ValidationException>(() => _service.RecordStockTake(Manager, 1, new[] { new StockCount(1, 450, " ") }));

    [Fact]
    public void Only_manager_can_record_a_stock_take() =>                        // QT12
        Assert.Throws<PermissionDeniedException>(() => _service.RecordStockTake(Keeper, 1, new[] { new StockCount(1, 450, "Rơi vãi") }));

    [Fact]
    public void Waste_needs_a_reason_and_is_logged()
    {
        Assert.Throws<ValidationException>(() => _service.RecordWaste(Keeper, 1, 2, 100, " "));
        _service.RecordWaste(Keeper, 1, 2, 100, "Đổ vỡ");
        Assert.Equal(200, _data.Quantity(2));
        Assert.Equal(-100, Assert.Single(_data.Movements).Delta);
    }

    [Fact]
    public void Keeper_can_only_work_in_own_branch() =>
        Assert.Throws<PermissionDeniedException>(() => _service.RecordWaste(Keeper, 2, 1, 10, "Hỏng"));
}

/// <summary>Báo cáo kho với bản giả của phân hệ Bán hàng (IRevenueSource).</summary>
public class StockReportTests
{
    private static readonly DateTime Sep = new(2026, 9, 1);
    private static readonly User Manager = new(1, "quanly", "Quản lý", "x", Role.Manager, 1);

    private readonly InMemoryInventory _data = new();
    private readonly FakeRevenueSource _sales = new();
    private readonly StockReportService _reports;

    public StockReportTests()
    {
        _data.Ingredients.Add(new Ingredient(1, "Hạt cà phê", "g", 0));
        _reports = new StockReportService(_data, new InventoryService(_data, () => Sep), _sales);
    }

    private void Log(StockMovementType type, int delta) =>
        _data.Movements.Add(new StockMovement(1, 1, type, delta, 250, Sep.AddDays(1), "thử"));

    [Fact]
    public void Gross_profit_is_revenue_minus_cost_of_sold_ingredients()         // BC05
    {
        _sales.Revenue[Sep] = 100_000;
        Log(StockMovementType.Sale, -80);      // giá vốn 20.000
        Log(StockMovementType.Purchase, 500);  // nhập kho không phải giá vốn hàng bán

        var row = Assert.Single(_reports.GrossProfit(Manager, 1, Sep, Sep.AddDays(29)).Rows);

        Assert.Equal(new object[] { "09/2026", 100_000m, 20_000m, 80_000m, 80m }, row);
    }

    [Fact]
    public void Month_without_sales_has_zero_margin_instead_of_dividing_by_zero() =>
        Assert.Equal(0m, Assert.Single(_reports.GrossProfit(Manager, 1, Sep, Sep.AddDays(10)).Rows)[4]);

    [Fact]
    public void Consumption_report_separates_norm_from_waste_and_loss()          // BC04
    {
        Log(StockMovementType.Sale, -1000);
        Log(StockMovementType.Waste, -30);
        Log(StockMovementType.Adjustment, -20);

        var row = Assert.Single(_reports.ConsumptionVsNorm(Manager, 1, Sep, Sep.AddDays(29)).Rows);

        Assert.Equal(new object[] { "Hạt cà phê", "g", 1000, 1050, 50, 5m }, row);
    }
}

public class ExportTests                                                         // mẫu Factory Method
{
    [Fact]
    public void Excel_job_writes_title_header_and_numbers()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bc_{Guid.NewGuid():N}.xlsx");
        var table = new ReportTable("Báo cáo thử", new[] { "Món", "Doanh thu" }, new[] { new object[] { "Cà phê sữa", 1234567m } });
        try
        {
            ReportExportJob job = new ExcelExportJob();
            job.Run(table, path);

            using var workbook = new ClosedXML.Excel.XLWorkbook(path);
            var sheet = workbook.Worksheet(1);
            Assert.Equal(".xlsx", job.FileExtension);
            Assert.Equal("Báo cáo thử", sheet.Cell("A1").GetString());
            Assert.Equal("Doanh thu", sheet.Cell("B3").GetString());
            Assert.Equal(1234567, sheet.Cell("B4").GetDouble());
        }
        finally { File.Delete(path); }
    }
}
