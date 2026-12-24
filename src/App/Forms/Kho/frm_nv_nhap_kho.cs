namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Nhập kho: danh sách phiếu (master) và các dòng của phiếu đang chọn (detail). Phiếu đã duyệt không sửa được.</summary>
public class frm_nv_nhap_kho : Form
{
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly ComboBox _status = UiX.Combo(new[] { "Tất cả", "Chờ duyệt", "Đã duyệt" }, 130);
    private Dictionary<int, Ingredient> _ingredients = new();
    private Dictionary<int, Supplier> _suppliers = new();
    private readonly Label _total = Ui.Label("", bold: true);
    private readonly DataGridView _master = Ui.Grid(("id", "Số phiếu", 12, "0"), ("date", "Ngày lập", 20, null),
        ("supplier", "Nhà cung cấp", 36, null), ("total", "Tổng tiền (đ)", 17, "#,##0"), ("state", "Trạng thái", 15, null));
    private readonly DataGridView _detail = Ui.Grid(("ingredient", "Nguyên liệu", 40, null), ("unit", "ĐVT", 10, null),
        ("qty", "Số lượng", 16, "#,##0"), ("price", "Đơn giá (đ)", 17, "#,##0.##"), ("sum", "Thành tiền (đ)", 17, "#,##0"));

    public frm_nv_nhap_kho(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Nhập kho", 1000, 660);

        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        var top = Ui.Row(_branch, Ui.Label("Trạng thái"), _status, Ui.Button("Phiếu mới", (_, _) => NewReceipt(), true),
            Ui.Button("Thêm nhà cung cấp", (_, _) => AddSupplier()));
        var bottom = Ui.Row(Ui.Label("Dòng của phiếu đang chọn", bold: true), Ui.Button("Thêm dòng", (_, _) => AddLine(), true),
            Ui.Button("Bỏ dòng", (_, _) => RemoveLine()), Ui.Button("Duyệt phiếu", (_, _) => Approve(), true), _total);
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent), (bottom, SizeType.AutoSize),
            (_detail, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => Reload();
        _status.SelectedIndexChanged += (_, _) => Reload();
        _master.SelectionChanged += (_, _) => ShowLines();
        Load += (_, _) => Reload();
    }

    private ReceiptStatus? StatusFilter => _status.SelectedIndex switch { 1 => ReceiptStatus.Draft, 2 => ReceiptStatus.Approved, _ => null };

    private void Reload(int? selectId = null)
    {
        _ingredients = _services.Inventory.GetIngredients().ToDictionary(i => i.Id);
        _suppliers = _services.Inventory.GetSuppliers().ToDictionary(s => s.Id);
        var receipts = _services.Inventory.GetReceipts(_branch.BranchId, StatusFilter);
        _master.Fill(receipts, r => new object[]
        {
            r.Id, r.CreatedAt.ToString("dd/MM/yyyy HH:mm"), _suppliers[r.SupplierId].Name, r.Total,
            r.Status == ReceiptStatus.Approved ? "Đã duyệt" : "Chờ duyệt"
        }, r => r.Id);
        if (selectId != null)
            foreach (DataGridViewRow row in _master.Rows)
                if (row.Tag is PurchaseReceipt r && r.Id == selectId) _master.CurrentCell = row.Cells[0];
        ShowLines();
    }

    private void ShowLines()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        _detail.Fill(receipt?.Lines ?? (IReadOnlyList<PurchaseLine>)Array.Empty<PurchaseLine>(), l => new object[]
        {
            _ingredients[l.IngredientId].Name, _ingredients[l.IngredientId].Unit, l.Quantity, l.UnitPrice, l.LineTotal
        }, l => l.IngredientId);
        _total.Text = receipt == null ? "" : $"Tổng: {receipt.Total:#,##0} đ";
    }

    private void NewReceipt()
    {
        var suppliers = _suppliers.Values.OrderBy(s => s.Name).ToList();
        using var dialog = new NewReceiptDialog(suppliers);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        PurchaseReceipt created = null;
        if (Ui.Try(() => created = _services.Inventory.CreateReceipt(_user, dialog.SupplierId, _branch.BranchId)))
            Reload(created.Id);
    }

    private void AddSupplier()
    {
        using var dialog = new SupplierDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (Ui.Try(() => _services.Inventory.AddSupplier(_user, new Supplier(0, dialog.SupplierName, dialog.Phone, dialog.Address))))
            Ui.Info("Đã thêm nhà cung cấp.");
        Reload();
    }

    private void AddLine()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        if (receipt == null) return;
        using var dialog = new ReceiptLineDialog(_ingredients.Values.ToList());
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.Inventory.AddReceiptLine(_user, receipt.Id, dialog.IngredientId, dialog.Quantity, dialog.Price));
        Reload(receipt.Id);
    }

    private void RemoveLine()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        var line = _detail.Selected<PurchaseLine>();
        if (receipt == null || line == null) return;
        Ui.Try(() => _services.Inventory.RemoveReceiptLine(_user, receipt.Id, line.IngredientId));
        Reload(receipt.Id);
    }

    private void Approve()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        if (receipt == null || !UiX.Confirm($"Duyệt phiếu nhập số {receipt.Id}? Sau khi duyệt sẽ không sửa được.")) return;
        Ui.Try(() => _services.Inventory.ApproveReceipt(_user, receipt.Id));
        Reload(receipt.Id);
    }
}
