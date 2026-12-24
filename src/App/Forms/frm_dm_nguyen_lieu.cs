using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Danh mục nguyên liệu (master) và tồn kho theo chi nhánh của nguyên liệu đang chọn (detail).</summary>
public class frm_dm_nguyen_lieu : Form
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly DataGridView _master = Ui.Grid(("name", "Nguyên liệu", 45, null), ("unit", "ĐVT", 15, null),
        ("min", "Tồn tối thiểu", 25, "#,##0.###"));
    private readonly DataGridView _detail = Ui.Grid(("branch", "Chi nhánh", 40, null), ("qty", "Tồn", 20, "#,##0.###"),
        ("cost", "Giá vốn bình quân (đ)", 25, "#,##0.##"), ("state", "Trạng thái", 15, null));

    public frm_dm_nguyen_lieu(AppServices services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Danh mục nguyên liệu", 980, 640);

        var buttons = Ui.Row(Ui.Button("Thêm nguyên liệu", (_, _) => Save(null), true),
            Ui.Button("Sửa nguyên liệu", (_, _) => EditSelected()));
        Controls.Add(UiX.Stack((buttons, SizeType.AutoSize), (_master, SizeType.Percent),
            (Ui.Label("Tồn kho của nguyên liệu đang chọn", bold: true), SizeType.AutoSize), (_detail, SizeType.Percent)));
        ResumeLayout();

        _master.SelectionChanged += (_, _) => ShowStock();
        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        _master.Fill(_services.Inventory.GetIngredients(), i => new object[] { i.Name, i.Unit, i.MinStock }, i => i.Id);
        ShowStock();
    }

    private void ShowStock()
    {
        _detail.Rows.Clear();
        var ingredient = _master.Selected<Ingredient>();
        if (ingredient == null) return;
        foreach (var branch in _services.MasterData.GetBranches())
        {
            var row = _services.Inventory.GetStockOverview(branch.Id).First(r => r.Ingredient.Id == ingredient.Id);
            _detail.Rows.Add(branch.Name, row.Quantity, row.AvgCost, row.IsLow ? "Sắp hết" : "Đủ");
        }
    }

    private void EditSelected()
    {
        var ingredient = _master.Selected<Ingredient>();
        if (ingredient != null) Save(ingredient);
    }

    /// <param name="existing">Nguyên liệu cần sửa; null nghĩa là thêm mới.</param>
    private void Save(Ingredient existing)
    {
        using var dialog = new IngredientDialog(existing);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() =>
        {
            var target = existing ?? new Ingredient(0, dialog.IngredientName, dialog.Unit, dialog.MinStock);
            target.Update(dialog.IngredientName, dialog.Unit, dialog.MinStock);
            _services.Inventory.SaveIngredient(_user, target);
        });
        Reload();
    }
}
