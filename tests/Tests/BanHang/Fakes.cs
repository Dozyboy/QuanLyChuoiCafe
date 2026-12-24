namespace QuanLyChuoiCafe.Tests.BanHang;

/// <summary>Dữ liệu mẫu dùng chung cho unit test của Bán hàng.</summary>
internal static class Sample
{
    public static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0);
    public static readonly User Manager = new(1, "quanly", "Quản lý", "x", Role.Manager, 1);
    public static readonly User Cashier = new(2, "thungan", "Thu ngân", "x", Role.Cashier, 1);
    public static readonly User StockKeeper = new(3, "thukho", "Thủ kho", "x", Role.StockKeeper, 1);

    public static Order Order(params (decimal Price, int Quantity)[] lines)
    {
        var order = new Order(branchId: 1, shiftId: 1, cashierId: 2);
        for (var i = 0; i < lines.Length; i++)
        {
            var product = new Product(i + 1, $"Món {i + 1}", 1);
            order.AddItem(product, new ProductSize(i + 1, i + 1, "M", lines[i].Price), lines[i].Quantity);
        }
        return order;
    }
}

internal class FakeShiftRepository : IShiftRepository
{
    public Shift Open { get; set; }
    public decimal CashSales { get; set; }

    public Shift FindOpenByCashier(int cashierId) => Open is { IsOpen: true } && Open.CashierId == cashierId ? Open : null;
    public void Add(Shift shift) => Open = shift;
    public void Close(Shift shift) { }
    public decimal GetCashSales(int shiftId) => CashSales;
}

/// <summary>Đứng thay phân hệ Kho (TV2): ghi lại sự kiện, hoặc giả lập thiếu nguyên liệu.</summary>
internal class FakeStockHandler : IOrderPaidHandler
{
    public bool OutOfStock { get; set; }
    public List<OrderPaidEvent> Received { get; } = new();

    public void OnOrderPaid(OrderPaidEvent e, IInventoryUnitOfWork unitOfWork)
    {
        if (OutOfStock) throw new InsufficientStockException("Hạt cà phê", 0, 18);
        Received.Add(e);
    }
}

/// <summary>Giao dịch giả: không có CSDL, chỉ ghi lại đơn đã thêm và việc Commit.</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork, IUnitOfWorkFactory, IOrderWriter
{
    public bool Committed { get; private set; }

    public IUnitOfWork Begin() => this;
    public void Commit() => Committed = true;
    public void Dispose() { }

    public IOrderWriter Orders => this;
    public void Add(Order order) => order.Id = 1;
    public OrderState FindState(int orderId) => null;
    public void MarkCancelled(int orderId, string reason, DateTime cancelledAt) { }

    // Bán hàng không được dùng phần của Kho: gọi tới là test đỏ.
    public IIngredientRepository Ingredients => throw new NotSupportedException();
    public ISupplierRepository Suppliers => throw new NotSupportedException();
    public IRecipeRepository Recipes => throw new NotSupportedException();
    public IStockRepository Stock => throw new NotSupportedException();
    public IReceiptRepository Receipts => throw new NotSupportedException();
}
