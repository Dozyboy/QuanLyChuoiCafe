namespace QuanLyChuoiCafe.App.Forms;

// Các hộp thoại nhập chi tiết của phân hệ Bán hàng (kế thừa DetailDialog).

public class ProductDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 80 };
    private readonly ComboBox _category = new() { DropDownStyle = ComboBoxStyle.DropDownList };

    public ProductDialog(IReadOnlyList<Category> categories, Product product)
    {
        SuspendLayout();
        foreach (var category in categories) _category.Items.Add(category);
        _name.Text = product?.Name ?? "";
        _category.SelectedItem = categories.FirstOrDefault(c => c.Id == product?.CategoryId) ?? categories[0];
        Build(product == null ? "Thêm món" : "Sửa món", ("Tên món", _name), ("Nhóm", _category));
        ResumeLayout();
    }

    public string ItemName => _name.Text;
    public int CategoryId => ((Category)_category.SelectedItem).Id;
}

public class SizeDialog : DetailDialog
{
    private readonly TextBox _name = new() { MaxLength = 10 };
    private readonly NumericUpDown _price = new() { Maximum = 10_000_000, Increment = 1000, ThousandsSeparator = true };

    public SizeDialog(string productName, ProductSize size)
    {
        SuspendLayout();
        _name.Text = size?.Name ?? "";
        _price.Value = size?.Price ?? 0;
        Build((size == null ? "Thêm size - " : "Sửa size - ") + productName, ("Size", _name), ("Giá bán (đ)", _price));
        ResumeLayout();
    }

    public string SizeName => _name.Text;
    public decimal Price => _price.Value;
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
    private readonly ComboBox _type = UiX.Combo(new[] { "Giảm theo phần trăm", "Giảm số tiền cố định" });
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
            ("Giá trị (% hoặc đ)", _value), ("Đơn tối thiểu (đ)", _minOrder), ("Từ ngày", _from), ("Đến ngày", _to));
        ResumeLayout();
    }

    public string PromotionName => _name.Text;
    public PromotionType Type => (PromotionType)_type.SelectedIndex;
    public decimal Value => _value.Value;
    public decimal MinOrder => _minOrder.Value;
    public DateTime From => _from.Value;
    public DateTime To => _to.Value;
}
