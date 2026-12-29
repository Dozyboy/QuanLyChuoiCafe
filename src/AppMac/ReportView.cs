using Avalonia.Platform.Storage;

namespace QuanLyChuoiCafe.AppMac;

public sealed record ReportChoice(string Name, bool UsesDates, Func<int, DateTime, DateTime, ReportTable> Run)
{
    public override string ToString() => Name;
}

/// <summary>Chọn chi nhánh, báo cáo, kỳ báo cáo; xem trên lưới; xuất Excel.</summary>
public class ReportView : UserControl
{
    private readonly BranchPicker _branch;
    private readonly ComboBox _report;
    private readonly CalendarDatePicker _from = Ui.Date(DateTime.Today.AddDays(-DateTime.Today.Day + 1));
    private readonly CalendarDatePicker _to = Ui.Date(DateTime.Today);
    private readonly DataGrid _grid = Ui.Table();
    private readonly TextBlock _status = Ui.Label("");
    private ReportTable _current;

    private ReportView(ServiceGraph services, User user, IReadOnlyList<ReportChoice> choices)
    {
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        _report = Ui.Combo(choices, 300);
        Content = Ui.Stack(
            Ui.Row(_branch, Ui.Label("Báo cáo"), _report, Ui.Label("Từ"), _from, Ui.Label("Đến"), _to, Ui.Button("Xem", RunReport, true)),
            _grid, Ui.Row(Ui.Button("Xuất Excel", ExportExcel), _status));
        _report.SelectionChanged += async (_, _) => await this.Try(RunReport);
        _branch.Changed += async () => await this.Try(RunReport);
        Loaded += async (_, _) => await this.Try(RunReport);
    }

    public static ReportView ForSales(ServiceGraph services, User user) => new(services, user, new ReportChoice[]
    {
        new("BC01 Doanh thu theo ngày", true, (b, from, to) => services.SalesReports.DailyRevenue(user, b, from, to)),
        new("BC02 Món bán chạy", true, (b, from, to) => services.SalesReports.TopProducts(user, b, from, to))
    });

    public static ReportView ForStock(ServiceGraph services, User user)
    {
        var choices = new List<ReportChoice>
        {
            new("BC03 Tồn kho và cảnh báo", false, (b, _, _) => services.StockReports.StockAndAlerts(user, b)),
            new("BC04 Tiêu hao thực tế so định mức", true, (b, from, to) => services.StockReports.ConsumptionVsNorm(user, b, from, to))
        };
        if (user.Role.Allows(Permission.ManageCatalog))
            choices.Add(new("BC05 Lãi gộp (liên phân hệ)", true, (b, from, to) => services.StockReports.GrossProfit(user, b, from, to)));
        return new ReportView(services, user, choices);
    }

    private async Task RunReport()
    {
        var choice = (ReportChoice)_report.SelectedItem;
        _from.IsEnabled = _to.IsEnabled = choice.UsesDates;
        var from = _from.SelectedDate ?? DateTime.Today;
        var to = _to.SelectedDate ?? DateTime.Today;
        if (to < from) { _status.Text = "Ngày kết thúc phải sau ngày bắt đầu."; return; }

        ReportTable table = null;
        if (!await this.Try(() => table = choice.Run(_branch.BranchId, from, to))) return;

        _current = table;
        // Cột số căn phải, cột chữ căn trái (xét theo giá trị của dòng đầu tiên).
        _grid.SetColumns(table.Columns.Select((name, i) =>
            new Col(name, 1, Number: table.Rows.Count > 0 && table.Rows[0][i] is int or long or decimal or double)).ToArray());
        _grid.Fill(table.Rows, row => row);
        _status.Text = $"{table.Rows.Count} dòng";
    }

    private async Task ExportExcel()
    {
        if (_current == null) return;
        var job = new ExcelExportJob();
        var file = await TopLevel.GetTopLevel(this).StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = _current.Title[..4],
            DefaultExtension = job.FileExtension.TrimStart('.'),
            FileTypeChoices = new[] { new FilePickerFileType("Excel") { Patterns = new[] { "*" + job.FileExtension } } }
        });
        var path = file?.TryGetLocalPath();
        if (path != null && await this.Try(() => job.Run(_current, path))) _status.Text = "Đã xuất: " + path;
    }
}
