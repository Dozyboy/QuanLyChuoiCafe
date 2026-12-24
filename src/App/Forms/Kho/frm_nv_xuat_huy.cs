namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Xuất hủy nguyên liệu hỏng, hết hạn; lưới bên dưới hiện tồn kho sau mỗi thao tác.</summary>
public class frm_nv_xuat_huy : Form
{
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly ComboBox _ingredient;
    private readonly NumericUpDown _quantity = UiX.Number(100_000_000, 0, 10);
    private readonly TextBox _reason = new() { Width = 260, MaxLength = 200 };
    private readonly DataGridView _stock = Ui.Grid(("name", "Nguyên liệu", 45, null), ("unit", "ĐVT", 12, null),
        ("qty", "Tồn", 20, "#,##0"), ("state", "Trạng thái", 23, null));

    public frm_nv_xuat_huy(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Xuất hủy", 1000, 660);

        _ingredient = UiX.Combo(services.Inventory.GetIngredients());
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        var input = Ui.Row(Ui.Label("Nguyên liệu"), _ingredient, Ui.Label("Số lượng"), _quantity, Ui.Label("Lý do"), _reason,
            Ui.Button("Ghi nhận xuất hủy", (_, _) => Waste(), true));
        Controls.Add(UiX.Stack((_branch, SizeType.AutoSize), (input, SizeType.AutoSize),
            (Ui.Label("Tồn kho hiện tại của chi nhánh", bold: true), SizeType.AutoSize), (_stock, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => Reload();
        Load += (_, _) => Reload();
    }

    private void Reload() =>
        _stock.Fill(_services.Inventory.GetStockOverview(_branch.BranchId), r => new object[]
            { r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.IsLow ? "Sắp hết" : "Đủ" }, r => r.Ingredient.Id,
            (row, r) => { if (r.IsLow) row.DefaultCellStyle.BackColor = Color.FromArgb(251, 224, 220); });

    private void Waste()
    {
        var ingredient = (Ingredient)_ingredient.SelectedItem;
        if (Ui.Try(() => _services.Inventory.RecordWaste(_user, _branch.BranchId, ingredient.Id, (int)_quantity.Value, _reason.Text)))
        {
            _quantity.Value = 0;
            _reason.Clear();
        }
        Reload();
    }
}
