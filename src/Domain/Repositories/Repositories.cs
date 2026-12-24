using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.Domain.Repositories;

// Các cổng truy cập dữ liệu. Domain chỉ biết giao diện; tầng Data cài đặt (đảo ngược phụ thuộc).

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

public interface ICustomerRepository
{
    Customer FindByPhone(string phone);
    Customer Find(int id);
    IReadOnlyList<Customer> Search(string keyword);
    void Add(Customer customer);
    void Update(Customer customer);
}

public interface IShiftRepository
{
    Shift FindOpenByCashier(int cashierId);
    void Add(Shift shift);
    void Close(Shift shift);
    /// <summary>Tổng tiền mặt của các đơn đã thanh toán (chưa hủy) trong ca.</summary>
    decimal GetCashSales(int shiftId);
}

public interface IOrderWriter
{
    /// <summary>Lưu đơn, các dòng hàng, thanh toán; gán Id cho đơn.</summary>
    void Add(Order order);
    OrderSummary FindSummary(int orderId);
    void MarkCancelled(int orderId, string reason, DateTime cancelledAt);
    void AddCustomerPoints(int customerId, int points);
}

public sealed record OrderSummary(int Id, int BranchId, int ShiftId, bool IsShiftOpen, int? CustomerId, OrderStatus Status,
    decimal Total, IReadOnlyList<Events.SoldItem> Items);

/// <summary>Một giao dịch CSDL: không gọi Commit thì mọi thay đổi bị hoàn tác khi Dispose.</summary>
public interface IUnitOfWork : IDisposable, IServiceProvider
{
    IOrderWriter Orders { get; }
    void Commit();
}

public interface IUnitOfWorkFactory
{
    IUnitOfWork Begin();
}

public static class UnitOfWorkExtensions
{
    /// <summary>
    /// Lấy một repository gắn với CÙNG giao dịch của đơn hàng (ví dụ phân hệ Kho ghi nhật ký kho cùng giao dịch).
    /// Bên nhận sự kiện chỉ biết interface, không cần biết CSDL cụ thể.
    /// </summary>
    public static T GetRequiredService<T>(this IUnitOfWork unitOfWork) where T : class =>
        unitOfWork.GetService(typeof(T)) as T
        ?? throw new InvalidOperationException($"Giao dịch hiện tại không cung cấp {typeof(T).Name}.");
}
