using QuanLyChuoiCafe.App.Forms;
using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App;

internal static class Program
{
    /// <summary>
    /// Không có tham số: nạp vào CSDL đang cấu hình và báo bằng hộp thoại.
    /// Có đường dẫn: nạp vào tệp đó và ghi kết quả ra "đường dẫn.txt" (dùng khi đóng gói dữ liệu, không hiện hộp thoại).
    /// </summary>
    private static void SeedDemo(string databasePath)
    {
        var silent = databasePath != null;
        var services = new AppServices(databasePath ?? AppServices.ReadDatabasePath());
        string text;
        try
        {
            var summary = new Data.Demo.DemoDataSeeder(services.Database).Run(new DateTime(2026, 9, 1), new DateTime(2026, 11, 30));
            text = $"Đã nạp {summary.TotalRows:#,##0} bản ghi: {summary.OrdersPaid} đơn thanh toán " +
                   $"({summary.OrdersCancelled} bị hủy, {summary.OrdersBlocked} bị chặn do thiếu nguyên liệu).\n" +
                   string.Join("\n", summary.RowCounts.Select(p => $"  {p.Key}: {p.Value:#,##0}"));
        }
        catch (Domain.Exceptions.DomainException ex)
        {
            text = ex.Message;
        }

        if (silent) File.WriteAllText(databasePath + ".txt", text);
        else MessageBox.Show(text, "Dữ liệu mẫu", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        // Chụp ảnh các form cho slide và báo cáo, dùng CSDL tạm: QuanLyChuoiCafe.exe --screenshot <thư mục>
        if (args.Length == 2 && args[0] == "--screenshot")
        {
            Screenshots.Capture(args[1]);
            return;
        }

        // Nạp dữ liệu mẫu nhiều tháng vào CSDL đang cấu hình: QuanLyChuoiCafe.exe --seed-demo
        if (args.Length >= 1 && args[0] == "--seed-demo")
        {
            SeedDemo(args.Length >= 2 ? Path.GetFullPath(args[1]) : null);
            return;
        }

        // Thử xuất PDF ra tệp, không cần giao diện: QuanLyChuoiCafe.exe --selftest-pdf <tệp.pdf>
        if (args.Length == 2 && args[0] == "--selftest-pdf")
        {
            new Export.PdfExportJob().Run(new Domain.Reports.ReportTable("Kiểm tra xuất PDF tiếng Việt",
                new[] { "Món", "Số ly", "Doanh thu" },
                new List<object[]> { new object[] { "Cà phê sữa", 12, 348000m }, new object[] { "Trà đào cam sả", 7, 273000m } }), args[1]);
            return;
        }

        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.Message, "Lỗi hệ thống", MessageBoxButtons.OK, MessageBoxIcon.Error);

        AppServices services;
        try
        {
            services = new AppServices(AppServices.ReadDatabasePath());
        }
        catch (Exception ex)
        {
            MessageBox.Show("Không mở được cơ sở dữ liệu: " + ex.Message, "Lỗi khởi động",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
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
}
