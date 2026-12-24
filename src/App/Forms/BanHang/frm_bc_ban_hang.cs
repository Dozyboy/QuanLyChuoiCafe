namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Báo cáo phân hệ Bán hàng: BC01 doanh thu, BC02 món bán chạy.</summary>
public class frm_bc_ban_hang : ReportFormBase
{
    public frm_bc_ban_hang(ServiceGraph services, User user)
        : base("Báo cáo bán hàng", services.MasterData.GetBranches(), user, new[]
        {
            new ReportChoice("BC01 Doanh thu theo ngày", true, (b, from, to) => services.SalesReports.DailyRevenue(user, b, from, to)),
            new ReportChoice("BC02 Món bán chạy", true, (b, from, to) => services.SalesReports.TopProducts(user, b, from, to))
        })
    {
    }
}
