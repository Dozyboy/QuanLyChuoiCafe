using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

// Các hộp thoại nhập chi tiết dùng chung cho form Kho và form quản trị (kế thừa DetailDialog).

public class PromptDialog : DetailDialog
{
    private readonly TextBox _text = new() { MaxLength = 200 };

    public PromptDialog(string title, string label)
    {
        SuspendLayout();
        Build(title, (label, _text));
        ResumeLayout();
    }

    public string Value => _text.Text.Trim();
}

public class IngredientDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 80 };
    private readonly ComboBox _unit = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly NumericUpDown _min = UiX.Number(10_000_000, 3, 10);

    public IngredientDialog(Ingredient ingredient)
    {
        SuspendLayout();
        _unit.Items.AddRange(new object[] { "g", "ml", "cái", "kg", "lít" });
        _name.Text = ingredient?.Name ?? "";
        _unit.Text = ingredient?.Unit ?? "g";
        _min.Value = ingredient?.MinStock ?? 0;
        Build(ingredient == null ? "Thêm nguyên liệu" : "Sửa nguyên liệu",
            ("Tên", _name), ("Đơn vị tính", _unit), ("Tồn tối thiểu", _min));
        ResumeLayout();
    }

    public string IngredientName => _name.Text;
    public string Unit => _unit.Text;
    public decimal MinStock => _min.Value;
}

public class SupplierDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 100 };
    private readonly TextBox _phone = new() { MaxLength = 11 };
    private readonly TextBox _address = new() { MaxLength = 200 };

    public SupplierDialog(Supplier supplier)
    {
        SuspendLayout();
        _name.Text = supplier?.Name ?? "";
        _phone.Text = supplier?.Phone ?? "";
        _address.Text = supplier?.Address ?? "";
        Build(supplier == null ? "Thêm nhà cung cấp" : "Sửa nhà cung cấp",
            ("Tên", _name), ("Điện thoại", _phone), ("Địa chỉ", _address));
        ResumeLayout();
    }

    public string SupplierName => _name.Text;
    public string Phone => _phone.Text;
    public string Address => _address.Text;
}

public class SupplierPriceDialog : DetailDialog
{
    private readonly ComboBox _ingredient;
    private readonly NumericUpDown _price = UiX.Number(100_000_000, 1, 10);

    public SupplierPriceDialog(IReadOnlyList<Ingredient> ingredients, SupplierIngredient existing)
    {
        SuspendLayout();
        _ingredient = UiX.Combo(ingredients);
        if (existing != null)
        {
            _ingredient.SelectedItem = ingredients.First(i => i.Id == existing.IngredientId);
            _ingredient.Enabled = false;
            _price.Value = existing.Price;
        }
        Build("Giá nhập của nhà cung cấp", ("Nguyên liệu", _ingredient), ("Giá nhập / đơn vị (đ)", _price));
        ResumeLayout();
    }

    public int IngredientId => ((Ingredient)_ingredient.SelectedItem).Id;
    public decimal Price => _price.Value;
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
    private readonly NumericUpDown _quantity = UiX.Number(100_000_000, 3, 100);
    private readonly NumericUpDown _price = UiX.Number(100_000_000, 1, 10);

    /// <param name="defaultPrice">Giá nhập gợi ý theo nhà cung cấp của phiếu.</param>
    public ReceiptLineDialog(IReadOnlyList<Ingredient> ingredients, Func<int, decimal?> defaultPrice)
    {
        SuspendLayout();
        _ingredient = UiX.Combo(ingredients);
        void Suggest()
        {
            if (_ingredient.SelectedItem is Ingredient i && defaultPrice(i.Id) is decimal p) _price.Value = p;
        }
        _ingredient.SelectedIndexChanged += (_, _) => Suggest();
        Suggest();
        Build("Thêm dòng vào phiếu nhập", ("Nguyên liệu", _ingredient), ("Số lượng", _quantity), ("Đơn giá (đ)", _price));
        ResumeLayout();
    }

    public int IngredientId => ((Ingredient)_ingredient.SelectedItem).Id;
    public decimal Quantity => _quantity.Value;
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
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Định lượng", FillWeight = 24, DefaultCellStyle = { Format = "0.###" } });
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
            var cell = row.Cells[3].Value;
            var quantity = cell is decimal unchanged ? unchanged
                : Domain.Inventory.QuantityText.Parse(Convert.ToString(cell), _ingredients[i].Name);
            lines.Add(new RecipeLine(_ingredients[i].Id, quantity));
        }
        return lines;
    }
}

public class CustomerDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 80 };
    private readonly TextBox _phone = new() { MaxLength = 10 };

    public CustomerDialog(Customer customer)
    {
        SuspendLayout();
        _name.Text = customer?.Name ?? "";
        _phone.Text = customer?.Phone ?? "";
        Build(customer == null ? "Thêm khách hàng" : "Sửa khách hàng", ("Họ tên", _name), ("Số điện thoại", _phone));
        ResumeLayout();
    }

    public string CustomerName => _name.Text;
    public string Phone => _phone.Text;
}

public class UserDialog : DetailDialog
{
    private readonly TextBox _username = new() { MaxLength = 40 };
    private readonly TextBox _fullName = new() { MaxLength = 80 };
    private readonly TextBox _password = new() { UseSystemPasswordChar = true };
    private readonly ComboBox _role = UiX.Combo(new[] { Role.Manager, Role.Cashier, Role.StockKeeper });
    private readonly ComboBox _branch;
    private readonly CheckBox _active = new() { Text = "Đang hoạt động", Checked = true, AutoSize = true };

    public UserDialog(User user, IReadOnlyList<Branch> branches)
    {
        SuspendLayout();
        _role.DisplayMember = nameof(Role.Name);
        _branch = UiX.Combo(branches);
        _branch.DisplayMember = nameof(Branch.Name);
        if (user == null)
        {
            Build("Thêm người dùng", ("Tên đăng nhập", _username), ("Họ tên", _fullName), ("Mật khẩu", _password),
                ("Vai trò", _role), ("Chi nhánh", _branch));
        }
        else
        {
            _fullName.Text = user.FullName;
            _role.SelectedItem = user.Role;
            _branch.SelectedItem = branches.FirstOrDefault(b => b.Id == user.BranchId) ?? branches[0];
            _active.Checked = user.IsActive;
            Build("Sửa người dùng", ("Họ tên", _fullName), ("Vai trò", _role), ("Chi nhánh", _branch), ("Trạng thái", _active));
        }
        ResumeLayout();
    }

    public string Username => _username.Text;
    public string FullName => _fullName.Text;
    public string Password => _password.Text;
    public Role Role => (Role)_role.SelectedItem;
    public int BranchId => ((Branch)_branch.SelectedItem).Id;
    public bool IsActive => _active.Checked;
}

public class PasswordDialog : DetailDialog
{
    private readonly TextBox _password = new() { UseSystemPasswordChar = true };

    public PasswordDialog(string userName)
    {
        SuspendLayout();
        Build("Đặt lại mật khẩu - " + userName, ("Mật khẩu mới", _password));
        ResumeLayout();
    }

    public string Password => _password.Text;
}

public class PromotionDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 100 };
    private readonly ComboBox _type = UiX.Combo(new[] { "Giảm theo phần trăm", "Giảm số tiền cố định", "Mua X ly tặng 1 ly" });
    private readonly NumericUpDown _value = UiX.Number(100_000_000);
    private readonly NumericUpDown _minOrder = UiX.Number(100_000_000, 0, 1000);
    private readonly DateTimePicker _from = UiX.Date(DateTime.Today);
    private readonly DateTimePicker _to = UiX.Date(DateTime.Today.AddMonths(1));

    public PromotionDialog(Promotion promotion)
    {
        SuspendLayout();
        if (promotion != null)
        {
            _name.Text = promotion.Name;
            _type.SelectedIndex = (int)promotion.Type;
            _value.Value = promotion.Value;
            _minOrder.Value = promotion.MinOrder;
            _from.Value = promotion.From;
            _to.Value = promotion.To;
        }
        Build(promotion == null ? "Thêm khuyến mãi" : "Sửa khuyến mãi", ("Tên", _name), ("Kiểu", _type),
            ("Giá trị (%, đ, hoặc X)", _value), ("Đơn tối thiểu (đ)", _minOrder), ("Từ ngày", _from), ("Đến ngày", _to));
        ResumeLayout();
    }

    public string PromotionName => _name.Text;
    public PromotionType Type => (PromotionType)_type.SelectedIndex;
    public decimal Value => _value.Value;
    public decimal MinOrder => _minOrder.Value;
    public DateTime From => _from.Value;
    public DateTime To => _to.Value;
}
