using Microsoft.Data.Sqlite;
using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.Data;

internal static class Db
{
    public static decimal Dec(SqliteDataReader r, int i) => Math.Round((decimal)r.GetDouble(i), 3);
    public static decimal? DecOrNull(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : Dec(r, i);
    public static object Real(decimal value) => (double)value;
    public static object Real(decimal? value) => value == null ? null : (double)value.Value;
    public static DateTime? DateOrNull(SqliteDataReader r, int i) =>
        r.IsDBNull(i) ? null : SqliteDatabase.ToDateTime(r.GetString(i));
    public static object Text(DateTime? value) => value == null ? null : SqliteDatabase.ToText(value.Value);

    /// <summary>Tạo mệnh đề IN có tham số ($p0, $p1...) cho danh sách mã.</summary>
    public static string In(IEnumerable<int> ids, List<(string, object)> parameters)
    {
        var names = new List<string>();
        foreach (var id in ids)
        {
            var name = "$p" + parameters.Count;
            parameters.Add((name, id));
            names.Add(name);
        }
        return "(" + string.Join(",", names) + ")";
    }

    /// <summary>Chuyển lỗi vi phạm ràng buộc của SQLite thành lỗi nghiệp vụ dễ đọc.</summary>
    public static T Guard<T>(Func<T> action, string duplicateMessage)
    {
        const int constraintViolation = 19;
        try
        {
            return action();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == constraintViolation)
        {
            throw new ValidationException(duplicateMessage);
        }
    }
}

public class IngredientRepository : IIngredientRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public IngredientRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public IReadOnlyList<Ingredient> GetAll() =>
        _c.Command(_t, "SELECT id, name, unit, min_stock FROM ingredients ORDER BY name")
            .ReadAll(r => new Ingredient(r.GetInt32(0), r.GetString(1), r.GetString(2), Db.Dec(r, 3)));

    public Ingredient Find(int id) =>
        _c.Command(_t, "SELECT id, name, unit, min_stock FROM ingredients WHERE id = $id", ("$id", id))
            .ReadAll(r => new Ingredient(r.GetInt32(0), r.GetString(1), r.GetString(2), Db.Dec(r, 3)))
            .FirstOrDefault();

    public void Add(Ingredient ingredient) => ingredient.Id = Db.Guard(() =>
    {
        using var command = _c.Command(_t,
            "INSERT INTO ingredients (name, unit, min_stock) VALUES ($n, $u, $m); SELECT last_insert_rowid();",
            ("$n", ingredient.Name), ("$u", ingredient.Unit), ("$m", Db.Real(ingredient.MinStock)));
        return Convert.ToInt32(command.ExecuteScalar());
    }, $"Đã có nguyên liệu tên \"{ingredient.Name}\".");

    public void Update(Ingredient ingredient) => Db.Guard(() =>
    {
        using var command = _c.Command(_t, "UPDATE ingredients SET name = $n, unit = $u, min_stock = $m WHERE id = $id",
            ("$n", ingredient.Name), ("$u", ingredient.Unit), ("$m", Db.Real(ingredient.MinStock)), ("$id", ingredient.Id));
        return command.ExecuteNonQuery();
    }, $"Đã có nguyên liệu tên \"{ingredient.Name}\".");
}

public class SupplierRepository : ISupplierRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public SupplierRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public IReadOnlyList<Supplier> GetAll() =>
        _c.Command(_t, "SELECT id, name, phone, address FROM suppliers ORDER BY name")
            .ReadAll(r => new Supplier(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3)));

    public void Add(Supplier supplier) => supplier.Id = Db.Guard(() =>
    {
        using var command = _c.Command(_t,
            "INSERT INTO suppliers (name, phone, address) VALUES ($n, $p, $a); SELECT last_insert_rowid();",
            ("$n", supplier.Name), ("$p", supplier.Phone), ("$a", supplier.Address));
        return Convert.ToInt32(command.ExecuteScalar());
    }, $"Đã có nhà cung cấp tên \"{supplier.Name}\".");

    public void Update(Supplier supplier) => Db.Guard(() =>
    {
        using var command = _c.Command(_t, "UPDATE suppliers SET name = $n, phone = $p, address = $a WHERE id = $id",
            ("$n", supplier.Name), ("$p", supplier.Phone), ("$a", supplier.Address), ("$id", supplier.Id));
        return command.ExecuteNonQuery();
    }, $"Đã có nhà cung cấp tên \"{supplier.Name}\".");

    public IReadOnlyList<SupplierIngredient> GetPrices(int supplierId) =>
        _c.Command(_t, "SELECT supplier_id, ingredient_id, price FROM supplier_ingredients WHERE supplier_id = $s ORDER BY ingredient_id",
                ("$s", supplierId))
            .ReadAll(r => new SupplierIngredient(r.GetInt32(0), r.GetInt32(1), Db.Dec(r, 2)));

    public void SetPrice(SupplierIngredient price)
    {
        using var command = _c.Command(_t, @"
            INSERT INTO supplier_ingredients (supplier_id, ingredient_id, price) VALUES ($s, $i, $p)
            ON CONFLICT (supplier_id, ingredient_id) DO UPDATE SET price = excluded.price",
            ("$s", price.SupplierId), ("$i", price.IngredientId), ("$p", Db.Real(price.Price)));
        command.ExecuteNonQuery();
    }

    public void RemovePrice(int supplierId, int ingredientId)
    {
        using var command = _c.Command(_t, "DELETE FROM supplier_ingredients WHERE supplier_id = $s AND ingredient_id = $i",
            ("$s", supplierId), ("$i", ingredientId));
        command.ExecuteNonQuery();
    }
}

public class RecipeRepository : IRecipeRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public RecipeRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public Recipe Find(int productSizeId) => FindMany(new[] { productSizeId }).GetValueOrDefault(productSizeId);

    public IReadOnlyDictionary<int, Recipe> FindMany(IEnumerable<int> productSizeIds)
    {
        var ids = productSizeIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<int, Recipe>();

        // Một truy vấn cho tất cả size (không N+1), mã được truyền bằng tham số.
        var parameters = new List<(string, object)>();
        var inClause = Db.In(ids, parameters);
        var rows = _c.Command(_t, $@"SELECT product_size_id, ingredient_id, quantity FROM recipe_lines
                                     WHERE product_size_id IN {inClause} ORDER BY product_size_id, ingredient_id", parameters.ToArray())
            .ReadAll(r => (SizeId: r.GetInt32(0), Line: new RecipeLine(r.GetInt32(1), Db.Dec(r, 2))));
        return rows.GroupBy(x => x.SizeId).ToDictionary(g => g.Key, g => new Recipe(g.Key, g.Select(x => x.Line)));
    }

    public IReadOnlyDictionary<int, int> CountLines() =>
        _c.Command(_t, "SELECT product_size_id, COUNT(*) FROM recipe_lines GROUP BY product_size_id")
            .ReadAll(r => (r.GetInt32(0), r.GetInt32(1)))
            .ToDictionary(x => x.Item1, x => x.Item2);

    public void Save(Recipe recipe)
    {
        _c.Command(_t, "DELETE FROM recipe_lines WHERE product_size_id = $s", ("$s", recipe.ProductSizeId)).ExecuteNonQuery();
        foreach (var line in recipe.Lines)
        {
            _c.Command(_t, "INSERT INTO recipe_lines (product_size_id, ingredient_id, quantity) VALUES ($s, $i, $q)",
                ("$s", recipe.ProductSizeId), ("$i", line.IngredientId), ("$q", Db.Real(line.Quantity))).ExecuteNonQuery();
        }
    }
}

public class StockRepository : IStockRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public StockRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public StockLevel Find(int branchId, int ingredientId) =>
        _c.Command(_t, "SELECT branch_id, ingredient_id, quantity, avg_cost FROM stock_levels WHERE branch_id = $b AND ingredient_id = $i",
                ("$b", branchId), ("$i", ingredientId))
            .ReadAll(ReadLevel).FirstOrDefault();

    public IReadOnlyList<StockLevel> GetLevels(int branchId) =>
        _c.Command(_t, "SELECT branch_id, ingredient_id, quantity, avg_cost FROM stock_levels WHERE branch_id = $b",
                ("$b", branchId))
            .ReadAll(ReadLevel);

    private static StockLevel ReadLevel(SqliteDataReader r) =>
        new(r.GetInt32(0), r.GetInt32(1), Db.Dec(r, 2), (decimal)r.GetDouble(3));

    public void Save(StockLevel level)
    {
        using var command = _c.Command(_t, @"
            INSERT INTO stock_levels (branch_id, ingredient_id, quantity, avg_cost) VALUES ($b, $i, $q, $c)
            ON CONFLICT (branch_id, ingredient_id) DO UPDATE SET quantity = excluded.quantity, avg_cost = excluded.avg_cost",
            ("$b", level.BranchId), ("$i", level.IngredientId), ("$q", Db.Real(level.Quantity)), ("$c", Db.Real(level.AvgCost)));
        command.ExecuteNonQuery();
    }

    public void AddMovement(StockMovement m)
    {
        using var command = _c.Command(_t, @"
            INSERT INTO stock_movements (branch_id, ingredient_id, type, amount, delta, unit_cost, created_at, ref_id, note)
            VALUES ($b, $i, $type, $a, $d, $c, $at, $ref, $note); SELECT last_insert_rowid();",
            ("$b", m.BranchId), ("$i", m.IngredientId), ("$type", (int)m.Type), ("$a", Db.Real(m.Amount)),
            ("$d", Db.Real(m.Delta)), ("$c", Db.Real(m.UnitCost)), ("$at", SqliteDatabase.ToText(m.CreatedAt)),
            ("$ref", m.RefId), ("$note", m.Note));
        m.Id = Convert.ToInt32(command.ExecuteScalar());
    }

    private const string SelectMovements =
        "SELECT id, branch_id, ingredient_id, type, amount, delta, unit_cost, created_at, ref_id, note FROM stock_movements ";

    public IReadOnlyList<StockMovement> GetMovements(int branchId, DateTime from, DateTime toExclusive) =>
        _c.Command(_t, SelectMovements + "WHERE branch_id = $b AND created_at >= $from AND created_at < $to ORDER BY id",
                ("$b", branchId), ("$from", SqliteDatabase.ToText(from)), ("$to", SqliteDatabase.ToText(toExclusive)))
            .ReadAll(ReadMovement);

    public IReadOnlyList<StockMovement> GetSaleMovements(int orderId) =>
        _c.Command(_t, SelectMovements + "WHERE type = $type AND ref_id = $order ORDER BY id",
                ("$type", (int)StockMovementType.Sale), ("$order", orderId))
            .ReadAll(ReadMovement);

    private static StockMovement ReadMovement(SqliteDataReader r) => new(r.GetInt32(1), r.GetInt32(2), (StockMovementType)r.GetInt32(3), Db.Dec(r, 4),
                Db.Dec(r, 5), (decimal)r.GetDouble(6), SqliteDatabase.ToDateTime(r.GetString(7)),
                r.IsDBNull(8) ? null : r.GetInt32(8), r.IsDBNull(9) ? null : r.GetString(9)) { Id = r.GetInt32(0) };
}

public class ReceiptRepository : IReceiptRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public ReceiptRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public void Add(PurchaseReceipt receipt)
    {
        using (var command = _c.Command(_t, @"
            INSERT INTO purchase_receipts (supplier_id, branch_id, created_at, status, approved_at)
            VALUES ($s, $b, $at, $st, $ap); SELECT last_insert_rowid();",
            ("$s", receipt.SupplierId), ("$b", receipt.BranchId), ("$at", SqliteDatabase.ToText(receipt.CreatedAt)),
            ("$st", (int)receipt.Status), ("$ap", Db.Text(receipt.ApprovedAt))))
            receipt.Id = Convert.ToInt32(command.ExecuteScalar());
        WriteLines(receipt);
    }

    public PurchaseReceipt Find(int id) => Load("WHERE r.id = $id", ("$id", id)).FirstOrDefault();

    public IReadOnlyList<PurchaseReceipt> List(int branchId, ReceiptStatus? status) =>
        Load("WHERE r.branch_id = $b AND ($st IS NULL OR r.status = $st) ORDER BY r.id DESC",
            ("$b", branchId), ("$st", status == null ? null : (int)status.Value));

    public void Update(PurchaseReceipt receipt)
    {
        _c.Command(_t, "UPDATE purchase_receipts SET status = $st, approved_at = $ap WHERE id = $id",
            ("$st", (int)receipt.Status), ("$ap", Db.Text(receipt.ApprovedAt)), ("$id", receipt.Id)).ExecuteNonQuery();
        _c.Command(_t, "DELETE FROM purchase_lines WHERE receipt_id = $id", ("$id", receipt.Id)).ExecuteNonQuery();
        WriteLines(receipt);
    }

    private void WriteLines(PurchaseReceipt receipt)
    {
        foreach (var line in receipt.Lines)
        {
            _c.Command(_t, "INSERT INTO purchase_lines (receipt_id, ingredient_id, quantity, unit_price) VALUES ($r, $i, $q, $p)",
                ("$r", receipt.Id), ("$i", line.IngredientId), ("$q", Db.Real(line.Quantity)), ("$p", Db.Real(line.UnitPrice)))
                .ExecuteNonQuery();
        }
    }

    /// <summary>Hai truy vấn: phiếu và toàn bộ dòng của các phiếu đó (không N+1).</summary>
    private List<PurchaseReceipt> Load(string where, params (string, object)[] parameters)
    {
        var headers = _c.Command(_t, $@"SELECT r.id, r.supplier_id, r.branch_id, r.created_at, r.status, r.approved_at
                                        FROM purchase_receipts r {where}", parameters)
            .ReadAll(r => (Id: r.GetInt32(0), Supplier: r.GetInt32(1), Branch: r.GetInt32(2),
                Created: SqliteDatabase.ToDateTime(r.GetString(3)), Status: (ReceiptStatus)r.GetInt32(4),
                Approved: Db.DateOrNull(r, 5)));
        if (headers.Count == 0) return new List<PurchaseReceipt>();

        var inParameters = new List<(string, object)>();
        var inClause = Db.In(headers.Select(h => h.Id), inParameters);
        var lines = _c.Command(_t, $"SELECT receipt_id, ingredient_id, quantity, unit_price FROM purchase_lines WHERE receipt_id IN {inClause} ORDER BY ingredient_id", inParameters.ToArray())
            .ReadAll(r => (Receipt: r.GetInt32(0), Line: new PurchaseLine(r.GetInt32(1), Db.Dec(r, 2), (decimal)r.GetDouble(3))))
            .ToLookup(x => x.Receipt, x => x.Line);

        return headers.Select(h => new PurchaseReceipt(h.Id, h.Supplier, h.Branch, h.Created, h.Status, h.Approved, lines[h.Id])).ToList();
    }
}

public class StockTakeRepository : IStockTakeRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public StockTakeRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public void Add(StockTake take)
    {
        using (var command = _c.Command(_t, @"
            INSERT INTO stock_takes (branch_id, taken_at, status, approved_at, approved_by)
            VALUES ($b, $at, $st, $ap, $by); SELECT last_insert_rowid();",
            ("$b", take.BranchId), ("$at", SqliteDatabase.ToText(take.TakenAt)), ("$st", (int)take.Status),
            ("$ap", Db.Text(take.ApprovedAt)), ("$by", take.ApprovedBy)))
            take.Id = Convert.ToInt32(command.ExecuteScalar());
        WriteLines(take);
    }

    public StockTake Find(int id) => Load("WHERE t.id = $id", ("$id", id)).FirstOrDefault();

    public IReadOnlyList<StockTake> List(int branchId) =>
        Load("WHERE t.branch_id = $b ORDER BY t.id DESC", ("$b", branchId));

    public void Update(StockTake take)
    {
        _c.Command(_t, "UPDATE stock_takes SET status = $st, approved_at = $ap, approved_by = $by WHERE id = $id",
            ("$st", (int)take.Status), ("$ap", Db.Text(take.ApprovedAt)), ("$by", take.ApprovedBy), ("$id", take.Id))
            .ExecuteNonQuery();
        _c.Command(_t, "DELETE FROM stock_take_lines WHERE take_id = $id", ("$id", take.Id)).ExecuteNonQuery();
        WriteLines(take);
    }

    private void WriteLines(StockTake take)
    {
        foreach (var line in take.Lines)
        {
            _c.Command(_t, "INSERT INTO stock_take_lines (take_id, ingredient_id, book_qty, actual_qty, reason) VALUES ($t, $i, $b, $a, $r)",
                ("$t", take.Id), ("$i", line.IngredientId), ("$b", Db.Real(line.BookQty)), ("$a", Db.Real(line.ActualQty)),
                ("$r", line.Reason)).ExecuteNonQuery();
        }
    }

    private List<StockTake> Load(string where, params (string, object)[] parameters)
    {
        var headers = _c.Command(_t, $@"SELECT t.id, t.branch_id, t.taken_at, t.status, t.approved_at, t.approved_by
                                        FROM stock_takes t {where}", parameters)
            .ReadAll(r => (Id: r.GetInt32(0), Branch: r.GetInt32(1), At: SqliteDatabase.ToDateTime(r.GetString(2)),
                Status: (StockTakeStatus)r.GetInt32(3), Approved: Db.DateOrNull(r, 4),
                By: r.IsDBNull(5) ? (int?)null : r.GetInt32(5)));
        if (headers.Count == 0) return new List<StockTake>();

        var inParameters = new List<(string, object)>();
        var inClause = Db.In(headers.Select(h => h.Id), inParameters);
        var lines = _c.Command(_t, $@"SELECT take_id, ingredient_id, book_qty, actual_qty, reason FROM stock_take_lines
                                      WHERE take_id IN {inClause} ORDER BY ingredient_id", inParameters.ToArray())
            .ReadAll(r => (Take: r.GetInt32(0), Line: new StockTakeLine(r.GetInt32(1), Db.Dec(r, 2), Db.DecOrNull(r, 3),
                r.IsDBNull(4) ? null : r.GetString(4))))
            .ToLookup(x => x.Take, x => x.Line);

        return headers.Select(h => new StockTake(h.Id, h.Branch, h.At, lines[h.Id], h.Status, h.Approved, h.By)).ToList();
    }
}

public class SqliteInventoryUnitOfWorkFactory : IInventoryUnitOfWorkFactory
{
    private readonly SqliteDatabase _db;
    public SqliteInventoryUnitOfWorkFactory(SqliteDatabase db) => _db = db;
    public IInventoryUnitOfWork Begin() => new SqliteInventoryUnitOfWork(_db);
}

/// <summary>Giao dịch của phân hệ Kho: các repository dùng chung một kết nối và một transaction.</summary>
public sealed class SqliteInventoryUnitOfWork : IInventoryUnitOfWork
{
    private readonly SqliteConnection _connection;
    private readonly SqliteTransaction _transaction;
    private bool _committed;

    internal SqliteInventoryUnitOfWork(SqliteDatabase db)
    {
        _connection = db.Open();
        _transaction = _connection.BeginTransaction();
        Ingredients = new IngredientRepository(_connection, _transaction);
        Suppliers = new SupplierRepository(_connection, _transaction);
        Recipes = new RecipeRepository(_connection, _transaction);
        Stock = new StockRepository(_connection, _transaction);
        Receipts = new ReceiptRepository(_connection, _transaction);
        StockTakes = new StockTakeRepository(_connection, _transaction);
    }

    public IIngredientRepository Ingredients { get; }
    public ISupplierRepository Suppliers { get; }
    public IRecipeRepository Recipes { get; }
    public IStockRepository Stock { get; }
    public IReceiptRepository Receipts { get; }
    public IStockTakeRepository StockTakes { get; }

    public void Commit()
    {
        _transaction.Commit();
        _committed = true;
    }

    public void Dispose()
    {
        if (!_committed) _transaction.Rollback();
        _transaction.Dispose();
        _connection.Dispose();
    }
}
