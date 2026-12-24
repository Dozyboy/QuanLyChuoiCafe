using System.Globalization;
using Microsoft.Data.Sqlite;
using QuanLyChuoiCafe.Domain.BanHang;
using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Data;

// Repository của phân hệ Bán hàng. Mỗi hàm tự mở và đóng kết nối vì không cần giao dịch chung.

public class BranchRepository : IBranchRepository
{
    private readonly SqliteDatabase _db;
    public BranchRepository(SqliteDatabase db) => _db = db;

    public IReadOnlyList<Branch> GetAll()
    {
        using var connection = _db.Open();
        return connection.Command(null, "SELECT id, name, address FROM branches ORDER BY id")
            .ReadAll(r => new Branch(r.GetInt32(0), r.GetString(1), r.GetString(2)));
    }
}

public class UserRepository : IUserRepository
{
    private const string Select = "SELECT id, username, full_name, password_hash, role_id, branch_id, is_active FROM users ";

    private readonly SqliteDatabase _db;
    public UserRepository(SqliteDatabase db) => _db = db;

    private static User Read(SqliteDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3),
        Role.FromId(r.GetInt32(4)), r.GetInt32(5), r.GetBoolean(6));

    public User FindByUsername(string username)
    {
        using var connection = _db.Open();
        return connection.Command(null, Select + "WHERE username = $u", ("$u", username)).ReadAll(Read).FirstOrDefault();
    }

    public IReadOnlyList<User> GetAll()
    {
        using var connection = _db.Open();
        return connection.Command(null, Select + "ORDER BY role_id, username").ReadAll(Read);
    }

    public void Add(User user)
    {
        using var connection = _db.Open();
        connection.Command(null,
            "INSERT INTO users (username, full_name, password_hash, role_id, branch_id, is_active) VALUES ($u, $n, $h, $r, $b, $a)",
            ("$u", user.Username), ("$n", user.FullName), ("$h", user.PasswordHash), ("$r", user.Role.Id),
            ("$b", user.BranchId), ("$a", user.IsActive)).Execute("Tên đăng nhập đã tồn tại.");
    }

    public void Update(int id, string fullName, int roleId, int branchId, bool isActive)
    {
        using var connection = _db.Open();
        connection.Command(null, "UPDATE users SET full_name = $n, role_id = $r, branch_id = $b, is_active = $a WHERE id = $id",
            ("$n", fullName), ("$r", roleId), ("$b", branchId), ("$a", isActive), ("$id", id)).Execute();
    }

    public void SetPassword(int id, string passwordHash)
    {
        using var connection = _db.Open();
        connection.Command(null, "UPDATE users SET password_hash = $h WHERE id = $id", ("$h", passwordHash), ("$id", id)).Execute();
    }
}

public class ProductRepository : IProductRepository
{
    private readonly SqliteDatabase _db;
    public ProductRepository(SqliteDatabase db) => _db = db;

    public IReadOnlyList<Category> GetCategories()
    {
        using var connection = _db.Open();
        return connection.Command(null, "SELECT id, name FROM categories ORDER BY id")
            .ReadAll(r => new Category(r.GetInt32(0), r.GetString(1)));
    }

    public IReadOnlyList<Product> Search(int? categoryId, string keyword, bool activeOnly)
    {
        using var connection = _db.Open();
        // Hai truy vấn (món, size) rồi ghép trong bộ nhớ, không truy vấn lặp theo từng món (N+1).
        var sizes = connection.Command(null, "SELECT id, product_id, name, price FROM product_sizes ORDER BY price")
            .ReadAll(r => new ProductSize(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetInt64(3)))
            .ToLookup(s => s.ProductId);
        var products = connection.Command(null, @"
                SELECT id, name, category_id, is_active FROM products
                WHERE ($category IS NULL OR category_id = $category) AND ($activeOnly = 0 OR is_active = 1)
                ORDER BY category_id, id", ("$category", categoryId), ("$activeOnly", activeOnly))
            .ReadAll(r => new Product(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetBoolean(3)));

        // Lọc tên ở C# để không phân biệt hoa thường tiếng Việt.
        var key = (keyword ?? "").Trim();
        var result = products.Where(p => p.Name.Contains(key, StringComparison.CurrentCultureIgnoreCase)).ToList();
        foreach (var product in result)
        foreach (var size in sizes[product.Id]) product.AddSize(size);
        return result;
    }

    public void Add(Product product)
    {
        using var connection = _db.Open();
        product.Id = connection.Command(null, "INSERT INTO products (name, category_id, is_active) VALUES ($n, $c, $a)",
            ("$n", product.Name), ("$c", product.CategoryId), ("$a", product.IsActive)).Insert($"Đã có món tên \"{product.Name}\".");
    }

    public void Update(Product product)
    {
        using var connection = _db.Open();
        connection.Command(null, "UPDATE products SET name = $n, category_id = $c, is_active = $a WHERE id = $id",
            ("$n", product.Name), ("$c", product.CategoryId), ("$a", product.IsActive), ("$id", product.Id))
            .Execute($"Đã có món tên \"{product.Name}\".");
    }

    public void AddSize(ProductSize size)
    {
        using var connection = _db.Open();
        size.Id = connection.Command(null, "INSERT INTO product_sizes (product_id, name, price) VALUES ($p, $n, $price)",
            ("$p", size.ProductId), ("$n", size.Name), ("$price", (long)size.Price)).Insert($"Món này đã có size \"{size.Name}\".");
    }

    public void UpdateSize(ProductSize size)
    {
        using var connection = _db.Open();
        connection.Command(null, "UPDATE product_sizes SET name = $n, price = $price WHERE id = $id",
            ("$n", size.Name), ("$price", (long)size.Price), ("$id", size.Id)).Execute($"Món này đã có size \"{size.Name}\".");
    }
}

public class PromotionRepository : IPromotionRepository
{
    private const string DateFormat = "yyyy-MM-dd";

    private readonly SqliteDatabase _db;
    public PromotionRepository(SqliteDatabase db) => _db = db;

    public IReadOnlyList<Promotion> GetAll()
    {
        using var connection = _db.Open();
        return connection.Command(null, "SELECT id, name, type, value, min_order, date_from, date_to FROM promotions ORDER BY id")
            .ReadAll(r => new Promotion(r.GetInt32(0), r.GetString(1), (PromotionType)r.GetInt32(2), r.GetInt64(3), r.GetInt64(4),
                ToDate(r.GetString(5)), ToDate(r.GetString(6))));
    }

    public IReadOnlyList<Promotion> GetValidOn(DateTime date) => GetAll().Where(p => p.IsValidOn(date)).ToList();

    public void Add(Promotion promotion)
    {
        using var connection = _db.Open();
        promotion.Id = connection.Command(null, @"
            INSERT INTO promotions (name, type, value, min_order, date_from, date_to) VALUES ($n, $t, $v, $m, $f, $to)",
            Values(promotion)).Insert($"Đã có khuyến mãi tên \"{promotion.Name}\".");
    }

    public void Update(Promotion promotion)
    {
        using var connection = _db.Open();
        connection.Command(null, @"
            UPDATE promotions SET name = $n, type = $t, value = $v, min_order = $m, date_from = $f, date_to = $to WHERE id = $id",
            Values(promotion)).Execute($"Đã có khuyến mãi tên \"{promotion.Name}\".");
    }

    private static (string, object)[] Values(Promotion p) => new (string, object)[]
    {
        ("$n", p.Name), ("$t", (int)p.Type), ("$v", (long)p.Value), ("$m", (long)p.MinOrder),
        ("$f", p.From.ToString(DateFormat)), ("$to", p.To.ToString(DateFormat)), ("$id", p.Id)
    };

    private static DateTime ToDate(string text) => DateTime.ParseExact(text, DateFormat, CultureInfo.InvariantCulture);
}

public class ShiftRepository : IShiftRepository
{
    private readonly SqliteDatabase _db;
    public ShiftRepository(SqliteDatabase db) => _db = db;

    public Shift FindOpenByCashier(int cashierId)
    {
        using var connection = _db.Open();
        return connection.Command(null, @"
                SELECT id, branch_id, cashier_id, opened_at, opening_cash FROM shifts
                WHERE cashier_id = $c AND closed_at IS NULL", ("$c", cashierId))
            .ReadAll(r => new Shift(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2),
                SqliteDatabase.ToDateTime(r.GetString(3)), r.GetInt64(4)))
            .FirstOrDefault();
    }

    public void Add(Shift shift)
    {
        using var connection = _db.Open();
        shift.Id = connection.Command(null,
            "INSERT INTO shifts (branch_id, cashier_id, opened_at, opening_cash) VALUES ($b, $c, $o, $cash)",
            ("$b", shift.BranchId), ("$c", shift.CashierId), ("$o", SqliteDatabase.ToText(shift.OpenedAt)),
            ("$cash", (long)shift.OpeningCash)).Insert("Bạn đang có một ca chưa đóng.");
    }

    public void Close(Shift shift)
    {
        using var connection = _db.Open();
        connection.Command(null, "UPDATE shifts SET closed_at = $at, counted_cash = $cash WHERE id = $id",
            ("$at", SqliteDatabase.ToText(shift.ClosedAt.Value)), ("$cash", (long)shift.CountedCash.Value),
            ("$id", shift.Id)).Execute();
    }

    public decimal GetCashSales(int shiftId)
    {
        using var connection = _db.Open();
        using var command = connection.Command(null, @"
            SELECT COALESCE(SUM(p.amount_due), 0) FROM payments p JOIN orders o ON o.id = p.order_id
            WHERE o.shift_id = $s AND o.status = $paid AND p.method = $cash",
            ("$s", shiftId), ("$paid", (int)OrderStatus.Paid), ("$cash", (int)PaymentMethod.Cash));
        return Convert.ToInt64(command.ExecuteScalar());
    }
}

/// <summary>Ghi đơn hàng; dùng chung kết nối và giao dịch với phần trừ kho.</summary>
internal class OrderWriter : IOrderWriter
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public OrderWriter(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public void Add(Order order)
    {
        order.Id = _c.Command(_t, @"INSERT INTO orders (shift_id, status, discount_name, discount)
                                    VALUES ($shift, $status, $discountName, $discount)",
            ("$shift", order.ShiftId), ("$status", (int)order.Status), ("$discountName", order.DiscountName),
            ("$discount", (long)order.DiscountAmount)).Insert();

        foreach (var line in order.Lines)
            _c.Command(_t, @"INSERT INTO order_lines (order_id, product_size_id, unit_price, quantity)
                             VALUES ($order, $size, $price, $quantity)",
                ("$order", order.Id), ("$size", line.ProductSizeId), ("$price", (long)line.UnitPrice),
                ("$quantity", line.Quantity)).Execute();

        var payment = order.Payment;
        _c.Command(_t, @"INSERT INTO payments (order_id, method, amount_due, amount_received, paid_at)
                         VALUES ($order, $method, $due, $received, $at)",
            ("$order", order.Id), ("$method", (int)payment.Method), ("$due", (long)payment.AmountDue),
            ("$received", (long)payment.AmountReceived), ("$at", SqliteDatabase.ToText(payment.PaidAt))).Execute();
    }

    public OrderState FindState(int orderId) =>
        _c.Command(_t, @"SELECT o.status, s.closed_at IS NULL FROM orders o JOIN shifts s ON s.id = o.shift_id
                         WHERE o.id = $id", ("$id", orderId))
            .ReadAll(r => new OrderState((OrderStatus)r.GetInt32(0), r.GetBoolean(1))).FirstOrDefault();

    public void MarkCancelled(int orderId, string reason, DateTime cancelledAt) =>
        _c.Command(_t, "UPDATE orders SET status = $status, cancel_reason = $reason, cancelled_at = $at WHERE id = $id",
            ("$status", (int)OrderStatus.Cancelled), ("$reason", reason),
            ("$at", SqliteDatabase.ToText(cancelledAt)), ("$id", orderId)).Execute();
}
