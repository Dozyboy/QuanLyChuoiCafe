namespace QuanLyChuoiCafe.App.Forms;

// Các hộp thoại nhập chi tiết của phân hệ Kho.

public class IngredientDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 80 };
    private readonly ComboBox _unit = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly NumericUpDown _min = UiX.Number(10_000_000, 0, 10);

    public IngredientDialog(Ingredient ingredient)
    {
        SuspendLayout();
        _unit.Items.AddRange(new object[] { "g", "ml", "cái" });
        _name.Text = ingredient?.Name ?? "";
        _unit.Text = ingredient?.Unit ?? "g";
        _min.Value = ingredient?.MinStock ?? 0;
        Build(ingredient == null ? "Thêm nguyên liệu" : "Sửa nguyên liệu",
            ("Tên", _name), ("Đơn vị tính", _unit), ("Tồn tối thiểu", _min));
        ResumeLayout();
    }

    public string IngredientName => _name.Text;
    public string Unit => _unit.Text;
    public int MinStock => (int)_min.Value;
}

public class SupplierDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 100 };
    private readonly TextBox _phone = new() { MaxLength = 11 };
    private readonly TextBox _address = new() { MaxLength = 200 };

    public SupplierDialog()
    {
        SuspendLayout();
        Build("Thêm nhà cung cấp", ("Tên", _name), ("Điện thoại", _phone), ("Địa chỉ", _address));
        ResumeLayout();
    }

    public string SupplierName => _name.Text;
    public string Phone => _phone.Text;
    public string Address => _address.Text;
}

public class NewReceiptDialog : DetailDialog
{
    private readonly ComboBox _supplier;

    public NewReceiptDialog(IReadOnlyList<Supplier> suppliers)
    {
        SuspendLayout();
        _supplier = UiX.Combo(suppliers);
        Build("Phiếu nhập mới", ("Nhà cung cấp", _supplier));
        ResumeLayout();
    }

    public int SupplierId => ((Supplier)_supplier.SelectedItem).Id;
}

public class ReceiptLineDialog : DetailDialog
{
    private readonly ComboBox _ingredient;
    private readonly NumericUpDown _quantity = UiX.Number(100_000_000, 0, 100);
    private readonly NumericUpDown _price = UiX.Number(100_000_000, 1, 10);

    public ReceiptLineDialog(IReadOnlyList<Ingredient> ingredients)
    {
        SuspendLayout();
        _ingredient = UiX.Combo(ingredients);
        Build("Thêm dòng vào phiếu nhập", ("Nguyên liệu", _ingredient), ("Số lượng", _quantity), ("Đơn giá (đ)", _price));
        ResumeLayout();
    }

    public int IngredientId => ((Ingredient)_ingredient.SelectedItem).Id;
    public int Quantity => (int)_quantity.Value;
    public decimal Price => _price.Value;
}

/// <summary>Sửa công thức: tích chọn nguyên liệu dùng và nhập định lượng.</summary>
public class RecipeDialog : Form
{
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, BackgroundColor = Color.White,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EnableHeadersVisualStyles = false
    };
    private readonly IReadOnlyList<Ingredient> _ingredients;

    public RecipeDialog(string title, IReadOnlyList<Ingredient> ingredients, Recipe current)
    {
        _ingredients = ingredients;
        SuspendLayout();
        Ui.Prepare(this, title, 620, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;

        _grid.ColumnHeadersDefaultCellStyle.BackColor = Ui.Soft;
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Dùng", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nguyên liệu", ReadOnly = true, FillWeight = 50 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ĐVT", ReadOnly = true, FillWeight = 14 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Định lượng", FillWeight = 24 });
        _grid.DigitsOnly(3);
        foreach (var ingredient in ingredients)
        {
            var line = current?.Lines.FirstOrDefault(l => l.IngredientId == ingredient.Id);
            _grid.Rows.Add(line != null, ingredient.Name, ingredient.Unit, line?.Quantity);
        }

        var save = Ui.Button("Lưu công thức", (_, _) => DialogResult = DialogResult.OK, primary: true);
        var cancel = Ui.Button("Hủy", (_, _) => DialogResult = DialogResult.Cancel);
        Controls.Add(UiX.Stack((_grid, SizeType.Percent), (Ui.Row(save, cancel), SizeType.AutoSize)));
        AcceptButton = save;
        CancelButton = cancel;
        ResumeLayout();
    }

    /// <summary>Các dòng đã tích; ô định lượng trống hoặc không phải số thì báo lỗi nghiệp vụ.</summary>
    public IReadOnlyList<RecipeLine> GetLines()
    {
        var lines = new List<RecipeLine>();
        for (var i = 0; i < _ingredients.Count; i++)
        {
            var row = _grid.Rows[i];
            if (row.Cells[0].Value is not true) continue;
            var quantity = UiX.ReadQuantity(row.Cells[3], _ingredients[i].Name);
            lines.Add(new RecipeLine(_ingredients[i].Id, quantity));
        }
        return lines;
    }
}
