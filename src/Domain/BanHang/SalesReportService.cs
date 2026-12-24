using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.BanHang;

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
