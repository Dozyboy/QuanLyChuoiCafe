using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Danh mục nhà cung cấp (master) và bảng giá nhập từng nguyên liệu của nhà cung cấp đang chọn (detail).</summary>
public class frm_dm_nha_cung_cap : Form
{
    private readonly AppServices _services;
    private readonly User _user;
    private Dictionary<int, Ingredient> _ingredients = new();
    private readonly DataGridView _master = Ui.Grid(("name", "Nhà cung cấp", 40, null), ("phone", "Điện thoại", 20, null),
        ("address", "Địa chỉ", 40, null));
    private readonly DataGridView _detail = Ui.Grid(("ingredient", "Nguyên liệu", 50, null), ("unit", "ĐVT", 15, null),
        ("price", "Giá nhập / đơn vị (đ)", 35, "#,##0.##"));

    public frm_dm_nha_cung_cap(AppServices services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Danh mục nhà cung cấp", 980, 640);

        var top = Ui.Row(Ui.Button("Thêm nhà cung cấp", (_, _) => SaveSupplier(null), true),
            Ui.Button("Sửa nhà cung cấp", (_, _) => EditSupplier()));
        var bottom = Ui.Row(Ui.Label("Giá nhập của nhà cung cấp đang chọn", bold: true),
            Ui.Button("Thêm giá", (_, _) => SavePrice(null), true),
            Ui.Button("Sửa giá", (_, _) => SavePrice(_detail.Selected<SupplierIngredient>())),
            Ui.Button("Bỏ nguyên liệu", (_, _) => RemovePrice()));
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent), (bottom, SizeType.AutoSize),
            (_detail, SizeType.Percent)));
        ResumeLayout();

        _master.SelectionChanged += (_, _) => ShowPrices();
        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        _ingredients = _services.Inventory.GetIngredients().ToDictionary(i => i.Id);
        _master.Fill(_services.Inventory.GetSuppliers(), s => new object[] { s.Name, s.Phone, s.Address }, s => s.Id);
        ShowPrices();
    }

    private void ShowPrices()
    {
        var supplier = _master.Selected<Supplier>();
        var prices = supplier == null ? Array.Empty<SupplierIngredient>() : _services.Inventory.GetSupplierPrices(supplier.Id);
        _detail.Fill(prices, p => new object[] { _ingredients[p.IngredientId].Name, _ingredients[p.IngredientId].Unit, p.Price },
            p => p.IngredientId);
    }

    private void EditSupplier()
    {
        var supplier = _master.Selected<Supplier>();
        if (supplier != null) SaveSupplier(supplier);
    }

    private void SaveSupplier(Supplier existing)
    {
        using var dialog = new SupplierDialog(existing);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() =>
        {
            var target = existing ?? new Supplier(0, dialog.SupplierName, dialog.Phone, dialog.Address);
            target.Update(dialog.SupplierName, dialog.Phone, dialog.Address);
            _services.Inventory.SaveSupplier(_user, target);
        });
        Reload();
    }

    private void SavePrice(SupplierIngredient existing)
    {
        var supplier = _master.Selected<Supplier>();
        if (supplier == null) return;
        using var dialog = new SupplierPriceDialog(_ingredients.Values.OrderBy(i => i.Name).ToList(), existing);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.Inventory.SetSupplierPrice(_user, supplier.Id, dialog.IngredientId, dialog.Price));
        ShowPrices();
    }

    private void RemovePrice()
    {
        var supplier = _master.Selected<Supplier>();
        var price = _detail.Selected<SupplierIngredient>();
        if (supplier == null || price == null || !UiX.Confirm("Bỏ nguyên liệu này khỏi nhà cung cấp?")) return;
        Ui.Try(() => _services.Inventory.RemoveSupplierPrice(_user, supplier.Id, price.IngredientId));
        ShowPrices();
    }
}
