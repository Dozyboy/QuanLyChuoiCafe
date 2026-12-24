using QuanLyChuoiCafe.Data.Export;
using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Events;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Domain.Inventory;
using QuanLyChuoiCafe.Domain.Reports;
using QuanLyChuoiCafe.Domain.Services;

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
    public void Deduct_more_than_stock_is_rejected_and_keeps_quantity()      // QT10
    {
        var level = new StockLevel(1, 1, 50, 10);
        var ex = Assert.Throws<InsufficientStockException>(() => level.Deduct(60, "Đường"));
        Assert.Contains("Đường", ex.Message);
        Assert.Equal(50, level.Quantity);
    }
}

public class ReceiptTests
{
    [Fact]
    public void Approved_receipt_cannot_be_edited()                           // QT12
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

public class PlannerTests
{
    private static Recipe Coffee() => new(10, new[] { new RecipeLine(1, 18), new RecipeLine(2, 30) });
    private static string Name(int id) => $"Size {id}";

    [Fact]
    public void Requirements_multiply_recipe_by_quantity_and_merge_lines()
    {
        var recipes = new Dictionary<int, Recipe> { [10] = Coffee(), [11] = new Recipe(11, new[] { new RecipeLine(1, 24) }) };
        var uses = StockDeductionPlanner.Requirements(new[] { new SoldItem(10, 2), new SoldItem(11, 1) }, recipes, Name);

        Assert.Equal(60, uses.Single(u => u.IngredientId == 1).Amount);   // 2×18 + 1×24
        Assert.Equal(60, uses.Single(u => u.IngredientId == 2).Amount);
    }

    [Fact]
    public void Missing_recipe_blocks_the_sale()                              // QT9
    {
        var ex = Assert.Throws<MissingRecipeException>(() =>
            StockDeductionPlanner.Requirements(new[] { new SoldItem(99, 1) }, new Dictionary<int, Recipe>(), Name));
        Assert.Contains("Size 99", ex.Message);
    }

    [Fact]
    public void Deduct_creates_sale_movements_with_negative_delta()
    {
        var levels = new Dictionary<int, StockLevel> { [1] = new(1, 1, 100, 250), [2] = new(1, 2, 100, 58) };
        var uses = StockDeductionPlanner.Requirements(new[] { new SoldItem(10, 2) }, new Dictionary<int, Recipe> { [10] = Coffee() }, Name);

        var movements = StockDeductionPlanner.Deduct(1, DateTime.Now, 7, uses, levels, id => $"NL{id}");

        Assert.All(movements, m => Assert.Equal(StockMovementType.Sale, m.Type));
        Assert.Equal(64, levels[1].Quantity);   // 100 - 36
        Assert.Equal(-36, movements.Single(m => m.IngredientId == 1).Delta);
        Assert.Equal(250, movements.Single(m => m.IngredientId == 1).UnitCost);
    }

    [Fact]
    public void Deduct_fails_when_one_ingredient_is_short()                   // QT10
    {
        var levels = new Dictionary<int, StockLevel> { [1] = new(1, 1, 100, 1), [2] = new(1, 2, 10, 1) };
        var uses = StockDeductionPlanner.Requirements(new[] { new SoldItem(10, 1) }, new Dictionary<int, Recipe> { [10] = Coffee() }, Name);

        var ex = Assert.Throws<InsufficientStockException>(() =>
            StockDeductionPlanner.Deduct(1, DateTime.Now, 1, uses, levels, id => id == 2 ? "Sữa đặc" : "Cà phê"));
        Assert.Contains("Sữa đặc", ex.Message);
    }

    [Fact]
    public void Cancelled_order_records_waste_and_does_not_restock()          // QT14
    {
        var sale = new StockMovement(1, 1, StockMovementType.Sale, 18, -18, 250, DateTime.Now, 5);

        var movements = StockDeductionPlanner.Waste(DateTime.Now, 5, new[] { sale }, "Khách đổi ý");

        var waste = Assert.Single(movements);
        Assert.Equal(StockMovementType.CancelledWaste, waste.Type);
        Assert.Equal(0, waste.Delta);
        Assert.Equal(18, waste.Amount);
        Assert.Equal(250, waste.UnitCost);
    }
}

public class QuantityTextTests
{
    [Theory]
    [InlineData("1500", 1500)]
    [InlineData(" 1,5 ", 1.5)]
    [InlineData("0.125", 0.125)]
    [InlineData("1234,567", 1234.567)]
    public void Clear_numbers_are_accepted(string text, double expected) =>
        Assert.Equal((decimal)expected, QuantityText.Parse(text, "Sữa"));

    [Theory]
    [InlineData("1,500")]        // 1500 hay 1,5?
    [InlineData("28.000")]
    [InlineData("1,234,567")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("")]
    public void Ambiguous_or_invalid_numbers_are_rejected(string text) =>
        Assert.Throws<ValidationException>(() => QuantityText.Parse(text, "Sữa"));
}

public class StockTakeAndServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0);

    private static (InventoryService Service, InMemoryInventory Data) Setup()
    {
        var data = new InMemoryInventory().WithIngredients(new Ingredient(1, "Hạt cà phê", "g", 500), new Ingredient(2, "Sữa đặc", "ml", 600));
        data.Levels[(1, 1)] = new StockLevel(1, 1, 1000, 250);
        data.Levels[(1, 2)] = new StockLevel(1, 2, 300, 58);   // dưới mức tối thiểu 600
        return (new InventoryService(data, () => Now), data);
    }

    private static User Keeper(int branch = 1) => new(3, "thukho", "Thủ kho", "x", Role.StockKeeper, branch);
    private static User Manager() => new(1, "quanly", "Quản lý", "x", Role.Manager, 1);
    private static User Cashier() => new(2, "thungan", "Thu ngân", "x", Role.Cashier, 1);

    [Fact]
    public void Low_stock_is_flagged_below_minimum()                          // QT11
    {
        var (service, _) = Setup();
        var low = service.GetStockOverview(1).Where(r => r.IsLow);
        Assert.Equal("Sữa đặc", Assert.Single(low).Ingredient.Name);
    }

    [Fact]
    public void Difference_without_reason_cannot_be_approved()                // QT13
    {
        var (service, _) = Setup();
        var take = service.StartStockTake(Keeper(), 1);
        service.SetCount(Keeper(), take.Id, 1, 950, null);
        service.SetCount(Keeper(), take.Id, 2, 300, null);

        Assert.Throws<ValidationException>(() => service.ApproveStockTake(Manager(), take.Id));
    }

    [Fact]
    public void Only_manager_can_approve_and_approval_adjusts_stock()         // QT13
    {
        var (service, data) = Setup();
        var take = service.StartStockTake(Keeper(), 1);
        service.SetCount(Keeper(), take.Id, 1, 950, "Rơi vãi");
        service.SetCount(Keeper(), take.Id, 2, 300, null);

        Assert.Throws<PermissionDeniedException>(() => service.ApproveStockTake(Keeper(), take.Id));
        service.ApproveStockTake(Manager(), take.Id);

        Assert.Equal(950, data.Levels[(1, 1)].Quantity);
        var adjustment = Assert.Single(data.Movements);
        Assert.Equal(-50, adjustment.Delta);
        Assert.Equal(StockMovementType.Adjustment, adjustment.Type);
    }

    [Fact]
    public void Keeper_can_only_work_in_own_branch()
    {
        var (service, _) = Setup();
        Assert.Throws<PermissionDeniedException>(() => service.RecordWaste(Keeper(branch: 2), 1, 1, 10, "Hỏng"));
        Assert.Throws<PermissionDeniedException>(() => service.StartStockTake(Cashier(), 1));
    }

    [Fact]
    public void Waste_needs_reason_and_cannot_exceed_stock()
    {
        var (service, data) = Setup();
        Assert.Throws<ValidationException>(() => service.RecordWaste(Keeper(), 1, 1, 10, " "));
        Assert.Throws<InsufficientStockException>(() => service.RecordWaste(Keeper(), 1, 2, 301, "Đổ vỡ"));
        service.RecordWaste(Keeper(), 1, 2, 100, "Đổ vỡ");
        Assert.Equal(200, data.Levels[(1, 2)].Quantity);
    }
}

/// <summary>Báo cáo lãi gộp dùng bản giả của Bán hàng: kiểm tra ghép nối giữa hai phân hệ qua interface.</summary>
public class GrossProfitReportTests
{
    private static readonly DateTime Sep = new(2026, 9, 1);

    private static StockReportService Build(InMemoryInventory data, FakeRevenueSource revenue) =>
        new(data, new InventoryService(data, () => Sep), revenue);

    private static User Manager() => new(1, "quanly", "Quản lý", "x", Role.Manager, 1);

    [Fact]
    public void Gross_profit_is_revenue_minus_cost_of_sold_ingredients()
    {
        var data = new InMemoryInventory().WithIngredients(new Ingredient(1, "Hạt cà phê", "g", 0));
        data.Movements.Add(new StockMovement(1, 1, StockMovementType.Sale, 100, -100, 250, Sep.AddDays(3)));            // giá vốn 25.000
        data.Movements.Add(new StockMovement(1, 1, StockMovementType.CancelledWaste, 20, 0, 250, Sep.AddDays(4)));     // đơn hủy: bỏ khỏi giá vốn 5.000
        var revenue = new FakeRevenueSource();
        revenue.Revenue[Sep] = 100_000;

        var table = Build(data, revenue).GrossProfit(Manager(), 1, Sep, Sep.AddDays(29));

        var row = Assert.Single(table.Rows);
        Assert.Equal(100_000m, row[1]);
        Assert.Equal(20_000m, row[2]);   // 25.000 - 5.000
        Assert.Equal(80_000m, row[3]);
        Assert.Equal(80m, row[4]);
    }

    [Fact]
    public void Month_without_sales_has_zero_margin_instead_of_dividing_by_zero()
    {
        var data = new InMemoryInventory().WithIngredients(new Ingredient(1, "Đường", "g", 0));
        var table = Build(data, new FakeRevenueSource()).GrossProfit(Manager(), 1, Sep, Sep.AddDays(10));
        Assert.Equal(0m, Assert.Single(table.Rows)[4]);
    }

    [Fact]
    public void Consumption_report_separates_norm_from_waste_and_loss()
    {
        var data = new InMemoryInventory().WithIngredients(new Ingredient(1, "Hạt cà phê", "g", 0));
        data.Movements.Add(new StockMovement(1, 1, StockMovementType.Sale, 1000, -1000, 250, Sep.AddDays(1)));
        data.Movements.Add(new StockMovement(1, 1, StockMovementType.CancelledWaste, 50, 0, 250, Sep.AddDays(1)));
        data.Movements.Add(new StockMovement(1, 1, StockMovementType.Waste, 30, -30, 250, Sep.AddDays(2)));
        data.Movements.Add(new StockMovement(1, 1, StockMovementType.Adjustment, 20, -20, 250, Sep.AddDays(3)));

        var table = Build(data, new FakeRevenueSource()).ConsumptionVsNorm(Manager(), 1, Sep, Sep.AddDays(29));

        var row = Assert.Single(table.Rows);
        Assert.Equal(950m, row[2]);    // định mức = bán - đơn hủy
        Assert.Equal(1050m, row[3]);   // thực tế = bán + xuất hủy + thiếu hụt kiểm kê
        Assert.Equal(100m, row[4]);
    }
}

public class ExportTests
{
    private static ReportTable Sample() => new("Báo cáo thử", new[] { "Món", "Doanh thu" },
        new List<object[]> { new object[] { "Cà phê \"đặc biệt\", sữa", 1234567m }, new object[] { "Trà", 89m } });

    [Fact]
    public void Each_job_creates_the_matching_exporter()                      // Factory Method
    {
        Assert.Equal(".csv", new CsvExportJob().FileExtension);
        Assert.Equal(".xlsx", new ExcelExportJob().FileExtension);
    }

    [Fact]
    public void Csv_quotes_commas_and_quotes_and_keeps_vietnamese()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bc_{Guid.NewGuid():N}.csv");
        try
        {
            new CsvExportJob().Run(Sample(), path);
            var text = File.ReadAllText(path);
            Assert.Contains("\"Cà phê \"\"đặc biệt\"\", sữa\"", text);
            Assert.Contains("\"1,234,567\"", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Xlsx_is_a_zip_with_sheet_and_escaped_text()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bc_{Guid.NewGuid():N}.xlsx");
        try
        {
            new ExcelExportJob().Run(Sample(), path);
            using var zip = System.IO.Compression.ZipFile.OpenRead(path);
            using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var xml = reader.ReadToEnd();
            Assert.Contains("Báo cáo thử", xml);
            Assert.Contains("&quot;đặc biệt&quot;", xml);
            Assert.Contains("<v>1234567</v>", xml);
        }
        finally { File.Delete(path); }
    }
}
