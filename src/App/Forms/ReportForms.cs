using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Báo cáo phân hệ Bán hàng: BC01 doanh thu, BC02 món bán chạy.</summary>
public class frm_bc_ban_hang : ReportFormBase
{
    public frm_bc_ban_hang(AppServices services, User user)
        : base("Báo cáo bán hàng", services.MasterData.GetBranches(), user, new[]
        {
            new ReportChoice("BC01 Doanh thu theo ngày", true, (b, from, to) => services.SalesReports.DailyRevenue(user, b, from, to)),
            new ReportChoice("BC02 Món bán chạy", true, (b, from, to) => services.SalesReports.TopProducts(user, b, from, to))
        })
    {
    }
}

/// <summary>Báo cáo phân hệ Kho: BC03 tồn kho, BC04 tiêu hao so định mức, BC05 lãi gộp (chỉ quản lý).</summary>
public class frm_bc_kho : ReportFormBase
{
    public frm_bc_kho(AppServices services, User user)
        : base("Báo cáo kho", services.MasterData.GetBranches(), user, Choices(services, user))
    {
    }

    private static IReadOnlyList<ReportChoice> Choices(AppServices services, User user)
    {
        var choices = new List<ReportChoice>
        {
            new("BC03 Tồn kho và cảnh báo", false, (b, _, _) => services.StockReports.StockAndAlerts(user, b)),
            new("BC04 Tiêu hao thực tế so định mức", true, (b, from, to) => services.StockReports.ConsumptionVsNorm(user, b, from, to))
        };
        if (user.Role.Allows(Permission.ManageCatalog))
            choices.Add(new("BC05 Lãi gộp (liên phân hệ)", true, (b, from, to) => services.StockReports.GrossProfit(user, b, from, to)));
        return choices;
    }
}
