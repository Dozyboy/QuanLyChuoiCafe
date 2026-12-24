using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Khách hàng (master) và lịch sử mua hàng của khách đang chọn (detail).</summary>
public class frm_dm_khach_hang : Form
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly TextBox _keyword = new() { Width = 240, PlaceholderText = "Tìm theo tên hoặc số điện thoại" };
    private readonly DataGridView _master = Ui.Grid(("name", "Họ tên", 45, null), ("phone", "Số điện thoại", 30, null),
        ("points", "Điểm tích lũy", 25, "#,##0"));
    private readonly DataGridView _detail = Ui.Grid(("id", "Số HĐ", 12, "0"), ("time", "Thời gian", 24, null),
        ("branch", "Chi nhánh", 28, null), ("total", "Phải trả (đ)", 18, "#,##0"), ("state", "Trạng thái", 18, null));

    public frm_dm_khach_hang(AppServices services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Khách hàng", 980, 640);

        var top = Ui.Row(_keyword, Ui.Button("Thêm khách", (_, _) => Save(null), true), Ui.Button("Sửa khách", (_, _) => EditSelected()),
            Ui.Label("1 điểm cho mỗi 10.000 đ thanh toán."));
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent),
            (Ui.Label("Lịch sử mua hàng của khách đang chọn", bold: true), SizeType.AutoSize), (_detail, SizeType.Percent)));
        ResumeLayout();

        _keyword.TextChanged += (_, _) => Reload();
        _master.SelectionChanged += (_, _) => ShowOrders();
        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        IReadOnlyList<Customer> customers = Array.Empty<Customer>();
        Ui.Try(() => customers = _services.MasterData.SearchCustomers(_user, _keyword.Text));
        _master.Fill(customers, c => new object[] { c.Name, c.Phone, c.Points }, c => c.Id);
        ShowOrders();
    }

    private void ShowOrders()
    {
        var customer = _master.Selected<Customer>();
        _detail.Fill(customer == null ? Array.Empty<OrderListItem>() : _services.MasterData.GetCustomerOrders(_user, customer.Id), o => new object[]
        {
            o.Id, o.PaidAt.ToString("dd/MM/yyyy HH:mm"), o.BranchName, o.Total,
            o.Status == OrderStatus.Cancelled ? "Đã hủy" : "Đã thanh toán"
        });
    }

    private void EditSelected()
    {
        var customer = _master.Selected<Customer>();
        if (customer != null) Save(customer);
    }

    private void Save(Customer existing)
    {
        using var dialog = new CustomerDialog(existing);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() =>
        {
            var target = existing ?? new Customer(0, dialog.CustomerName, dialog.Phone);
            target.Edit(dialog.CustomerName, dialog.Phone);
            _services.MasterData.SaveCustomer(_user, target);
        });
        Reload();
    }
}
