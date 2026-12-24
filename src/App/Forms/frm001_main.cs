using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Khung chính dùng chung: menu theo quyền, form chức năng nhúng ở vùng giữa.</summary>
public class frm001_main : Form
{
    private readonly Panel _content = new() { Dock = DockStyle.Fill, Padding = new Padding(8) };
    private Form _current;

    public frm001_main(AppServices services, User user)
    {
        SuspendLayout();
        Ui.Prepare(this, "Quản lý chuỗi cà phê - trà sữa", 1280, 760);
        MinimumSize = new Size(1100, 640);

        var menu = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 215, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, BackColor = Ui.Soft, Padding = new Padding(6)
        };

        // Quyền quyết định mục nào xuất hiện; tầng Domain vẫn kiểm tra lại khi thực hiện.
        Section(menu, "BÁN HÀNG");
        AddMenu(menu, user, Permission.Sell, "Bán hàng", () => new frm_nv_ban_hang(services, user));
        AddMenu(menu, user, Permission.Sell, "Hóa đơn", () => new frm_nv_hoa_don(services, user));
        AddMenu(menu, user, Permission.ManageShift, "Ca làm việc", () => new frm_nv_ca_lam(services.Shifts, user));
        AddMenu(menu, user, Permission.Sell, "Khách hàng", () => new frm_dm_khach_hang(services, user));

        Section(menu, "DANH MỤC VÀ QUẢN TRỊ");
        AddMenu(menu, user, Permission.ManageCatalog, "Danh mục món", () => new frm_dm_san_pham(services, user));
        AddMenu(menu, user, Permission.ManageCatalog, "Khuyến mãi", () => new frm_dm_khuyen_mai(services, user));
        AddMenu(menu, user, Permission.ManageCatalog, "Người dùng", () => new frm_dm_nguoi_dung(services, user));
        AddMenu(menu, user, Permission.ManageCatalog, "Báo cáo bán hàng", () => new frm_bc_ban_hang(services, user));

        Section(menu, "KHO");
        AddMenu(menu, user, Permission.ManageStock, "Cảnh báo tồn", () => new frm_nv_canh_bao_ton(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Nhập kho", () => new frm_nv_nhap_kho(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Xuất hủy, chuyển kho", () => new frm_nv_xuat_huy_chuyen(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Kiểm kê", () => new frm_nv_kiem_ke(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Nguyên liệu", () => new frm_dm_nguyen_lieu(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Nhà cung cấp", () => new frm_dm_nha_cung_cap(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Công thức", () => new frm_dm_cong_thuc(services, user));
        AddMenu(menu, user, Permission.ManageStock, "Báo cáo kho", () => new frm_bc_kho(services, user));

        var logout = Ui.Button("Đăng xuất", (_, _) => { LogoutRequested = true; Close(); });
        logout.MinimumSize = new Size(185, 34);
        logout.Margin = new Padding(4, 14, 4, 4);
        menu.Controls.Add(logout);

        var status = new StatusStrip();
        status.Items.Add($"Người dùng: {user.FullName}   |   Vai trò: {user.Role.Name}   |   Chi nhánh số {user.BranchId}");

        Controls.Add(_content);
        Controls.Add(menu);
        Controls.Add(status);
        ResumeLayout();
    }

    public bool LogoutRequested { get; private set; }

    /// <summary>Nhúng một form chức năng vào vùng nội dung, đóng form đang mở.</summary>
    internal void Open(Form form)
    {
        _current?.Dispose();
        _current = form;
        form.TopLevel = false;
        form.FormBorderStyle = FormBorderStyle.None;
        form.Dock = DockStyle.Fill;
        _content.Controls.Add(form);
        form.Show();
    }

    private static void Section(Control menu, string title)
    {
        var label = Ui.Label(title, bold: true);
        label.ForeColor = Ui.Primary;
        label.Margin = new Padding(4, 12, 4, 2);
        menu.Controls.Add(label);
    }

    private void AddMenu(Control menu, User user, Permission permission, string text, Func<Form> create)
    {
        if (!user.Role.Allows(permission)) return;
        var button = Ui.Button(text, (_, _) => Open(create()), primary: true);
        button.MinimumSize = new Size(185, 34);
        menu.Controls.Add(button);
    }
}
