using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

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

    public ReportTable StockAndAlerts(User user, int branchId)
    {
        user.DemandStock(branchId);
        var rows = _inventory.GetStockOverview(branchId)
            .OrderByDescending(r => r.IsLow).ThenBy(r => r.Ingredient.Name)
            .Select(r => new object[]
            {
                r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.Ingredient.MinStock, r.SuggestedPurchase,
                r.IsLow ? "Cần nhập" : "Đủ"
            }).ToList();
        return new ReportTable("BC03 Tồn kho và cảnh báo", new[] { "Nguyên liệu", "ĐVT", "Tồn", "Mức tối thiểu", "Cần nhập", "Trạng thái" }, rows);
    }

    /// <summary>BC04. Định mức = lượng bán theo công thức. Thực tế = định mức + xuất hủy + thiếu hụt khi kiểm kê.</summary>
    public ReportTable ConsumptionVsNorm(User user, int branchId, DateTime from, DateTime to)
    {
        user.DemandStock(branchId);
        using var uow = _factory.Begin();
        var movements = uow.Stock.GetMovements(branchId, from.Date, to.Date.AddDays(1));

        var rows = new List<object[]>();
        foreach (var ingredient in uow.Ingredients.GetAll())
        {
            var own = movements.Where(m => m.IngredientId == ingredient.Id).ToList();
            var norm = -own.Where(m => m.Type == StockMovementType.Sale).Sum(m => m.Delta);
            var waste = -own.Where(m => m.Type == StockMovementType.Waste).Sum(m => m.Delta);
            var loss = -own.Where(m => m.Type == StockMovementType.Adjustment && m.Delta < 0).Sum(m => m.Delta);

            var difference = waste + loss;
            if (norm == 0 && difference == 0) continue;
            rows.Add(new object[] { ingredient.Name, ingredient.Unit, norm, norm + difference, difference,
                norm == 0 ? 0m : Math.Round(difference * 100m / norm, 1) });
        }
        return new ReportTable($"BC04 Tiêu hao thực tế so định mức {from:dd/MM/yyyy} - {to:dd/MM/yyyy}",
            new[] { "Nguyên liệu", "ĐVT", "Định mức", "Thực tế", "Chênh lệch", "Lệch (%)" }, rows);
    }

    /// <summary>
    /// BC05, báo cáo liên phân hệ: doanh thu lấy từ Bán hàng, giá vốn lấy từ nhật ký kho. Tính từ ngày đầu tháng của kỳ chọn.
    /// Đơn hủy không có doanh thu nhưng nguyên liệu đã pha vẫn nằm trong giá vốn (QT13).
    /// </summary>
    public ReportTable GrossProfit(User user, int branchId, DateTime from, DateTime to)
    {
        user.Demand(Permission.ManageCatalog);
        var start = new DateTime(from.Year, from.Month, 1);
        var end = to.Date.AddDays(1);
        var revenue = _revenue.GetMonthlyRevenue(branchId, start, end);
        using var uow = _factory.Begin();
        var sales = uow.Stock.GetMovements(branchId, start, end).Where(m => m.Type == StockMovementType.Sale).ToList();

        var rows = new List<object[]>();
        for (var month = start; month < end; month = month.AddMonths(1))
        {
            var income = revenue.GetValueOrDefault(month);
            var cost = sales.Where(m => m.CreatedAt >= month && m.CreatedAt < month.AddMonths(1)).Sum(m => -m.Delta * m.UnitCost);
            var profit = income - cost;
            rows.Add(new object[] { $"{month:MM/yyyy}", income, Math.Round(cost), Math.Round(profit),
                income == 0 ? 0m : Math.Round(profit * 100 / income, 1) });
        }
        return new ReportTable($"BC05 Lãi gộp {start:dd/MM/yyyy} - {to:dd/MM/yyyy}",
            new[] { "Tháng", "Doanh thu", "Giá vốn", "Lãi gộp", "Tỷ suất (%)" }, rows);
    }
}
