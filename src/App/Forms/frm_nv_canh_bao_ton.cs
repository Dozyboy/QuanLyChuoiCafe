using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Cảnh báo tồn: nguyên liệu dưới mức tối thiểu được tô đỏ và nêu số lượng nên nhập.</summary>
public class frm_nv_canh_bao_ton : Form
{
    private readonly AppServices _services;
    private readonly BranchPicker _branch;
    private readonly CheckBox _onlyLow = new() { Text = "Chỉ hiện nguyên liệu sắp hết", AutoSize = true, Margin = new Padding(12, 8, 4, 4) };
    private readonly Label _summary = Ui.Label("", bold: true);
    private readonly DataGridView _grid = Ui.Grid(("name", "Nguyên liệu", 32, null), ("unit", "ĐVT", 8, null),
        ("qty", "Tồn", 14, "#,##0.###"), ("min", "Tối thiểu", 14, "#,##0.###"), ("buy", "Nên nhập", 14, "#,##0.###"),
        ("state", "Trạng thái", 18, null));

    public frm_nv_canh_bao_ton(AppServices services, User user)
    {
        _services = services;
        SuspendLayout();
        Ui.Prepare(this, "Cảnh báo tồn kho", 980, 640);

        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        var top = Ui.Row(_branch, _onlyLow, Ui.Button("Làm mới", (_, _) => Reload()), _summary);
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_grid, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => Reload();
        _onlyLow.CheckedChanged += (_, _) => Reload();
        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        var all = _services.Inventory.GetStockOverview(_branch.BranchId);
        var low = all.Count(r => r.IsLow);
        _summary.Text = low == 0 ? "Tất cả nguyên liệu đều đủ." : $"{low} nguyên liệu dưới mức tối thiểu.";

        var rows = all.Where(r => !_onlyLow.Checked || r.IsLow).OrderByDescending(r => r.IsLow).ThenBy(r => r.Ingredient.Name);
        _grid.Fill(rows, r => new object[]
        {
            r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.Ingredient.MinStock,
            r.IsLow ? Math.Max(0, r.Ingredient.MinStock * 2 - r.Quantity) : 0m, r.IsLow ? "Cần nhập" : "Đủ"
        }, r => r.Ingredient.Id, (row, r) =>
        {
            if (r.IsLow) row.DefaultCellStyle.BackColor = Color.FromArgb(251, 224, 220);
        });
    }
}
