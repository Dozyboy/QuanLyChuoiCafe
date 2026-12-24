using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Xuất hủy nguyên liệu và chuyển kho giữa các chi nhánh; lưới dưới cùng hiện tồn kho sau mỗi thao tác.</summary>
public class frm_nv_xuat_huy_chuyen : Form
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly IReadOnlyList<Branch> _branches;
    private readonly ComboBox _wasteIngredient;
    private readonly NumericUpDown _wasteQty = UiX.Number(100_000_000, 3, 10);
    private readonly TextBox _reason = new() { Width = 260, MaxLength = 200 };
    private readonly ComboBox _moveIngredient;
    private readonly NumericUpDown _moveQty = UiX.Number(100_000_000, 3, 10);
    private readonly ComboBox _target = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, DisplayMember = nameof(Branch.Name) };
    private readonly DataGridView _stock = Ui.Grid(("name", "Nguyên liệu", 45, null), ("unit", "ĐVT", 12, null),
        ("qty", "Tồn", 20, "#,##0.###"), ("state", "Trạng thái", 23, null));

    public frm_nv_xuat_huy_chuyen(AppServices services, User user)
    {
        _services = services;
        _user = user;
        _branches = services.MasterData.GetBranches();
        SuspendLayout();
        Ui.Prepare(this, "Xuất hủy và chuyển kho", 1000, 660);

        var ingredients = services.Inventory.GetIngredients().OrderBy(i => i.Name).ToList();
        _wasteIngredient = UiX.Combo(ingredients);
        _moveIngredient = UiX.Combo(ingredients);
        _branch = new BranchPicker(_branches, user);

        var wastePage = new TabPage("Xuất hủy") { BackColor = Ui.Background };
        wastePage.Controls.Add(Ui.Row(Ui.Label("Nguyên liệu"), _wasteIngredient, Ui.Label("Số lượng"), _wasteQty,
            Ui.Label("Lý do"), _reason, Ui.Button("Ghi nhận xuất hủy", (_, _) => Waste(), true)));
        var movePage = new TabPage("Chuyển kho") { BackColor = Ui.Background };
        movePage.Controls.Add(Ui.Row(Ui.Label("Nguyên liệu"), _moveIngredient, Ui.Label("Số lượng"), _moveQty,
            Ui.Label("Chuyển tới"), _target, Ui.Button("Chuyển kho", (_, _) => Transfer(), true)));
        var tabs = new TabControl { Height = 110 };
        tabs.TabPages.Add(wastePage);
        tabs.TabPages.Add(movePage);

        Controls.Add(UiX.Stack((_branch, SizeType.AutoSize), (tabs, SizeType.AutoSize),
            (Ui.Label("Tồn kho hiện tại của chi nhánh", bold: true), SizeType.AutoSize), (_stock, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => { FillTargets(); Reload(); };
        Load += (_, _) => { FillTargets(); Reload(); };
    }

    private void FillTargets()
    {
        _target.Items.Clear();
        foreach (var branch in _branches.Where(b => b.Id != _branch.BranchId)) _target.Items.Add(branch);
        if (_target.Items.Count > 0) _target.SelectedIndex = 0;
    }

    private void Reload() =>
        _stock.Fill(_services.Inventory.GetStockOverview(_branch.BranchId), r => new object[]
            { r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.IsLow ? "Sắp hết" : "Đủ" }, r => r.Ingredient.Id,
            (row, r) => { if (r.IsLow) row.DefaultCellStyle.BackColor = Color.FromArgb(251, 224, 220); });

    private void Waste()
    {
        var ingredient = (Ingredient)_wasteIngredient.SelectedItem;
        if (Ui.Try(() => _services.Inventory.RecordWaste(_user, _branch.BranchId, ingredient.Id, _wasteQty.Value, _reason.Text)))
        {
            _wasteQty.Value = 0;
            _reason.Clear();
        }
        Reload();
    }

    private void Transfer()
    {
        if (_target.SelectedItem is not Branch target) return;
        var ingredient = (Ingredient)_moveIngredient.SelectedItem;
        if (Ui.Try(() => _services.Inventory.Transfer(_user, _branch.BranchId, target.Id, ingredient.Id, _moveQty.Value)))
            _moveQty.Value = 0;
        Reload();
    }
}
