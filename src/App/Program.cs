using System.Text.Json;
using QuanLyChuoiCafe.App.Forms;

namespace QuanLyChuoiCafe.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.Message, "Lỗi hệ thống", MessageBoxButtons.OK, MessageBoxIcon.Error);

        ServiceGraph services;
        try
        {
            var database = new SqliteDatabase(ReadDatabasePath());
            database.Initialize(Path.Combine(AppContext.BaseDirectory, "Database"));
            // Nạp dữ liệu mẫu 3 tháng vào CSDL đang cấu hình: QuanLyChuoiCafe.exe --seed-demo
            if (args.Contains("--seed-demo"))
            {
                var summary = new DemoDataSeeder(database).Run(new DateTime(2026, 9, 1), new DateTime(2026, 11, 30));
                Ui.Info($"Đã nạp {summary.TotalRows:#,##0} bản ghi, trong đó {summary.OrdersPaid} đơn đã thanh toán.");
                return;
            }
            services = new ServiceGraph(database, () => DateTime.Now);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi khởi động", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Đăng xuất thì quay lại form đăng nhập.
        while (true)
        {
            User user;
            using (var login = new frm000_dang_nhap(services.Auth))
            {
                if (login.ShowDialog() != DialogResult.OK) return;
                user = login.LoggedInUser;
            }

            using var main = new frm001_main(services, user);
            Application.Run(main);
            if (!main.LogoutRequested) return;
        }
    }

    /// <summary>Đường dẫn CSDL đọc từ appsettings.json; đường dẫn tương đối tính từ thư mục chương trình.</summary>
    private static string ReadDatabasePath()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")));
        return Path.GetFullPath(json.RootElement.GetProperty("database").GetString(), AppContext.BaseDirectory);
    }
}
