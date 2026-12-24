using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.BanHang;

// Các cổng truy cập dữ liệu của phân hệ Bán hàng. Domain chỉ biết interface; tầng Data cài đặt (đảo ngược phụ thuộc).

public interface IBranchRepository
{
    IReadOnlyList<Branch> GetAll();
}

public interface IUserRepository
{
    User FindByUsername(string username);
    IReadOnlyList<User> GetAll();
    void Add(User user);
    void Update(int id, string fullName, int roleId, int branchId, bool isActive);
    void SetPassword(int id, string passwordHash);
}

public interface IProductRepository
{
    IReadOnlyList<Category> GetCategories();
    /// <summary>Lọc theo nhóm và tên; tham số null hoặc rỗng nghĩa là không lọc.</summary>
    IReadOnlyList<Product> Search(int? categoryId, string keyword, bool activeOnly);
    void Add(Product product);
    void Update(Product product);
    void AddSize(ProductSize size);
    void UpdateSize(ProductSize size);
}

public interface IPromotionRepository
{
    IReadOnlyList<Promotion> GetValidOn(DateTime date);
    IReadOnlyList<Promotion> GetAll();
    void Add(Promotion promotion);
    void Update(Promotion promotion);
}

public interface IShiftRepository
{
    Shift FindOpenByCashier(int cashierId);
    void Add(Shift shift);
    void Close(Shift shift);
    /// <summary>Tổng tiền mặt của các đơn đã thanh toán (chưa hủy) trong ca.</summary>
    decimal GetCashSales(int shiftId);
}

/// <summary>Ghi đơn hàng trong một giao dịch.</summary>
public interface IOrderWriter
{
    /// <summary>Lưu đơn, các dòng hàng, thanh toán; gán Id cho đơn.</summary>
    void Add(Order order);
    /// <summary>Trạng thái của đơn; null nếu không có đơn này.</summary>
    OrderState FindState(int orderId);
    void MarkCancelled(int orderId, string reason, DateTime cancelledAt);
}

public sealed record OrderState(OrderStatus Status, bool IsShiftOpen);

/// <summary>Truy vấn chỉ đọc cho form hóa đơn.</summary>
public interface IOrderQuery
{
    IReadOnlyList<OrderListItem> Search(int? branchId, DateTime from, DateTime toExclusive, OrderStatus? status);
    IReadOnlyList<OrderLineView> GetLines(int orderId);
}

public sealed record OrderListItem(int Id, string CashierName, OrderStatus Status, decimal Total, decimal Discount,
    DateTime PaidAt, PaymentMethod Method, string CancelReason);

public sealed record OrderLineView(string ProductName, string SizeName, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Nguồn dữ liệu cho báo cáo bán hàng, đồng thời cung cấp doanh thu cho báo cáo lãi gộp của Kho.</summary>
public interface ISalesReportSource : IRevenueSource
{
    IReadOnlyList<DailyRevenueRow> GetDailyRevenue(int branchId, DateTime from, DateTime toExclusive);
    IReadOnlyList<TopProductRow> GetTopProducts(int branchId, DateTime from, DateTime toExclusive);
}

public sealed record DailyRevenueRow(DateTime Date, int Orders, decimal Gross, decimal Discount, decimal Revenue,
    decimal Cash, decimal Transfer);

public sealed record TopProductRow(string ProductName, int Quantity, decimal Revenue);
