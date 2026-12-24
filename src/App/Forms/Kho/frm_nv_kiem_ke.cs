namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Kiểm kê một bước: quản lý gõ số đếm và lý do ngay trên lưới rồi bấm ghi. Nên làm khi quán đã đóng cửa.</summary>
public class frm_nv_kiem_ke : Form
{
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly DataGridView _grid = Ui.Grid(("name", "Nguyên liệu", 28, null), ("unit", "ĐVT", 8, null),
        ("book", "Tồn trên sổ", 16, "#,##0"), ("actual", "Số đếm thực tế", 18, "0"), ("reason", "Lý do (bắt buộc nếu lệch)", 30, null));

    public frm_nv_kiem_ke(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Kiểm kê kho", 1040, 680);

        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        var bar = Ui.Row(_branch, Ui.Button("Ghi kiểm kê", (_, _) => Save(), true),
            Ui.Label("Dòng để trống số đếm được bỏ qua."));

        _grid.ReadOnly = false;
        foreach (DataGridViewColumn column in _grid.Columns) column.ReadOnly = column.Name is not ("actual" or "reason");
        _grid.DigitsOnly(_grid.Columns["actual"].Index);
        Controls.Add(UiX.Stack((bar, SizeType.AutoSize), (_grid, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => Reload();
        Load += (_, _) => Reload();
    }

    private void Reload() =>
        _grid.Fill(_services.Inventory.GetStockOverview(_branch.BranchId), r => new object[]
            { r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, null, null });

    private void Save()
    {
        _grid.EndEdit();
        var saved = Ui.Try(() =>
        {
            var counts = new List<StockCount>();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var ingredient = ((StockOverviewRow)row.Tag).Ingredient;
                if (string.IsNullOrWhiteSpace(Convert.ToString(row.Cells["actual"].Value))) continue;
                counts.Add(new StockCount(ingredient.Id, UiX.ReadQuantity(row.Cells["actual"], ingredient.Name),
                    Convert.ToString(row.Cells["reason"].Value)));
            }
            _services.Inventory.RecordStockTake(_user, _branch.BranchId, counts);
        });
        if (!saved) return;   // giữ nguyên số đã gõ để sửa
        Reload();
        Ui.Info("Đã ghi kiểm kê và chỉnh tồn kho.");
    }
}
