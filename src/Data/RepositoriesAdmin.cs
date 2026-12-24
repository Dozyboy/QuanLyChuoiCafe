using Microsoft.Data.Sqlite;
using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.Data;

// Phần quản trị (thêm, sửa, liệt kê) của các repository phân hệ Bán hàng.

public partial class UserRepository
{
    private const string Columns = "id, username, full_name, password_hash, role_id, branch_id, is_active";

    private static User Read(SqliteDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3),
        Role.FromId(r.GetInt32(4)), r.GetInt32(5), r.GetBoolean(6));

    public IReadOnlyList<User> GetAll()
    {
        using var connection = _db.Open();
        return connection.Command(null, $"SELECT {Columns} FROM users ORDER BY role_id, username").ReadAll(Read);
    }

    public void Add(User user) => Db.Guard(() =>
    {
        using var connection = _db.Open();
        using var command = connection.Command(null,
            "INSERT INTO users (username, full_name, password_hash, role_id, branch_id, is_active) VALUES ($u, $n, $h, $r, $b, $a)",
            ("$u", user.Username), ("$n", user.FullName), ("$h", user.PasswordHash), ("$r", user.Role.Id),
            ("$b", user.BranchId), ("$a", user.IsActive ? 1 : 0));
        return command.ExecuteNonQuery();
    }, "Tên đăng nhập đã tồn tại.");

    public void Update(int id, string fullName, int roleId, int branchId, bool isActive)
    {
        using var connection = _db.Open();
        using var command = connection.Command(null,
            "UPDATE users SET full_name = $n, role_id = $r, branch_id = $b, is_active = $a WHERE id = $id",
            ("$n", fullName), ("$r", roleId), ("$b", branchId), ("$a", isActive ? 1 : 0), ("$id", id));
        command.ExecuteNonQuery();
    }

    public void SetPassword(int id, string passwordHash)
    {
        using var connection = _db.Open();
        using var command = connection.Command(null, "UPDATE users SET password_hash = $h WHERE id = $id",
            ("$h", passwordHash), ("$id", id));
        command.ExecuteNonQuery();
    }
}

public partial class CustomerRepository
{
    public Customer Find(int id)
    {
        using var connection = _db.Open();
        return connection.Command(null, "SELECT id, name, phone, points FROM customers WHERE id = $id", ("$id", id))
            .ReadAll(r => new Customer(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3))).FirstOrDefault();
    }

    public IReadOnlyList<Customer> Search(string keyword)
    {
        using var connection = _db.Open();
        var all = connection.Command(null, "SELECT id, name, phone, points FROM customers ORDER BY name")
            .ReadAll(r => new Customer(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3)));
        if (string.IsNullOrWhiteSpace(keyword)) return all;
        var key = keyword.Trim();
        return all.Where(c => c.Name.Contains(key, StringComparison.CurrentCultureIgnoreCase) || c.Phone.Contains(key)).ToList();
    }

    public void Add(Customer customer) => customer.Id = Db.Guard(() =>
    {
        using var connection = _db.Open();
        using var command = connection.Command(null,
            "INSERT INTO customers (name, phone, points) VALUES ($n, $p, $pts); SELECT last_insert_rowid();",
            ("$n", customer.Name), ("$p", customer.Phone), ("$pts", customer.Points));
        return Convert.ToInt32(command.ExecuteScalar());
    }, "Số điện thoại này đã thuộc về khách hàng khác.");

    public void Update(Customer customer) => Db.Guard(() =>
    {
        using var connection = _db.Open();
        using var command = connection.Command(null, "UPDATE customers SET name = $n, phone = $p WHERE id = $id",
            ("$n", customer.Name), ("$p", customer.Phone), ("$id", customer.Id));
        return command.ExecuteNonQuery();
    }, "Số điện thoại này đã thuộc về khách hàng khác.");
}

public partial class PromotionRepository
{
    private static Promotion Read(SqliteDataReader r) => new(r.GetInt32(0), r.GetString(1), (PromotionType)r.GetInt32(2),
        r.GetInt64(3), r.GetInt64(4), DateTime.Parse(r.GetString(5)), DateTime.Parse(r.GetString(6)));

    public IReadOnlyList<Promotion> GetAll()
    {
        using var connection = _db.Open();
        return connection.Command(null,
            "SELECT id, name, type, value, min_order, date_from, date_to FROM promotions ORDER BY id").ReadAll(Read);
    }

    public void Add(Promotion promotion) => promotion.Id = Db.Guard(() =>
    {
        using var connection = _db.Open();
        using var command = connection.Command(null, @"
            INSERT INTO promotions (name, type, value, min_order, date_from, date_to) VALUES ($n, $t, $v, $m, $f, $to);
            SELECT last_insert_rowid();",
            ("$n", promotion.Name), ("$t", (int)promotion.Type), ("$v", (long)promotion.Value),
            ("$m", (long)promotion.MinOrder), ("$f", promotion.From.ToString("yyyy-MM-dd")),
            ("$to", promotion.To.ToString("yyyy-MM-dd")));
        return Convert.ToInt32(command.ExecuteScalar());
    }, $"Đã có khuyến mãi tên \"{promotion.Name}\".");

    public void Update(Promotion promotion) => Db.Guard(() =>
    {
        using var connection = _db.Open();
        using var command = connection.Command(null, @"
            UPDATE promotions SET name = $n, type = $t, value = $v, min_order = $m, date_from = $f, date_to = $to WHERE id = $id",
            ("$n", promotion.Name), ("$t", (int)promotion.Type), ("$v", (long)promotion.Value),
            ("$m", (long)promotion.MinOrder), ("$f", promotion.From.ToString("yyyy-MM-dd")),
            ("$to", promotion.To.ToString("yyyy-MM-dd")), ("$id", promotion.Id));
        return command.ExecuteNonQuery();
    }, $"Đã có khuyến mãi tên \"{promotion.Name}\".");
}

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
