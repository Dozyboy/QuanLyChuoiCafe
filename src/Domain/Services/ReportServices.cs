using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Repositories;
using QuanLyChuoiCafe.Domain.Reports;

namespace QuanLyChuoiCafe.Domain.Services;

/// <summary>Báo cáo của phân hệ Bán hàng: BC01 doanh thu, BC02 món bán chạy.</summary>
public class SalesReportService
{
    private readonly ISalesReportSource _source;

    public SalesReportService(ISalesReportSource source) => _source = source;

    public ReportTable DailyRevenue(User user, int branchId, DateTime from, DateTime to)
    {
        user.Demand(Permission.ManageCatalog);
        var rows = _source.GetDailyRevenue(branchId, from.Date, to.Date.AddDays(1));
        var data = rows.Select(r => new object[] { r.Date, r.Orders, r.Gross, r.Discount, r.Revenue, r.Cash, r.Transfer }).ToList();
        data.Add(new object[] { "Cộng", rows.Sum(r => r.Orders), rows.Sum(r => r.Gross), rows.Sum(r => r.Discount),
            rows.Sum(r => r.Revenue), rows.Sum(r => r.Cash), rows.Sum(r => r.Transfer) });
        return new ReportTable($"BC01 Doanh thu {from:dd/MM/yyyy} - {to:dd/MM/yyyy}",
            new[] { "Ngày", "Số hóa đơn", "Tiền hàng", "Giảm giá", "Doanh thu", "Tiền mặt", "Chuyển khoản" }, data);
    }

    public ReportTable TopProducts(User user, int branchId, DateTime from, DateTime to, int top = 10)
    {
        user.Demand(Permission.ManageCatalog);
        // Tỷ trọng tính trên doanh thu của mọi món, không chỉ các món lọt vào bảng.
        var rows = _source.GetTopProducts(branchId, from.Date, to.Date.AddDays(1));
        var total = rows.Sum(r => r.Revenue);
        var data = rows.Take(top).Select((r, i) => new object[]
        {
            i + 1, r.ProductName, r.Quantity, r.Revenue, total == 0 ? 0m : Math.Round(r.Revenue * 100 / total, 1)
        }).ToList();
        return new ReportTable($"BC02 Món bán chạy {from:dd/MM/yyyy} - {to:dd/MM/yyyy}",
            new[] { "Hạng", "Món", "Số ly", "Doanh thu", "Tỷ trọng (%)" }, data);
    }
}

/// <summary>Báo cáo của phân hệ Kho: BC03 tồn kho, BC04 tiêu hao so định mức, BC05 lãi gộp.</summary>
public class StockReportService
{
    private readonly IInventoryUnitOfWorkFactory _factory;
    private readonly InventoryService _inventory;
    private readonly IRevenueSource _revenue;

    public StockReportService(IInventoryUnitOfWorkFactory factory, InventoryService inventory, IRevenueSource revenue)
    {
        _factory = factory;
        _inventory = inventory;
        _revenue = revenue;
    }

    /// <summary>BC03: cần nhập = 2 lần mức tối thiểu trừ tồn hiện có.</summary>
    public ReportTable StockAndAlerts(User user, int branchId)
    {
        user.DemandStock(branchId);
        var rows = _inventory.GetStockOverview(branchId)
            .OrderByDescending(r => r.IsLow).ThenBy(r => r.Ingredient.Name)
            .Select(r => new object[]
            {
                r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.Ingredient.MinStock,
                r.IsLow ? Math.Max(0, r.Ingredient.MinStock * 2 - r.Quantity) : 0m, r.IsLow ? "Cần nhập" : "Đủ"
            }).ToList();
        return new ReportTable("BC03 Tồn kho và cảnh báo", new[] { "Nguyên liệu", "ĐVT", "Tồn", "Mức tối thiểu", "Cần nhập", "Trạng thái" }, rows);
    }

    /// <summary>
    /// BC04. Định mức = lượng bán theo công thức trừ phần của đơn bị hủy.
    /// Thực tế = bán + xuất hủy + thiếu hụt kiểm kê. Chênh lệch chính là hao hụt.
    /// </summary>
    public ReportTable ConsumptionVsNorm(User user, int branchId, DateTime from, DateTime to)
    {
        user.DemandStock(branchId);
        using var uow = _factory.Begin();
        var movements = uow.Stock.GetMovements(branchId, from.Date, to.Date.AddDays(1));
        var ingredients = uow.Ingredients.GetAll();

        var rows = new List<object[]>();
        foreach (var ingredient in ingredients)
        {
            var own = movements.Where(m => m.IngredientId == ingredient.Id).ToList();
            decimal Sum(Func<StockMovement, bool> filter, Func<StockMovement, decimal> value) => own.Where(filter).Sum(value);

            var sale = Sum(m => m.Type == StockMovementType.Sale, m => m.Amount);
            var cancelled = Sum(m => m.Type == StockMovementType.CancelledWaste, m => m.Amount);
            var waste = Sum(m => m.Type == StockMovementType.Waste, m => m.Amount);
            var loss = Sum(m => m.Type == StockMovementType.Adjustment && m.Delta < 0, m => -m.Delta);

            var norm = sale - cancelled;
            var actual = sale + waste + loss;
            if (norm == 0 && actual == 0) continue;
            var difference = actual - norm;
            rows.Add(new object[] { ingredient.Name, ingredient.Unit, norm, actual, difference,
                norm == 0 ? 0m : Math.Round(difference * 100 / norm, 1) });
        }
        return new ReportTable($"BC04 Tiêu hao thực tế so định mức {from:dd/MM/yyyy} - {to:dd/MM/yyyy}",
            new[] { "Nguyên liệu", "ĐVT", "Định mức", "Thực tế", "Chênh lệch", "Lệch (%)" }, rows);
    }

    /// <summary>BC05, báo cáo liên phân hệ: doanh thu lấy từ Bán hàng, giá vốn lấy từ nhật ký kho. Tính từ ngày đầu tháng của kỳ chọn.</summary>
    public ReportTable GrossProfit(User user, int branchId, DateTime from, DateTime to)
    {
        user.Demand(Permission.ManageCatalog);
        var start = new DateTime(from.Year, from.Month, 1);
        var end = to.Date.AddDays(1);
        var revenue = _revenue.GetMonthlyRevenue(branchId, start, end);

        List<StockMovement> movements;
        using (var uow = _factory.Begin()) movements = uow.Stock.GetMovements(branchId, start, end).ToList();

        decimal Cost(DateTime month, StockMovementType type) => movements
            .Where(m => m.Type == type && m.CreatedAt.Year == month.Year && m.CreatedAt.Month == month.Month)
            .Sum(m => m.Amount * m.UnitCost);

        var rows = new List<object[]>();
        for (var month = start; month < end; month = month.AddMonths(1))
        {
            revenue.TryGetValue(month, out var income);
            var cogs = Cost(month, StockMovementType.Sale) - Cost(month, StockMovementType.CancelledWaste);
            var profit = income - cogs;
            rows.Add(new object[] { $"{month:MM/yyyy}", income, Math.Round(cogs), Math.Round(profit),
                income == 0 ? 0m : Math.Round(profit * 100 / income, 1) });
        }
        return new ReportTable($"BC05 Lãi gộp {start:dd/MM/yyyy} - {to:dd/MM/yyyy}",
            new[] { "Tháng", "Doanh thu", "Giá vốn", "Lãi gộp", "Tỷ suất (%)" }, rows);
    }
}
