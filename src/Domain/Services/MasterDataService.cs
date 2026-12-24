using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.Domain.Services;

/// <summary>Quản trị người dùng, món, khách hàng, khuyến mãi và tra cứu hóa đơn của phân hệ Bán hàng.</summary>
public class MasterDataService
{
    private readonly IUserRepository _users;
    private readonly ICustomerRepository _customers;
    private readonly IPromotionRepository _promotions;
    private readonly IBranchRepository _branches;
    private readonly IOrderQuery _orders;
    private readonly IProductRepository _products;

    public MasterDataService(IUserRepository users, ICustomerRepository customers, IPromotionRepository promotions,
        IBranchRepository branches, IOrderQuery orders, IProductRepository products)
    {
        _users = users;
        _customers = customers;
        _promotions = promotions;
        _branches = branches;
        _orders = orders;
        _products = products;
    }

    public IReadOnlyList<Branch> GetBranches() => _branches.GetAll();

    // ---------------------------------------------------------------- người dùng

    public IReadOnlyList<User> GetUsers(User admin)
    {
        admin.Demand(Permission.ManageCatalog);
        return _users.GetAll();
    }

    /// <summary>Mật khẩu tối thiểu 8 ký tự, có cả chữ và số.</summary>
    public static void ValidatePassword(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ValidationException("Mật khẩu tối thiểu 8 ký tự, gồm cả chữ và số.");
    }

    public void CreateUser(User admin, string username, string fullName, string password, Role role, int branchId)
    {
        admin.Demand(Permission.ManageCatalog);
        if (string.IsNullOrWhiteSpace(fullName)) throw new ValidationException("Họ tên không được để trống.");
        ValidatePassword(password);
        if (_users.FindByUsername(username?.Trim() ?? "") != null)
            throw new ValidationException("Tên đăng nhập đã tồn tại.");
        _users.Add(new User(0, username, fullName.Trim(), PasswordHasher.Hash(password), role, branchId));
    }

    public void UpdateUser(User admin, User target, string fullName, Role role, int branchId, bool isActive)
    {
        admin.Demand(Permission.ManageCatalog);
        if (string.IsNullOrWhiteSpace(fullName)) throw new ValidationException("Họ tên không được để trống.");
        if (target.Id == admin.Id && (!isActive || role != admin.Role))
            throw new ValidationException("Không thể tự khóa hoặc tự đổi vai trò của chính mình.");
        _users.Update(target.Id, fullName.Trim(), role.Id, branchId, isActive);
    }

    public void ResetPassword(User admin, User target, string newPassword)
    {
        admin.Demand(Permission.ManageCatalog);
        ValidatePassword(newPassword);
        _users.SetPassword(target.Id, PasswordHasher.Hash(newPassword));
    }

    // ---------------------------------------------------------------- khách hàng

    public IReadOnlyList<Customer> SearchCustomers(User user, string keyword)
    {
        user.Demand(Permission.Sell);
        return _customers.Search(keyword);
    }

    public void SaveCustomer(User user, Customer customer)
    {
        user.Demand(Permission.Sell);
        var sameNumber = _customers.FindByPhone(customer.Phone);
        if (sameNumber != null && sameNumber.Id != customer.Id)
            throw new ValidationException("Số điện thoại này đã thuộc về khách hàng khác.");
        if (customer.Id == 0) _customers.Add(customer);
        else _customers.Update(customer);
    }

    public IReadOnlyList<OrderListItem> GetCustomerOrders(User user, int customerId)
    {
        user.Demand(Permission.Sell);
        return _orders.GetByCustomer(customerId);
    }

    // ---------------------------------------------------------------- thực đơn

    public void SaveProduct(User admin, Product product)
    {
        admin.Demand(Permission.ManageCatalog);
        if (product.Id == 0) _products.Add(product);
        else _products.Update(product);
    }

    public void SaveSize(User admin, ProductSize size)
    {
        admin.Demand(Permission.ManageCatalog);
        if (size.Id == 0) _products.AddSize(size);
        else _products.UpdateSize(size);
    }

    // ---------------------------------------------------------------- khuyến mãi

    public IReadOnlyList<Promotion> GetPromotions(User admin)
    {
        admin.Demand(Permission.ManageCatalog);
        return _promotions.GetAll();
    }

    public void SavePromotion(User admin, Promotion promotion)
    {
        admin.Demand(Permission.ManageCatalog);
        if (promotion.Id == 0) _promotions.Add(promotion);
        else _promotions.Update(promotion);
    }

    // ---------------------------------------------------------------- hóa đơn

    public IReadOnlyList<OrderListItem> SearchOrders(User user, int? branchId, DateTime from, DateTime to, OrderStatus? status)
    {
        user.Demand(Permission.Sell);
        // Thu ngân chỉ xem hóa đơn của chi nhánh mình.
        var branch = user.Role == Role.Manager ? branchId : user.BranchId;
        return _orders.Search(branch, from.Date, to.Date.AddDays(1), status);
    }

    public IReadOnlyList<OrderLineView> GetOrderLines(User user, int orderId)
    {
        user.Demand(Permission.Sell);
        return _orders.GetLines(orderId);
    }

    public bool IsShiftOpen(int shiftId) => _orders.IsShiftOpen(shiftId);
}
