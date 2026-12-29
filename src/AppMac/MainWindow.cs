namespace QuanLyChuoiCafe.AppMac;

/// <summary>Cửa sổ duy nhất: màn hình đăng nhập, sau đó là menu theo quyền và vùng chức năng.</summary>
public class MainWindow : Window
{
    private ServiceGraph _services;

    /// <param name="openServices">Mở CSDL; chạy nền vì lần đầu phải nạp dữ liệu mẫu mất vài giây.</param>
    public MainWindow(Func<ServiceGraph> openServices)
    {
        Title = "Quản lý chuỗi cà phê - trà sữa";
        Width = 1280;
        Height = 780;
        MinWidth = 1100;
        MinHeight = 640;
        Background = Ui.Background;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var loading = Ui.Label("Đang chuẩn bị dữ liệu, lần chạy đầu có thể mất vài giây...", bold: true);
        loading.HorizontalAlignment = HorizontalAlignment.Center;
        Content = loading;
        Opened += async (_, _) =>
        {
            if (await this.Try(async () => _services = await Task.Run(openServices))) ShowLogin();
            else Close();
        };
    }

    private void ShowLogin()
    {
        var username = new TextBox { Margin = new Thickness(4) };
        var password = new TextBox { Margin = new Thickness(4), PasswordChar = '•' };
        var title = Ui.Label("QUẢN LÝ CHUỖI CÀ PHÊ - TRÀ SỮA", bold: true);
        title.Foreground = Ui.Primary;
        title.FontSize = 18;

        var login = Ui.Button("Đăng nhập", async () =>
        {
            User user = null;
            if (await this.Try(() => user = _services.Auth.Login(username.Text, password.Text))) ShowMain(user);
            else password.SelectAll();
        }, primary: true);
        login.IsDefault = true;

        Content = new StackPanel
        {
            Width = 380, VerticalAlignment = VerticalAlignment.Center,
            Children = { title, Ui.Label("Tên đăng nhập"), username, Ui.Label("Mật khẩu"), password, login }
        };
        username.AttachedToVisualTree += (_, _) => username.Focus();
    }

    private void ShowMain(User user)
    {
        var content = new ContentControl
        {
            Margin = new Thickness(8), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        var menu = new StackPanel { Margin = new Thickness(6) };

        // Quyền quyết định mục nào xuất hiện; tầng Domain vẫn kiểm tra lại khi thực hiện.
        void Section(string text)
        {
            var label = Ui.Label(text, bold: true);
            label.Foreground = Ui.Primary;
            label.Margin = new Thickness(4, 12, 4, 2);
            menu.Children.Add(label);
        }

        void Add(Permission permission, string text, Func<Control> create)
        {
            if (!user.Role.Allows(permission)) return;
            var button = Ui.Button(text, async () => await this.Try(() => content.Content = create()), primary: true);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            menu.Children.Add(button);
        }

        if (user.Role.Allows(Permission.Sell))
        {
            Section("BÁN HÀNG");
            Add(Permission.Sell, "Bán hàng", () => new SalesView(_services, user));
            Add(Permission.Sell, "Hóa đơn", () => new InvoiceView(_services, user));
            Add(Permission.ManageShift, "Ca làm việc", () => new ShiftView(_services.Shifts, user));
            Add(Permission.ManageCatalog, "Báo cáo bán hàng", () => ReportView.ForSales(_services, user));
        }
        if (user.Role.Allows(Permission.ManageStock))
        {
            Section("KHO");
            Add(Permission.ManageStock, "Cảnh báo tồn", () => new StockAlertView(_services, user));
            Add(Permission.ManageStock, "Nhập kho", () => new ReceiptView(_services, user));
            Add(Permission.ManageStock, "Xuất hủy", () => new WasteView(_services, user));
            Add(Permission.ManageCatalog, "Kiểm kê", () => new StockTakeView(_services, user));
            Add(Permission.ManageStock, "Báo cáo kho", () => ReportView.ForStock(_services, user));
        }

        var logout = Ui.Button("Đăng xuất", ShowLogin);
        logout.HorizontalAlignment = HorizontalAlignment.Stretch;
        logout.Margin = new Thickness(4, 16, 4, 4);
        menu.Children.Add(logout);

        var side = new Border { Width = 200, Background = Ui.Soft, Child = new ScrollViewer { Content = menu } };
        var status = new Border
        {
            Background = Ui.Soft,
            Child = Ui.Label($"Người dùng: {user.FullName}   |   Vai trò: {user.Role.Name}   |   Chi nhánh số {user.BranchId}")
        };
        DockPanel.SetDock(status, Dock.Bottom);
        DockPanel.SetDock(side, Dock.Left);
        Content = new DockPanel { Children = { status, side, content } };
    }
}
