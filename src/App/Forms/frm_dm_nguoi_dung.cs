using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Người dùng (master) và quyền của vai trò đang chọn (detail). Chỉ quản lý chuỗi được vào form này.</summary>
public class frm_dm_nguoi_dung : Form
{
    private readonly AppServices _services;
    private readonly User _admin;
    private IReadOnlyList<Branch> _branches = Array.Empty<Branch>();
    private readonly DataGridView _master = Ui.Grid(("user", "Tài khoản", 20, null), ("name", "Họ tên", 28, null),
        ("role", "Vai trò", 18, null), ("branch", "Chi nhánh", 22, null), ("state", "Trạng thái", 12, null));
    private readonly DataGridView _detail = Ui.Grid(("permission", "Quyền của vai trò", 60, null), ("allowed", "Được phép", 40, null));

    private sealed record PermissionRow(Permission Permission, string Name);

    private static readonly PermissionRow[] PermissionNames =
    {
        new(Permission.Sell, "Bán hàng, tra cứu hóa đơn, khách hàng"),
        new(Permission.CancelOrder, "Hủy đơn đã thanh toán"),
        new(Permission.ManageShift, "Mở, đóng ca làm việc"),
        new(Permission.ManageStock, "Nghiệp vụ kho (nhập, xuất hủy, chuyển, kiểm kê)"),
        new(Permission.ManageCatalog, "Danh mục món, công thức, khuyến mãi, người dùng, báo cáo, duyệt kiểm kê")
    };

    public frm_dm_nguoi_dung(AppServices services, User admin)
    {
        _services = services;
        _admin = admin;
        SuspendLayout();
        Ui.Prepare(this, "Người dùng và phân quyền", 980, 640);

        var top = Ui.Row(Ui.Button("Thêm người dùng", (_, _) => Create(), true), Ui.Button("Sửa", (_, _) => Edit()),
            Ui.Button("Đặt lại mật khẩu", (_, _) => ResetPassword()));
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent),
            (Ui.Label("Quyền của vai trò người dùng đang chọn", bold: true), SizeType.AutoSize), (_detail, SizeType.Percent)));
        ResumeLayout();

        _master.SelectionChanged += (_, _) => ShowPermissions();
        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        _branches = _services.MasterData.GetBranches();
        IReadOnlyList<User> users = Array.Empty<User>();
        Ui.Try(() => users = _services.MasterData.GetUsers(_admin));
        _master.Fill(users, u => new object[]
        {
            u.Username, u.FullName, u.Role.Name, _branches.First(b => b.Id == u.BranchId).Name, u.IsActive ? "Hoạt động" : "Đã khóa"
        }, u => u.Id, (row, u) =>
        {
            if (!u.IsActive) row.DefaultCellStyle.ForeColor = Color.Gray;
        });
        ShowPermissions();
    }

    private void ShowPermissions()
    {
        var user = _master.Selected<User>();
        IEnumerable<PermissionRow> rows = user == null ? Array.Empty<PermissionRow>() : PermissionNames;
        _detail.Fill(rows, p => new object[] { p.Name, user.Role.Allows(p.Permission) ? "Có" : "Không" });
    }

    private void Create()
    {
        using var dialog = new UserDialog(null, _branches);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.MasterData.CreateUser(_admin, dialog.Username, dialog.FullName, dialog.Password, dialog.Role, dialog.BranchId));
        Reload();
    }

    private void Edit()
    {
        var user = _master.Selected<User>();
        if (user == null) return;
        using var dialog = new UserDialog(user, _branches);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.MasterData.UpdateUser(_admin, user, dialog.FullName, dialog.Role, dialog.BranchId, dialog.IsActive));
        Reload();
    }

    private void ResetPassword()
    {
        var user = _master.Selected<User>();
        if (user == null) return;
        using var dialog = new PasswordDialog(user.Username);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (Ui.Try(() => _services.MasterData.ResetPassword(_admin, user, dialog.Password)))
            Ui.Info("Đã đặt lại mật khẩu.");
    }
}
