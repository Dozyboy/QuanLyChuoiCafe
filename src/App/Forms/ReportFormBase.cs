using QuanLyChuoiCafe.App.Export;
using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Reports;

namespace QuanLyChuoiCafe.App.Forms;

public sealed record ReportChoice(string Name, bool UsesDates, Func<int, DateTime, DateTime, ReportTable> Run)
{
    public override string ToString() => Name;
}

/// <summary>Khung chung của form báo cáo: chọn chi nhánh, báo cáo, kỳ báo cáo; xem trên lưới; xuất Excel, PDF, CSV.</summary>
public abstract class ReportFormBase : Form
{
    private readonly BranchPicker _branch;
    private readonly ComboBox _report;
    private readonly DateTimePicker _from = UiX.Date(DateTime.Today.AddDays(-DateTime.Today.Day + 1));
    private readonly DateTimePicker _to = UiX.Date(DateTime.Today);
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
        EnableHeadersVisualStyles = false, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
    };
    private readonly Label _status = Ui.Label("");
    private ReportTable _current;

    protected ReportFormBase(string title, IReadOnlyList<Branch> branches, User user, IReadOnlyList<ReportChoice> choices)
    {
        SuspendLayout();
        Ui.Prepare(this, title, 1000, 640);
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Ui.Soft;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(181, 148, 120);

        _branch = new BranchPicker(branches, user);
        _report = UiX.Combo(choices, 300);
        _report.SelectedIndexChanged += (_, _) => { _from.Enabled = _to.Enabled = Choice.UsesDates; RunReport(); };

        var bar = Ui.Row(_branch, Ui.Label("Báo cáo"), _report, Ui.Label("Từ"), _from, Ui.Label("Đến"), _to,
            Ui.Button("Xem", (_, _) => RunReport(), true));
        var export = Ui.Row(Ui.Button("Xuất Excel", (_, _) => Export(ExportFormat.Excel)),
            Ui.Button("Xuất PDF", (_, _) => Export(ExportFormat.Pdf)),
            Ui.Button("Xuất CSV", (_, _) => Export(ExportFormat.Csv)), _status);
        Controls.Add(UiX.Stack((bar, SizeType.AutoSize), (_grid, SizeType.Percent), (export, SizeType.AutoSize)));
        ResumeLayout();

        _branch.Changed += (_, _) => RunReport();
        Load += (_, _) => { _from.Enabled = _to.Enabled = Choice.UsesDates; RunReport(); };
    }

    private ReportChoice Choice => (ReportChoice)_report.SelectedItem;

    private void RunReport()
    {
        if (_report.SelectedItem == null) return;
        if (_to.Value.Date < _from.Value.Date) { _status.Text = "Ngày kết thúc phải sau ngày bắt đầu."; return; }

        ReportTable table = null;
        if (!Ui.Try(() => table = Choice.Run(_branch.BranchId, _from.Value, _to.Value))) return;

        _current = table;
        _grid.Columns.Clear();
        _grid.Rows.Clear();
        foreach (var column in table.Columns) _grid.Columns.Add(column, column);
        // Cột số căn phải, cột chữ căn trái (xét theo giá trị của dòng đầu tiên).
        for (var i = 0; i < table.Columns.Count; i++)
            if (table.Rows.Count > 0 && table.Rows[0][i] is int or long or decimal or double)
                _grid.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        foreach (var row in table.Rows) _grid.Rows.Add(row.Select(ReportTable.Format).ToArray());
        _status.Text = $"{table.Rows.Count} dòng";
    }

    private void Export(ExportFormat format)
    {
        if (_current == null) return;
        var job = ExportJobs.For(format);
        using var dialog = new SaveFileDialog
        {
            FileName = new string(_current.Title.Take(30).Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Trim().Replace(' ', '_'),
            DefaultExt = job.FileExtension.TrimStart('.'),
            Filter = $"{format} (*{job.FileExtension})|*{job.FileExtension}"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (Ui.Try(() => job.Run(_current, dialog.FileName)))
            _status.Text = "Đã xuất: " + dialog.FileName;
    }

    /// <summary>Đặt kỳ báo cáo (dùng khi chụp ảnh giao diện).</summary>
    internal void SetRange(DateTime from, DateTime to)
    {
        _from.Value = from;
        _to.Value = to;
    }

    /// <summary>Chọn báo cáo và chạy luôn (dùng khi chụp ảnh giao diện).</summary>
    internal void Open(int index)
    {
        _report.SelectedIndex = index;
        RunReport();
    }
}
