using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Công thức định lượng: danh sách món - size (master) và nguyên liệu của công thức đang chọn (detail).</summary>
public class frm_dm_cong_thuc : Form
{
    private sealed record SizeRow(Product Product, ProductSize Size, int Lines);

    private readonly AppServices _services;
    private readonly User _user;
    private Dictionary<int, Ingredient> _ingredients = new();
    private readonly TextBox _keyword = new() { Width = 220, PlaceholderText = "Tìm tên món" };
    private readonly DataGridView _master = Ui.Grid(("product", "Món", 40, null), ("size", "Size", 12, null),
        ("lines", "Số nguyên liệu", 20, "0"), ("state", "Công thức", 28, null));
    private readonly DataGridView _detail = Ui.Grid(("ingredient", "Nguyên liệu", 55, null), ("unit", "ĐVT", 15, null),
        ("qty", "Định lượng", 30, "#,##0.###"));

    public frm_dm_cong_thuc(AppServices services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Công thức định lượng", 980, 640);

        var edit = Ui.Button("Sửa công thức", (_, _) => Edit(), true);
        edit.Enabled = user.Role.Allows(Permission.ManageCatalog);
        var top = Ui.Row(_keyword, edit, Ui.Label("Chỉ quản lý được sửa công thức."));
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent),
            (Ui.Label("Nguyên liệu của công thức đang chọn", bold: true), SizeType.AutoSize), (_detail, SizeType.Percent)));
        ResumeLayout();

        _keyword.TextChanged += (_, _) => Reload();
        _master.SelectionChanged += (_, _) => ShowRecipe();
        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        _ingredients = _services.Inventory.GetIngredients().ToDictionary(i => i.Id);
        var counts = _services.Inventory.GetRecipeLineCounts();
        var rows = _services.Products.Search(null, _keyword.Text, false)
            .SelectMany(p => p.Sizes.Select(s => new SizeRow(p, s, counts.GetValueOrDefault(s.Id)))).ToList();
        _master.Fill(rows, r => new object[] { r.Product.Name, r.Size.Name, r.Lines, r.Lines > 0 ? "Đã có" : "Chưa có (không bán được)" },
            r => r.Size.Id, (row, r) =>
            {
                if (r.Lines == 0) row.DefaultCellStyle.BackColor = Color.FromArgb(251, 224, 220);
            });
        ShowRecipe();
    }

    private void ShowRecipe()
    {
        var row = _master.Selected<SizeRow>();
        var lines = row == null ? null : _services.Inventory.GetRecipe(row.Size.Id)?.Lines;
        _detail.Fill(lines ?? Array.Empty<RecipeLine>(), l => new object[]
        {
            _ingredients[l.IngredientId].Name, _ingredients[l.IngredientId].Unit, l.Quantity
        }, l => l.IngredientId);
    }

    private void Edit()
    {
        var row = _master.Selected<SizeRow>();
        if (row == null) return;
        var current = _services.Inventory.GetRecipe(row.Size.Id);
        using var dialog = new RecipeDialog($"Công thức: {row.Product.Name} ({row.Size.Name})",
            _ingredients.Values.OrderBy(i => i.Name).ToList(), current);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.Inventory.SaveRecipe(_user, new Recipe(row.Size.Id, dialog.GetLines())));
        Reload();
    }
}
