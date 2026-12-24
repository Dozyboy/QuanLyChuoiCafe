using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Tests.Kho;

namespace QuanLyChuoiCafe.Tests.BanHang;

/// <summary>Quản trị và báo cáo bán hàng trên CSDL SQLite thật.</summary>
public sealed class AdminTests : IDisposable
{
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public void Manager_cannot_lock_or_demote_own_account()
    {
        Assert.Throws<ValidationException>(() => _w.Graph.MasterData.UpdateUser(_w.Manager, _w.Manager, "Quản lý", Role.Cashier, 1, true));
        Assert.Throws<ValidationException>(() => _w.Graph.MasterData.UpdateUser(_w.Manager, _w.Manager, "Quản lý", Role.Manager, 1, false));

        _w.Graph.MasterData.UpdateUser(_w.Manager, _w.Manager, "Tên mới", Role.Manager, 1, true);
        Assert.Equal("Tên mới", _w.Graph.MasterData.GetUsers(_w.Manager).Single(u => u.Id == _w.Manager.Id).FullName);
    }

    [Fact]
    public void Top_product_share_is_computed_on_all_products()
    {
        _w.StockForCoffeeMilk(10);
        _w.Graph.Shifts.Open(_w.Cashier, 0);
        _w.Graph.Sales.Checkout(_w.Cashier, _w.OrderOf(2, 3, 2), PaymentMethod.BankTransfer, 58_000);
        _w.Graph.Inventory.SaveRecipe(_w.Manager, new Recipe(1, new[] { new RecipeLine(14, 1) }));
        var other = _w.OrderOf(1, 1, 1);
        _w.Graph.Sales.Checkout(_w.Cashier, other, PaymentMethod.BankTransfer, other.Total);

        var row = Assert.Single(_w.Graph.SalesReports.TopProducts(_w.Manager, 1, _w.Now, _w.Now, top: 1).Rows);

        Assert.Equal(Math.Round(58_000m * 100 / (58_000m + other.Total), 1), row[4]);
    }
}
