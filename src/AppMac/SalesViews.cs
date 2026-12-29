namespace QuanLyChuoiCafe.AppMac;

/// <summary>Bán hàng tại quầy: chọn món bên trái, đơn hàng và thanh toán bên phải.</summary>
public class SalesView : UserControl
{
    private const string AllCategories = "Tất cả nhóm";
    private const string NoPromotion = "Không khuyến mãi";
    private readonly ServiceGraph _services;
    private readonly User _user;
    private Order _order;

    private readonly ComboBox _category;
    private readonly TextBox _keyword = new() { Width = 170, Watermark = "Tìm tên món", Margin = new Thickness(4) };
    private readonly NumericUpDown _quantity = Ui.Number(OrderLine.MaxQuantity, 1, width: 120);
    private readonly DataGrid _menu = Ui.Table(new Col("Món", 55), new Col("Size", 18), new Col("Giá (đ)", 30, Number: true));
    private readonly DataGrid _lines = Ui.Table(new Col("Món", 38), new Col("Size", 13), new Col("SL", 11, Number: true),
        new Col("Đơn giá", 18, Number: true), new Col("Thành tiền", 21, Number: true));
    private readonly ComboBox _promotion;
    private readonly RadioButton _cash = new() { Content = "Tiền mặt", IsChecked = true, Margin = new Thickness(4) };
    private readonly RadioButton _transfer = new() { Content = "Chuyển khoản", Margin = new Thickness(4) };
    private readonly NumericUpDown _received = Ui.Number(100_000_000, increment: 1000, width: 170);
    private readonly TextBlock _summary = Ui.Label("");
    private readonly TextBlock _total = Ui.Label("", bold: true);

    public SalesView(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        _category = Ui.Combo(new object[] { AllCategories }.Concat(services.Products.GetCategories()), 150);
        _promotion = Ui.Combo(new object[] { NoPromotion }.Concat(services.Promotions.GetValidOn(DateTime.Today)), 310);

        var left = Ui.Stack(Ui.Row(_category, _keyword), _menu,
            Ui.Row(Ui.Label("Số lượng"), _quantity, Ui.Button("Thêm vào đơn", AddSelected, true)));
        var right = Ui.Stack(
            Ui.Row(Ui.Label("Đơn hàng", bold: true), Ui.Button("Bỏ món đã chọn", RemoveSelected), Ui.Button("Đơn mới", StartOrder)),
            _lines,
            Ui.Row(Ui.Label("Khuyến mãi"), _promotion),
            Ui.Row(_summary, _total),
            Ui.Row(_cash, _transfer, Ui.Label("Khách đưa"), _received),
            Ui.Row(Ui.Button("Thanh toán", Checkout, true)));
        Grid.SetColumn(right, 1);
        Content = new Grid { ColumnDefinitions = new ColumnDefinitions("42*,58*"), Children = { left, right } };

        _category.SelectionChanged += async (_, _) => await this.Try(LoadMenu);
        _keyword.TextChanged += async (_, _) => await this.Try(LoadMenu);
        _promotion.SelectionChanged += async (_, _) => await ApplyPromotion();
        _transfer.IsCheckedChanged += async (_, _) => await this.Try(RefreshOrder);
        LoadMenu();
        Loaded += async (_, _) => await StartOrder();
    }

    private void LoadMenu()
    {
        var products = _services.Products.Search((_category.SelectedItem as Category)?.Id, _keyword.Text, activeOnly: true);
        _menu.Fill(products.SelectMany(p => p.Sizes.Select(s => Tuple.Create(p, s))),
            x => new object[] { x.Item1.Name, x.Item2.Name, x.Item2.Price }, x => x.Item2.Id);
    }

    private async Task StartOrder()
    {
        _order = null;
        _received.Value = 0;
        _promotion.SelectedIndex = 0;
        await this.Try(() => _order = _services.Sales.NewOrder(_user));
        RefreshOrder();
    }

    private async Task AddSelected()
    {
        if (_order == null) await StartOrder();
        var item = _menu.Selected<Tuple<Product, ProductSize>>();
        if (_order == null || item == null) return;
        await this.Try(() => _order.AddItem(item.Item1, item.Item2, (int)(_quantity.Value ?? 1)));
        _quantity.Value = 1;
        RefreshOrder();
    }

    private async Task RemoveSelected()
    {
        var line = _lines.Selected<OrderLine>();
        if (_order == null || line == null) return;
        await this.Try(() => _order.RemoveItem(line.ProductSizeId));
        RefreshOrder();
    }

    private async Task ApplyPromotion()
    {
        if (_order == null) return;
        await this.Try(() => _order.ApplyDiscount(DiscountSelector.For(_promotion.SelectedItem as Promotion, DateTime.Today)));
        RefreshOrder();
    }

    private void RefreshOrder()
    {
        _lines.Fill(_order?.Lines ?? Array.Empty<OrderLine>(),
            l => new object[] { l.ProductName, l.SizeName, l.Quantity, l.UnitPrice, l.LineTotal }, l => l.ProductSizeId);
        _summary.Text = $"Tạm tính: {_order?.Subtotal ?? 0:#,##0} đ    Giảm: {_order?.DiscountAmount ?? 0:#,##0} đ";
        _total.Text = $"CẦN TRẢ: {_order?.Total ?? 0:#,##0} đ";
        var transfer = _transfer.IsChecked == true;
        _received.IsEnabled = !transfer;
        if (transfer) _received.Value = _order?.Total ?? 0;
    }

    private async Task Checkout()
    {
        if (_order == null) return;
        var transfer = _transfer.IsChecked == true;
        var amount = transfer ? _order.Total : _received.Value ?? 0;
        Payment payment = null;
        if (!await this.Try(() => payment = _services.Sales.Checkout(_user, _order,
                transfer ? PaymentMethod.BankTransfer : PaymentMethod.Cash, amount))) return;

        await this.Info($"Đã thanh toán hóa đơn số {_order.Id}.\nTiền thừa: {payment.Change:#,##0} đ");
        await StartOrder();
    }
}

/// <summary>Tra cứu hóa đơn (master) kèm các món (detail); quản lý hủy được đơn của ca còn mở.</summary>
public class InvoiceView : UserControl
{
    private readonly ServiceGraph _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly CalendarDatePicker _from = Ui.Date(DateTime.Today);
    private readonly CalendarDatePicker _to = Ui.Date(DateTime.Today);
    private readonly ComboBox _status = Ui.Combo(new[] { "Tất cả", "Đã thanh toán", "Đã hủy" }, 150);
    private readonly TextBlock _sum = Ui.Label("", bold: true);
    private readonly DataGrid _master = Ui.Table(new Col("Số HĐ", 8, Number: true), new Col("Thời gian", 14), new Col("Thu ngân", 15),
        new Col("Phải trả (đ)", 13, Number: true), new Col("Giảm (đ)", 11, Number: true), new Col("Hình thức", 13),
        new Col("Trạng thái", 14), new Col("Lý do hủy", 18));
    private readonly DataGrid _detail = Ui.Table(new Col("Món", 45), new Col("Size", 10), new Col("SL", 10, Number: true),
        new Col("Đơn giá (đ)", 17, Number: true), new Col("Thành tiền (đ)", 18, Number: true));

    public InvoiceView(ServiceGraph services, User user)
    {
        _services = services;
        _user = user;
        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        var cancel = Ui.Button("Hủy đơn", Cancel, true);
        cancel.IsEnabled = user.Role.Allows(Permission.CancelOrder);
        Content = Ui.Stack(
            Ui.Row(_branch, Ui.Label("Từ"), _from, Ui.Label("Đến"), _to, Ui.Label("Trạng thái"), _status, Ui.Button("Xem", Reload, true)),
            _master, Ui.Row(Ui.Label("Món của hóa đơn đang chọn", bold: true), cancel, _sum), _detail);

        _branch.Changed += async () => await this.Try(Reload);
        _master.SelectionChanged += async (_, _) => await this.Try(ShowLines);
        Reload();
    }

    private void Reload()
    {
        OrderStatus? status = _status.SelectedIndex switch { 1 => OrderStatus.Paid, 2 => OrderStatus.Cancelled, _ => null };
        var orders = _services.MasterData.SearchOrders(_user, _branch.BranchId,
            _from.SelectedDate ?? DateTime.Today, _to.SelectedDate ?? DateTime.Today, status);
        _master.Fill(orders, o => new object[]
        {
            o.Id, o.PaidAt.ToString("dd/MM HH:mm"), o.CashierName, o.Total, o.Discount,
            o.Method == PaymentMethod.Cash ? "Tiền mặt" : "Chuyển khoản",
            o.Status == OrderStatus.Cancelled ? "Đã hủy" : "Đã thanh toán", o.CancelReason
        }, o => o.Id, o => o.Status == OrderStatus.Cancelled);
        var paid = orders.Where(o => o.Status == OrderStatus.Paid).ToList();
        _sum.Text = $"{paid.Count} đơn hợp lệ, doanh thu {paid.Sum(o => o.Total):#,##0} đ";
        ShowLines();
    }

    private void ShowLines()
    {
        var order = _master.Selected<OrderListItem>();
        _detail.Fill(order == null ? Array.Empty<OrderLineView>() : _services.MasterData.GetOrderLines(_user, order.Id),
            l => new object[] { l.ProductName, l.SizeName, l.Quantity, l.UnitPrice, l.LineTotal });
    }

    private async Task Cancel()
    {
        var order = _master.Selected<OrderListItem>();
        if (order == null) return;
        var reason = new TextBox { MaxLength = 200, Margin = new Thickness(4) };
        if (!await this.Ask($"Hủy hóa đơn số {order.Id}", ("Lý do hủy", reason))) return;
        await this.Try(() => _services.Sales.Cancel(_user, order.Id, reason.Text));
        Reload();
    }
}

/// <summary>Mở ca, đóng ca và đối soát tiền mặt.</summary>
public class ShiftView : UserControl
{
    private readonly ShiftService _shifts;
    private readonly User _user;
    private readonly TextBlock _state = Ui.Label("", bold: true);
    private readonly TextBlock _cashLabel = Ui.Label("");
    private readonly NumericUpDown _cash = Ui.Number(1_000_000_000, increment: 10_000, width: 200);
    private readonly TextBlock _report = Ui.Label("");
    private readonly Button _open;
    private readonly Button _close;

    public ShiftView(ShiftService shifts, User user)
    {
        _shifts = shifts;
        _user = user;
        _open = Ui.Button("Mở ca", Open, true);
        _close = Ui.Button("Đóng ca và đối soát", Close, true);
        _cash.HorizontalAlignment = HorizontalAlignment.Left;
        Content = new StackPanel { Margin = new Thickness(16), Children = { _state, _cashLabel, _cash, _open, _close, _report } };
        RefreshState();
    }

    private void RefreshState()
    {
        var shift = _shifts.Current(_user);
        _state.Text = shift == null
            ? "Bạn chưa mở ca."
            : $"Ca số {shift.Id} mở lúc {shift.OpenedAt:HH:mm dd/MM/yyyy}, tiền đầu ca {shift.OpeningCash:#,##0} đ.";
        _cashLabel.Text = shift == null ? "Tiền mặt đầu ca (đ)" : "Tiền mặt đếm được cuối ca (đ)";
        _open.IsVisible = shift == null;
        _close.IsVisible = shift != null;
    }

    private async Task Open()
    {
        if (await this.Try(() => _shifts.Open(_user, _cash.Value ?? 0)))
        {
            _cash.Value = 0;
            _report.Text = "";
        }
        RefreshState();
    }

    private async Task Close()
    {
        if (!await this.Confirm("Đóng ca hiện tại?")) return;
        await this.Try(() =>
        {
            var report = _shifts.Close(_user, _cash.Value ?? 0);
            _report.Text = $"Tiền đầu ca: {report.Shift.OpeningCash:#,##0} đ\n" +
                           $"Tiền mặt bán được: {report.CashSales:#,##0} đ\n" +
                           $"Tiền đếm được: {report.Shift.CountedCash:#,##0} đ\n" +
                           $"Chênh lệch: {report.Difference:#,##0} đ";
        });
        RefreshState();
    }
}
