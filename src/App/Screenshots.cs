using QuanLyChuoiCafe.App.Forms;
using QuanLyChuoiCafe.Data.Demo;
using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App;

/// <summary>Vẽ từng form ra file PNG bằng dữ liệu mẫu 3 tháng trong một CSDL tạm.</summary>
internal static class Screenshots
{
    private static readonly DateTime From = new(2026, 9, 1);
    private static readonly DateTime To = new(2026, 11, 30);

    public static void Capture(string folder)
    {
        Directory.CreateDirectory(folder);
        var database = Path.Combine(Path.GetTempPath(), $"cafe_shot_{Guid.NewGuid():N}.db");
        try
        {
            var services = new AppServices(database);
            new DemoDataSeeder(services.Database).Run(From, To);

            using (var login = new frm000_dang_nhap(services.Auth))
            {
                login.Fill("thungan", "Demo@123");
                Save(login, folder, "frm000_dang_nhap");
            }

            var manager = services.Auth.Login("quanly", "Demo@123");
            var keeper = services.Auth.Login("thukho", "Demo@123");
            services.Shifts.Open(manager, 500_000);

            Embedded(services, manager, folder, "frm_nv_ban_hang",
                () => new frm_nv_ban_hang(services, manager), f => ((frm_nv_ban_hang)f).FillSample());
            Embedded(services, manager, folder, "frm_nv_hoa_don", () => new frm_nv_hoa_don(services, manager),
                f => ((frm_nv_hoa_don)f).SetRange(new DateTime(2026, 11, 29), To));
            Embedded(services, manager, folder, "frm_nv_ca_lam", () => new frm_nv_ca_lam(services.Shifts, manager), _ => { });
            Embedded(services, manager, folder, "frm_dm_san_pham", () => new frm_dm_san_pham(services, manager), _ => { });
            Embedded(services, manager, folder, "frm_dm_khach_hang", () => new frm_dm_khach_hang(services, manager), _ => { });
            Embedded(services, manager, folder, "frm_dm_khuyen_mai", () => new frm_dm_khuyen_mai(services, manager), _ => { });
            Embedded(services, manager, folder, "frm_dm_nguoi_dung", () => new frm_dm_nguoi_dung(services, manager), _ => { });
            Report(services, manager, folder, "frm_bc_ban_hang_bc01", () => new frm_bc_ban_hang(services, manager), 0, new DateTime(2026, 11, 1));
            Report(services, manager, folder, "frm_bc_ban_hang_bc02", () => new frm_bc_ban_hang(services, manager), 1, From);

            Embedded(services, manager, folder, "frm_dm_nguyen_lieu", () => new frm_dm_nguyen_lieu(services, manager), _ => { });
            Embedded(services, manager, folder, "frm_dm_nha_cung_cap", () => new frm_dm_nha_cung_cap(services, manager), _ => { });
            Embedded(services, manager, folder, "frm_dm_cong_thuc", () => new frm_dm_cong_thuc(services, manager), _ => { });
            Embedded(services, keeper, folder, "frm_nv_nhap_kho", () => new frm_nv_nhap_kho(services, keeper), _ => { });
            Embedded(services, keeper, folder, "frm_nv_xuat_huy_chuyen", () => new frm_nv_xuat_huy_chuyen(services, keeper), _ => { });
            Embedded(services, keeper, folder, "frm_nv_kiem_ke", () => new frm_nv_kiem_ke(services, keeper), _ => { });
            Embedded(services, keeper, folder, "frm_nv_canh_bao_ton", () => new frm_nv_canh_bao_ton(services, keeper), _ => { });
            Report(services, manager, folder, "frm_bc_kho_bc03", () => new frm_bc_kho(services, manager), 0, From);
            Report(services, manager, folder, "frm_bc_kho_bc04", () => new frm_bc_kho(services, manager), 1, From);
            Report(services, manager, folder, "frm_bc_kho_bc05", () => new frm_bc_kho(services, manager), 2, From);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(database);
        }
    }

    private static void Report(AppServices services, User user, string folder, string name, Func<ReportFormBase> create,
        int index, DateTime from) =>
        Embedded(services, user, folder, name, create, f =>
        {
            var report = (ReportFormBase)f;
            report.SetRange(from, To);
            report.Open(index);
        });

    private static void Embedded(AppServices services, User user, string folder, string name,
        Func<Form> create, Action<Form> prepare)
    {
        using var main = new frm001_main(services, user);
        Show(main);
        var child = create();
        main.Open(child);
        Application.DoEvents();
        prepare(child);
        Application.DoEvents();
        Save(main, folder, name);
    }

    private static void Show(Form form)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(0, 0);
        form.Show();
        Application.DoEvents();
    }

    private static void Save(Form form, string folder, string name)
    {
        if (!form.Visible) Show(form);
        form.Refresh();
        Application.DoEvents();
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        bitmap.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        form.Hide();
    }
}
