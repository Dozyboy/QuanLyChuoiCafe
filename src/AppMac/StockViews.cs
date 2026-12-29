namespace QuanLyChuoiCafe.AppMac;

/// <summary>Cảnh báo nguyên liệu dưới mức tối thiểu.</summary>
public class StockAlertView : UserControl
{
    private readonly ServiceGraph _services;
    private readonly BranchPicker _branch;
    private readonly CheckBox _onlyLow = new() { Content = "Chỉ hiện nguyên liệu sắp hết", Margin = new Thickness(12, 4) };
    private readonly TextBlock _summary = Ui.Label("", bold: true);
    private readonly DataGrid _grid = Ui.Table(new Col("Nguyên liệu", 32), new Col("ĐVT", 8), new Col("Tồn", 14, Number: true),
        new Col("Tối thiểu", 14, Number: true), new Col("Nên nhập", 14, Number: true), new Col("Trạng thái", 18));

    public StockAlertView(ServiceGraph services, User user)
    {
        _services = services;
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        Content = Ui.Stack(Ui.Row(_branch, _onlyLow, Ui.Button("Làm mới", Reload), _summary), _grid);
        _branch.Changed += async () => await this.Try(Reload);
        _onlyLow.IsCheckedChanged += async (_, _) => await this.Try(Reload);
        Reload();
    }

    private void Reload()
    {
        var all = _services.Inventory.GetStockOverview(_branch.BranchId);
        var low = all.Count(r => r.IsLow);
        _summary.Text = low == 0 ? "Tất cả nguyên liệu đều đủ." : $"{low} nguyên liệu dưới mức tối thiểu.";
        _grid.Fill(all.Where(r => _onlyLow.IsChecked != true || r.IsLow).OrderByDescending(r => r.IsLow).ThenBy(r => r.Ingredient.Name),
            r => new object[]
            {
                r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.Ingredient.MinStock, r.SuggestedPurchase, r.IsLow ? "Cần nhập" : "Đủ"
            }, r => r.Ingredient.Id, r => r.IsLow);
    }
}

/// <summary>Nhập kho: phiếu (master) và các dòng của phiếu đang chọn (detail). Phiếu đã duyệt không sửa được.</summary>
public class ReceiptView : UserControl
{
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly Dictionary<int, Ingredient> _ingredients;
    private readonly Dictionary<int, Supplier> _suppliers;
    private readonly ComboBox _status = Ui.Combo(new[] { "Tất cả", "Chờ duyệt", "Đã duyệt" }, 140);
    private readonly TextBlock _total = Ui.Label("", bold: true);
    private readonly DataGrid _master = Ui.Table(new Col("Số phiếu", 12, Number: true), new Col("Ngày lập", 20),
        new Col("Nhà cung cấp", 36), new Col("Tổng tiền (đ)", 17, Number: true), new Col("Trạng thái", 15));
    private readonly DataGrid _detail = Ui.Table(new Col("Nguyên liệu", 40), new Col("ĐVT", 10), new Col("Số lượng", 16, Number: true),
        new Col("Đơn giá (đ)", 17, Number: true), new Col("Thành tiền (đ)", 17, Number: true));

    public ReceiptView(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        _ingredients = services.Inventory.GetIngredients().ToDictionary(i => i.Id);
        _suppliers = services.Inventory.GetSuppliers().ToDictionary(s => s.Id);
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        Content = Ui.Stack(
            Ui.Row(_branch, Ui.Label("Trạng thái"), _status, Ui.Button("Phiếu mới", NewReceipt, true)),
            _master,
            Ui.Row(Ui.Label("Dòng của phiếu đang chọn", bold: true), Ui.Button("Thêm dòng", AddLine, true),
                Ui.Button("Bỏ dòng", RemoveLine), Ui.Button("Duyệt phiếu", Approve, true), _total),
            _detail);
        _branch.Changed += async () => await this.Try(() => Reload());
        _status.SelectionChanged += async (_, _) => await this.Try(() => Reload());
        _master.SelectionChanged += async (_, _) => await this.Try(ShowLines);
        Reload();
    }

    private void Reload(int? selectId = null)
    {
        ReceiptStatus? status = _status.SelectedIndex switch { 1 => ReceiptStatus.Draft, 2 => ReceiptStatus.Approved, _ => null };
        _master.Fill(_services.Inventory.GetReceipts(_branch.BranchId, status), r => new object[]
        {
            r.Id, r.CreatedAt.ToString("dd/MM/yyyy HH:mm"), _suppliers[r.SupplierId].Name, r.Total,
            r.Status == ReceiptStatus.Approved ? "Đã duyệt" : "Chờ duyệt"
        }, r => r.Id, r => r.Status == ReceiptStatus.Draft);
        if (selectId != null && _master.ItemsSource.Cast<GridRow>().FirstOrDefault(r => ((PurchaseReceipt)r.Tag).Id == selectId) is { } row)
            _master.SelectedItem = row;
        ShowLines();
    }

    private void ShowLines()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        _detail.Fill(receipt?.Lines ?? Array.Empty<PurchaseLine>(), l => new object[]
        {
            _ingredients[l.IngredientId].Name, _ingredients[l.IngredientId].Unit, l.Quantity, l.UnitPrice, l.LineTotal
        }, l => l.IngredientId);
        _total.Text = receipt == null ? "" : $"Tổng: {receipt.Total:#,##0} đ";
    }

    private async Task NewReceipt()
    {
        var supplier = Ui.Combo(_suppliers.Values.OrderBy(s => s.Name));
        if (!await this.Ask("Phiếu nhập mới", ("Nhà cung cấp", supplier))) return;
        PurchaseReceipt created = null;
        if (await this.Try(() => created = _services.Inventory.CreateReceipt(_user, ((Supplier)supplier.SelectedItem).Id, _branch.BranchId)))
            Reload(created.Id);
    }

    private async Task AddLine()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        if (receipt == null) return;
        var ingredient = Ui.Combo(_ingredients.Values);
        var quantity = Ui.Number(100_000_000, increment: 100);
        var price = Ui.Number(100_000_000, increment: 10, allowDecimals: true);
        if (!await this.Ask($"Thêm dòng vào phiếu số {receipt.Id}",
                ("Nguyên liệu", ingredient), ("Số lượng", quantity), ("Đơn giá (đ)", price))) return;
        await this.Try(() => _services.Inventory.AddReceiptLine(_user, receipt.Id, ((Ingredient)ingredient.SelectedItem).Id,
            (int)(quantity.Value ?? 0), price.Value ?? 0));
        Reload(receipt.Id);
    }

    private async Task RemoveLine()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        var line = _detail.Selected<PurchaseLine>();
        if (receipt == null || line == null) return;
        await this.Try(() => _services.Inventory.RemoveReceiptLine(_user, receipt.Id, line.IngredientId));
        Reload(receipt.Id);
    }

    private async Task Approve()
    {
        var receipt = _master.Selected<PurchaseReceipt>();
        if (receipt == null || !await this.Confirm($"Duyệt phiếu nhập số {receipt.Id}? Sau khi duyệt sẽ không sửa được.")) return;
        await this.Try(() => _services.Inventory.ApproveReceipt(_user, receipt.Id));
        Reload(receipt.Id);
    }
}

/// <summary>Xuất hủy nguyên liệu hỏng, hết hạn; lưới bên dưới hiện tồn kho sau mỗi thao tác.</summary>
public class WasteView : UserControl
{
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly ComboBox _ingredient;
    private readonly NumericUpDown _quantity = Ui.Number(100_000_000, increment: 10);
    private readonly TextBox _reason = new() { Width = 260, MaxLength = 200, Margin = new Thickness(4) };
    private readonly DataGrid _stock = Ui.Table(new Col("Nguyên liệu", 45), new Col("ĐVT", 12), new Col("Tồn", 20, Number: true),
        new Col("Trạng thái", 23));

    public WasteView(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        _ingredient = Ui.Combo(services.Inventory.GetIngredients());
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        Content = Ui.Stack(_branch,
            Ui.Row(Ui.Label("Nguyên liệu"), _ingredient, Ui.Label("Số lượng"), _quantity, Ui.Label("Lý do"), _reason,
                Ui.Button("Ghi nhận xuất hủy", Waste, true)),
            Ui.Label("Tồn kho hiện tại của chi nhánh", bold: true), _stock);
        _branch.Changed += async () => await this.Try(Reload);
        Reload();
    }

    private void Reload() => _stock.Fill(_services.Inventory.GetStockOverview(_branch.BranchId),
        r => new object[] { r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, r.IsLow ? "Sắp hết" : "Đủ" },
        r => r.Ingredient.Id, r => r.IsLow);

    private async Task Waste()
    {
        var ingredient = (Ingredient)_ingredient.SelectedItem;
        if (await this.Try(() => _services.Inventory.RecordWaste(_user, _branch.BranchId, ingredient.Id,
                (int)(_quantity.Value ?? 0), _reason.Text)))
        {
            _quantity.Value = 0;
            _reason.Text = "";
        }
        Reload();
    }
}

/// <summary>Kiểm kê: quản lý gõ số đếm và lý do ngay trên lưới rồi bấm ghi.</summary>
public class StockTakeView : UserControl
{
    private const int ActualColumn = 3;
    private const int ReasonColumn = 4;
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly DataGrid _grid = Ui.Table(new Col("Nguyên liệu", 28), new Col("ĐVT", 8), new Col("Tồn trên sổ", 16, Number: true),
        new Col("Số đếm thực tế", 18, Editable: true), new Col("Lý do (bắt buộc nếu lệch)", 30, Editable: true));

    public StockTakeView(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        Content = Ui.Stack(Ui.Row(_branch, Ui.Button("Ghi kiểm kê", Save, true), Ui.Label("Dòng để trống số đếm được bỏ qua.")), _grid);
        _branch.Changed += async () => await this.Try(Reload);
        Reload();
    }

    private void Reload() => _grid.Fill(_services.Inventory.GetStockOverview(_branch.BranchId),
        r => new object[] { r.Ingredient.Name, r.Ingredient.Unit, r.Quantity, null, null });

    private async Task Save()
    {
        var saved = await this.Try(() =>
        {
            var counts = _grid.ItemsSource.Cast<GridRow>()
                .Where(row => !string.IsNullOrWhiteSpace(row[ActualColumn]))
                .Select(row =>
                {
                    var ingredient = ((StockOverviewRow)row.Tag).Ingredient;
                    return new StockCount(ingredient.Id, Ui.ReadQuantity(row[ActualColumn], ingredient.Name), row[ReasonColumn]);
                }).ToList();
            _services.Inventory.RecordStockTake(_user, _branch.BranchId, counts);
        });
        if (!saved) return;   // giữ nguyên số đã gõ để sửa
        Reload();
        await this.Info("Đã ghi kiểm kê và chỉnh tồn kho.");
    }
}
