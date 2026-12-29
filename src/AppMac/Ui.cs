using System.Globalization;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace QuanLyChuoiCafe.AppMac;

/// <summary>Một dòng của lưới: chữ hiển thị ở từng cột và đối tượng nghiệp vụ đi kèm.</summary>
public sealed class GridRow
{
    private readonly string[] _cells;

    public GridRow(object tag, IEnumerable<object> cells, bool highlight = false)
    {
        Tag = tag;
        Highlight = highlight;
        _cells = cells.Select(ReportTable.Format).ToArray();
    }

    public object Tag { get; }
    public bool Highlight { get; }

    public string this[int column]
    {
        get => _cells[column];
        set => _cells[column] = value;
    }
}

/// <summary>Cột của lưới. Number: căn phải; Editable: gõ được ngay trên lưới.</summary>
public sealed record Col(string Header, double Weight, bool Number = false, bool Editable = false);

/// <summary>Quy ước giao diện dùng chung, cùng bảng màu với bản Windows Forms.</summary>
public static class Ui
{
    public static readonly IBrush Primary = new SolidColorBrush(Color.FromRgb(111, 78, 55));
    public static readonly IBrush PrimaryHover = new SolidColorBrush(Color.FromRgb(137, 100, 73));
    public static readonly IBrush Background = new SolidColorBrush(Color.FromRgb(250, 247, 242));
    public static readonly IBrush Soft = new SolidColorBrush(Color.FromRgb(236, 226, 214));
    public static readonly IBrush Warning = new SolidColorBrush(Color.FromRgb(251, 224, 220));

    // ---------------------------------------------------------------- điều khiển

    public static Button Button(string text, Func<Task> onClick, bool primary = false)
    {
        var button = new Button
        {
            Content = text, Margin = new Thickness(4), MinWidth = 90, BorderBrush = Primary, BorderThickness = new Thickness(1),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Background = primary ? Primary : Brushes.White, Foreground = primary ? Brushes.White : Primary
        };
        foreach (var state in new[] { "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = primary ? PrimaryHover : Soft;
            button.Resources["ButtonForeground" + state] = primary ? Brushes.White : Primary;
        }
        // Handler là async void: lỗi không bắt ở đây sẽ làm thoát chương trình.
        button.Click += async (_, _) => await button.Try(onClick);
        return button;
    }

    public static Button Button(string text, Action onClick, bool primary = false) =>
        Button(text, () => { onClick(); return Task.CompletedTask; }, primary);

    public static TextBlock Label(string text, bool bold = false) => new()
    {
        Text = text, Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center,
        FontWeight = bold ? FontWeight.Bold : FontWeight.Normal
    };

    /// <summary>Ô nhập số. Mặc định chỉ nhận số nguyên, để số hiển thị luôn đúng bằng số được ghi.</summary>
    public static NumericUpDown Number(decimal max, decimal min = 0, decimal increment = 1, double width = 150, bool allowDecimals = false) => new()
    {
        Minimum = min, Maximum = max, Value = min, Increment = increment, Width = width, Margin = new Thickness(4),
        FormatString = allowDecimals ? "#,##0.##" : "#,##0",
        ParsingNumberStyle = allowDecimals ? NumberStyles.Number : NumberStyles.Integer | NumberStyles.AllowThousands
    };

    public static ComboBox Combo<T>(IEnumerable<T> items, double width = 200)
    {
        var combo = new ComboBox { ItemsSource = items.ToList(), Width = width, Margin = new Thickness(4) };
        if (combo.ItemCount > 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static CalendarDatePicker Date(DateTime value) => new()
    {
        SelectedDate = value, SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy",
        Width = 140, Margin = new Thickness(4)
    };

    public static WrapPanel Row(params Control[] controls)
    {
        var panel = new WrapPanel();
        panel.Children.AddRange(controls);
        return panel;
    }

    /// <summary>Xếp các vùng từ trên xuống; vùng là lưới thì chia nhau phần chỗ còn lại.</summary>
    public static Grid Stack(params Control[] controls)
    {
        var grid = new Grid();
        foreach (var control in controls)
        {
            Grid.SetRow(control, grid.RowDefinitions.Count);
            grid.RowDefinitions.Add(new RowDefinition(control is DataGrid ? GridLength.Star : GridLength.Auto));
            grid.Children.Add(control);
        }
        return grid;
    }

    // ---------------------------------------------------------------- lưới

    public static DataGrid Table(params Col[] columns)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false, CanUserReorderColumns = false, CanUserSortColumns = false, IsReadOnly = true,
            SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.All,
            BorderBrush = Soft, BorderThickness = new Thickness(1), Background = Brushes.White, Margin = new Thickness(4)
        };
        grid.LoadingRow += (_, e) => e.Row.Background = e.Row.DataContext is GridRow { Highlight: true } ? Warning : Brushes.White;
        grid.SetColumns(columns);
        return grid;
    }

    public static void SetColumns(this DataGrid grid, params Col[] columns)
    {
        grid.ItemsSource = null;
        grid.Columns.Clear();
        for (var i = 0; i < columns.Length; i++)
        {
            var column = columns[i];
            var path = $"[{i}]";
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = column.Header,
                Width = new DataGridLength(column.Weight, DataGridLengthUnitType.Star),
                CellTemplate = new FuncDataTemplate<GridRow>((_, _) => Cell(column, path))
            });
        }
    }

    private static Control Cell(Col column, string path)
    {
        if (column.Editable)
            return new TextBox { Margin = new Thickness(2), [!TextBox.TextProperty] = new Binding(path, BindingMode.TwoWay) };
        return new TextBlock
        {
            Margin = new Thickness(8, 4), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = column.Number ? TextAlignment.Right : TextAlignment.Left,
            [!TextBlock.TextProperty] = new Binding(path)
        };
    }

    /// <summary>Đối tượng gắn với dòng đang chọn.</summary>
    public static T Selected<T>(this DataGrid grid) where T : class => (grid.SelectedItem as GridRow)?.Tag as T;

    /// <summary>Đổ lại dữ liệu, giữ dòng đang chọn nếu còn, nếu không thì chọn dòng đầu.</summary>
    public static void Fill<T>(this DataGrid grid, IEnumerable<T> items, Func<T, object[]> cells,
        Func<T, object> key = null, Func<T, bool> highlight = null) where T : class
    {
        var old = grid.Selected<T>();
        var rows = items.Select(i => new GridRow(i, cells(i), highlight?.Invoke(i) ?? false)).ToList();
        grid.ItemsSource = rows;
        grid.SelectedItem = (key == null || old == null ? null : rows.FirstOrDefault(r => Equals(key((T)r.Tag), key(old))))
                            ?? rows.FirstOrDefault();
    }

    /// <summary>Đọc số nguyên gõ vào; chữ hoặc ô trống thì báo lỗi nghiệp vụ.</summary>
    public static int ReadQuantity(string text, string itemName) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var quantity)
            ? quantity
            : throw new ValidationException($"Số lượng của \"{itemName}\" phải là số nguyên, chỉ gõ chữ số.");

    // ---------------------------------------------------------------- hộp thoại

    /// <summary>Chạy một thao tác; có lỗi thì hiện thông báo và trả về false.</summary>
    public static Task<bool> Try(this Control owner, Action action) =>
        owner.Try(() => { action(); return Task.CompletedTask; });

    public static async Task<bool> Try(this Control owner, Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (DomainException ex)
        {
            await owner.Info(ex.Message, "Không thực hiện được");
        }
        catch (Exception ex)
        {
            await owner.Info(ex.Message, "Lỗi hệ thống");
        }
        return false;
    }

    public static Task Info(this Control owner, string message, string title = "Thông báo") =>
        MessageWindow(title, message).ShowDialog(WindowOf(owner));

    public static Task<bool> Confirm(this Control owner, string message) =>
        MessageWindow("Xác nhận", message, "Đồng ý", "Hủy").ShowDialog<bool>(WindowOf(owner));

    /// <summary>Hộp thoại nhập: danh sách nhãn - ô nhập và hai nút Lưu, Hủy.</summary>
    public static Task<bool> Ask(this Control owner, string title, params (string Label, Control Input)[] fields)
    {
        var panel = new StackPanel();
        foreach (var (label, input) in fields)
        {
            input.Width = 320;
            input.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(Label(label));
            panel.Children.Add(input);
        }
        return Dialog(title, panel, "Lưu", "Hủy").ShowDialog<bool>(WindowOf(owner));
    }

    public static Window MessageWindow(string title, string message, string ok = "OK", string cancel = null) =>
        Dialog(title, new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 4, 4, 12) }, ok, cancel);

    private static Window Dialog(string title, Control body, string ok, string cancel)
    {
        var window = new Window
        {
            Title = title, Width = 420, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Background
        };
        var accept = Button(ok, () => window.Close(true), primary: true);
        accept.IsDefault = true;
        var buttons = Row(accept);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        if (cancel != null)
        {
            var reject = Button(cancel, () => window.Close(false));
            reject.IsCancel = true;
            buttons.Children.Add(reject);
        }
        window.Content = new StackPanel { Margin = new Thickness(16), Children = { Label(title, bold: true), body, buttons } };
        return window;
    }

    private static Window WindowOf(Control control) =>
        control as Window ?? control.GetVisualRoot() as Window
        // Điều khiển vừa bị gỡ khỏi màn hình (ví dụ sau khi đăng xuất) thì dùng cửa sổ chính.
        ?? (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
        ?? throw new InvalidOperationException("Màn hình đã đóng.");
}

/// <summary>Chọn chi nhánh: quản lý chọn tự do, vai trò khác chỉ thấy chi nhánh của mình.</summary>
public sealed class BranchPicker : WrapPanel
{
    private readonly ComboBox _combo;

    public BranchPicker(IReadOnlyList<Branch> branches, User user)
    {
        var own = branches.FirstOrDefault(b => b.Id == user.BranchId) ?? branches[0];
        var isManager = user.Role == Role.Manager;
        _combo = Ui.Combo(isManager ? branches : new[] { own }, 220);
        _combo.DisplayMemberBinding = new Binding(nameof(Branch.Name));
        _combo.SelectedItem = own;
        _combo.IsEnabled = isManager;
        _combo.SelectionChanged += (_, _) => Changed?.Invoke();
        Children.Add(Ui.Label("Chi nhánh"));
        Children.Add(_combo);
    }

    public int BranchId => ((Branch)_combo.SelectedItem).Id;
    public event Action Changed;
}
