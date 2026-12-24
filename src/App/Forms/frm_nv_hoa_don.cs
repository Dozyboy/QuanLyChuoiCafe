using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Tra cứu hóa đơn (master) kèm các món (detail); quản lý được hủy đơn đã thanh toán của ca còn mở.</summary>
public class frm_nv_hoa_don : Form
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private readonly DateTimePicker _from = UiX.Date(DateTime.Today);
    private readonly DateTimePicker _to = UiX.Date(DateTime.Today);
    private readonly ComboBox _status = UiX.Combo(new[] { "Tất cả", "Đã thanh toán", "Đã hủy" }, 140);
    private readonly Label _sum = Ui.Label("", bold: true);
    private readonly DataGridView _master = Ui.Grid(("id", "Số HĐ", 8, "0"), ("time", "Thời gian", 16, null),
        ("cashier", "Thu ngân", 15, null), ("customer", "Khách hàng", 16, null), ("total", "Phải trả (đ)", 12, "#,##0"),
        ("discount", "Giảm (đ)", 10, "#,##0"), ("method", "Hình thức", 10, null), ("state", "Trạng thái", 13, null));
    private readonly DataGridView _detail = Ui.Grid(("name", "Món", 45, null), ("size", "Size", 10, null),
        ("qty", "SL", 10, "0"), ("price", "Đơn giá (đ)", 17, "#,##0"), ("sum", "Thành tiền (đ)", 18, "#,##0"));

    public frm_nv_hoa_don(AppServices services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Hóa đơn", 1040, 680);

        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        var cancel = Ui.Button("Hủy đơn", (_, _) => Cancel(), true);
        cancel.Enabled = user.Role.Allows(Permission.CancelOrder);
        var top = Ui.Row(_branch, Ui.Label("Từ"), _from, Ui.Label("Đến"), _to, Ui.Label("Trạng thái"), _status,
            Ui.Button("Xem", (_, _) => Reload(), true));
        var bottom = Ui.Row(Ui.Label("Món của hóa đơn đang chọn", bold: true), cancel, _sum);
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent), (bottom, SizeType.AutoSize),
            (_detail, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => Reload();
        _master.SelectionChanged += (_, _) => ShowLines();
        Load += (_, _) => Reload();
    }

    /// <summary>Đặt kỳ xem hóa đơn (dùng khi chụp ảnh giao diện).</summary>
    internal void SetRange(DateTime from, DateTime to)
    {
        _from.Value = from;
        _to.Value = to;
        Reload();
    }

    private OrderStatus? StatusFilter => _status.SelectedIndex switch { 1 => OrderStatus.Paid, 2 => OrderStatus.Cancelled, _ => null };

    private void Reload()
    {
        IReadOnlyList<OrderListItem> orders = Array.Empty<OrderListItem>();
        Ui.Try(() => orders = _services.MasterData.SearchOrders(_user, _branch.BranchId, _from.Value, _to.Value, StatusFilter));
        _master.Fill(orders, o => new object[]
        {
            o.Id, o.PaidAt.ToString("dd/MM HH:mm"), o.CashierName, o.CustomerName, o.Total, o.Discount,
            o.Method == PaymentMethod.Cash ? "Tiền mặt" : "Chuyển khoản", o.Status == OrderStatus.Cancelled ? "Đã hủy" : "Đã thanh toán"
        }, o => o.Id, (row, o) =>
        {
            if (o.Status == OrderStatus.Cancelled) row.DefaultCellStyle.ForeColor = Color.Gray;
        });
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

    private void Cancel()
    {
        var order = _master.Selected<OrderListItem>();
        if (order == null) return;
        if (order.Status != OrderStatus.Paid) { Ui.Info("Chỉ hủy được đơn đã thanh toán."); return; }
        if (!_services.MasterData.IsShiftOpen(order.ShiftId)) { Ui.Info("Ca của đơn này đã đóng nên không hủy được."); return; }

        using var dialog = new PromptDialog($"Hủy hóa đơn số {order.Id}", "Lý do hủy");
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.Sales.Cancel(_user, order.Id, order.ShiftId, dialog.Value));
        Reload();
    }
}
