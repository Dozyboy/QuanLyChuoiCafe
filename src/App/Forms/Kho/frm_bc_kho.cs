namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Báo cáo phân hệ Kho: BC03 tồn kho, BC04 tiêu hao so định mức, BC05 lãi gộp (chỉ quản lý).</summary>
public class frm_bc_kho : ReportFormBase
{
    public frm_bc_kho(ServiceGraph services, User user)
        : base("Báo cáo kho", services.MasterData.GetBranches(), user, Choices(services, user))
    {
    }

    private static IReadOnlyList<ReportChoice> Choices(ServiceGraph services, User user)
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
