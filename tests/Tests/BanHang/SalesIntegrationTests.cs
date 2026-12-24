namespace QuanLyChuoiCafe.Tests.BanHang;

/// <summary>Test tích hợp của Bán hàng trên CSDL SQLite thật.</summary>
public sealed class SalesIntegrationTests : IDisposable
{
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public void Shift_flow_open_sell_close_reconciles_cash()                     // luồng: mở ca → bán → đóng ca
    {
        Assert.Throws<ShiftException>(() => _w.Graph.Sales.NewOrder(_w.Cashier));   // QT1: chưa mở ca
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 500_000);
        _w.Sell(2);
        _w.Sell(1, PaymentMethod.BankTransfer);

        var report = _w.Graph.Shifts.Close(_w.Cashier, 558_000);

        Assert.Equal(58_000, report.CashSales);   // chuyển khoản không tính vào tiền mặt
        Assert.Equal(0, report.Difference);
    }

    [Fact]
    public void Cancelled_order_leaves_revenue_but_does_not_restock()            // QT13
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var order = _w.Sell(1);

        _w.Graph.Sales.Cancel(_w.Manager, order.Id, "Khách đổi ý");

        Assert.Equal(180 - 18, _w.Quantity(1));   // nguyên liệu đã pha không quay lại kho
        Assert.Equal(0, _w.Graph.Shifts.Close(_w.Cashier, 0).CashSales);
        Assert.Throws<ValidationException>(() => _w.Graph.Sales.Cancel(_w.Manager, order.Id, "Hủy lần hai"));
    }

    [Fact]
    public void Cannot_cancel_an_order_of_a_closed_shift()                       // QT6
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        var order = _w.Sell(1);
        _w.Graph.Shifts.Close(_w.Cashier, 29_000);

        Assert.Throws<ShiftException>(() => _w.Graph.Sales.Cancel(_w.Manager, order.Id, "Khách đổi ý"));

        Assert.Equal(1, _w.Scalar("SELECT COUNT(*) FROM orders WHERE status = 1"));
    }

    [Fact]
    public void Sales_reports_agree_with_the_invoices()                          // BC01, BC02
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        _w.Sell(2);
        _w.Sell(1, PaymentMethod.BankTransfer);

        var total = _w.Graph.SalesReports.DailyRevenue(_w.Manager, 1, _w.Now, _w.Now).Rows.Last();
        Assert.Equal(2, total[1]);
        Assert.Equal(87_000m, total[4]);
        var top = Assert.Single(_w.Graph.SalesReports.TopProducts(_w.Manager, 1, _w.Now, _w.Now).Rows);
        Assert.Equal(new object[] { 1, "Cà phê sữa", 3, 87_000m, 100m }, top);
    }

    [Fact]
    public void Accounts_are_protected()                                         // RBAC
    {
        Assert.Throws<AuthenticationException>(() => _w.Graph.Auth.Login("quanly", "sai"));
        Assert.Throws<PermissionDeniedException>(() => _w.Graph.MasterData.GetUsers(_w.Cashier));
        Assert.Throws<ValidationException>(() =>
            _w.Graph.MasterData.UpdateUser(_w.Manager, _w.Manager, "Quản lý", Role.Cashier, 1, true));   // không tự hạ quyền
    }
}
