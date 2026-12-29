using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace QuanLyChuoiCafe.AppMac;

/// <summary>Bản giao diện chạy trên macOS. Dùng lại nguyên vẹn tầng Domain và Data của bản Windows Forms.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args) =>
        AppBuilder.Configure<MacApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

public class MacApp : Application
{
    public override void Initialize()
    {
        Name = "Quản lý chuỗi cà phê";
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme
        {
            Palettes = { [ThemeVariant.Light] = new ColorPaletteResources { Accent = Color.FromRgb(181, 148, 120) } }
        });
        Styles.Add(new StyleInclude((Uri)null) { Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml") });
        // Chữ hoa tiếng Việt có dấu cao hơn khung dòng mặc định nên không được cắt theo khung.
        Styles.Add(new Style(x => x.OfType<TextBlock>()) { Setters = { new Setter(Visual.ClipToBoundsProperty, false) } });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                desktop.MainWindow = new MainWindow(OpenServices(DefaultDatabasePath()));
            }
            catch (Exception ex)
            {
                desktop.MainWindow = Ui.MessageWindow("Lỗi khởi động", ex.Message);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>CSDL đặt trong thư mục dữ liệu của người dùng vì bên trong gói .app không nên ghi.</summary>
    private static string DefaultDatabasePath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Library", "Application Support", "QuanLyChuoiCafe", "cafe.db");

    /// <summary>Lần chạy đầu nạp dữ liệu mẫu ba tháng; các lần sau dùng tiếp dữ liệu đã có.</summary>
    public static ServiceGraph OpenServices(string path)
    {
        // Chạy bằng dotnet: Database cạnh tệp thực thi. Chạy từ gói .app: Database trong Contents/Resources.
        var scripts = Path.Combine(AppContext.BaseDirectory, "Database");
        if (!Directory.Exists(scripts)) scripts = Path.Combine(AppContext.BaseDirectory, "..", "Resources", "Database");

        if (!File.Exists(path))
        {
            // Tạo ở tệp tạm rồi mới đổi tên, để bị ngắt giữa chừng cũng không để lại CSDL dở dang.
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var draft = path + ".tmp";
            File.Delete(draft);
            var demo = new SqliteDatabase(draft);
            demo.Initialize(scripts);
            new DemoDataSeeder(demo).Run(new DateTime(2026, 9, 1), new DateTime(2026, 11, 30));
            File.Move(draft, path);
        }
        var database = new SqliteDatabase(path);
        database.Initialize(scripts);
        return new ServiceGraph(database, () => DateTime.Now);
    }
}
