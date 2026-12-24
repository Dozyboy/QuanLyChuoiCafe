using Microsoft.Data.Sqlite;
using QuanLyChuoiCafe.Domain.Kho;

namespace QuanLyChuoiCafe.Data;

// Repository của phân hệ Kho. Mọi lớp nhận kết nối và giao dịch từ SqliteUnitOfWork nên cùng ghi hoặc cùng hoàn tác.

internal class IngredientRepository : IIngredientRepository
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
            .ReadAll(r => new Ingredient(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3)));

    public void Add(Ingredient ingredient) =>
        ingredient.Id = _c.Command(_t, "INSERT INTO ingredients (name, unit, min_stock) VALUES ($n, $u, $m)",
            ("$n", ingredient.Name), ("$u", ingredient.Unit), ("$m", ingredient.MinStock))
            .Insert($"Đã có nguyên liệu tên \"{ingredient.Name}\".");

    public void Update(Ingredient ingredient) =>
        _c.Command(_t, "UPDATE ingredients SET name = $n, unit = $u, min_stock = $m WHERE id = $id",
            ("$n", ingredient.Name), ("$u", ingredient.Unit), ("$m", ingredient.MinStock), ("$id", ingredient.Id))
            .Execute($"Đã có nguyên liệu tên \"{ingredient.Name}\".");
}

internal class SupplierRepository : ISupplierRepository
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

    public void Add(Supplier supplier) =>
        supplier.Id = _c.Command(_t, "INSERT INTO suppliers (name, phone, address) VALUES ($n, $p, $a)",
            ("$n", supplier.Name), ("$p", supplier.Phone), ("$a", supplier.Address))
            .Insert($"Đã có nhà cung cấp tên \"{supplier.Name}\".");
}

internal class RecipeRepository : IRecipeRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public RecipeRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    /// <summary>Đọc mọi công thức bằng một truy vấn rồi gom theo size.</summary>
    public IReadOnlyList<Recipe> GetAll() =>
        _c.Command(_t, "SELECT product_size_id, ingredient_id, quantity FROM recipe_lines ORDER BY product_size_id, ingredient_id")
            .ReadAll(r => (SizeId: r.GetInt32(0), Line: new RecipeLine(r.GetInt32(1), r.GetInt32(2))))
            .GroupBy(x => x.SizeId, x => x.Line)
            .Select(g => new Recipe(g.Key, g)).ToList();

    public void Save(Recipe recipe)
    {
        _c.Command(_t, "DELETE FROM recipe_lines WHERE product_size_id = $s", ("$s", recipe.ProductSizeId)).Execute();
        foreach (var line in recipe.Lines)
            _c.Command(_t, "INSERT INTO recipe_lines (product_size_id, ingredient_id, quantity) VALUES ($s, $i, $q)",
                ("$s", recipe.ProductSizeId), ("$i", line.IngredientId), ("$q", line.Quantity)).Execute();
    }
}

internal class StockRepository : IStockRepository
{
    private readonly SqliteConnection _c;
    private readonly SqliteTransaction _t;

    public StockRepository(SqliteConnection connection, SqliteTransaction transaction)
    {
        _c = connection;
        _t = transaction;
    }

    public IReadOnlyList<StockLevel> GetLevels(int branchId) =>
        _c.Command(_t, "SELECT ingredient_id, quantity, avg_cost FROM stock_levels WHERE branch_id = $b", ("$b", branchId))
            .ReadAll(r => new StockLevel(branchId, r.GetInt32(0), r.GetInt32(1), r.GetDecimal(2)));

    public void Save(StockLevel level) =>
        _c.Command(_t, @"
            INSERT INTO stock_levels (branch_id, ingredient_id, quantity, avg_cost) VALUES ($b, $i, $q, $c)
            ON CONFLICT (branch_id, ingredient_id) DO UPDATE SET quantity = excluded.quantity, avg_cost = excluded.avg_cost",
            ("$b", level.BranchId), ("$i", level.IngredientId), ("$q", level.Quantity), ("$c", (double)level.AvgCost)).Execute();

    public void AddMovement(StockMovement m) =>
        _c.Command(_t, @"
            INSERT INTO stock_movements (branch_id, ingredient_id, type, delta, unit_cost, created_at, note)
            VALUES ($b, $i, $type, $d, $c, $at, $note)",
            ("$b", m.BranchId), ("$i", m.IngredientId), ("$type", (int)m.Type), ("$d", m.Delta),
            ("$c", (double)m.UnitCost), ("$at", SqliteDatabase.ToText(m.CreatedAt)), ("$note", m.Note)).Execute();

    public IReadOnlyList<StockMovement> GetMovements(int branchId, DateTime from, DateTime toExclusive) =>
        _c.Command(_t, @"
            SELECT ingredient_id, type, delta, unit_cost, created_at, note FROM stock_movements
            WHERE branch_id = $b AND created_at >= $from AND created_at < $to ORDER BY id",
            ("$b", branchId), ("$from", SqliteDatabase.ToText(from)), ("$to", SqliteDatabase.ToText(toExclusive)))
            .ReadAll(r => new StockMovement(branchId, r.GetInt32(0), (StockMovementType)r.GetInt32(1), r.GetInt32(2),
                r.GetDecimal(3), SqliteDatabase.ToDateTime(r.GetString(4)), r.GetString(5)));
}

internal class ReceiptRepository : IReceiptRepository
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
        receipt.Id = _c.Command(_t, @"INSERT INTO purchase_receipts (supplier_id, branch_id, created_at, status)
                                      VALUES ($s, $b, $at, $st)",
            ("$s", receipt.SupplierId), ("$b", receipt.BranchId), ("$at", SqliteDatabase.ToText(receipt.CreatedAt)),
            ("$st", (int)receipt.Status)).Insert();
        WriteLines(receipt);
    }

    public PurchaseReceipt Find(int id) => Load("r.id = $id", ("$id", id)).FirstOrDefault();

    public IReadOnlyList<PurchaseReceipt> List(int branchId, ReceiptStatus? status) =>
        Load("r.branch_id = $b AND ($st IS NULL OR r.status = $st)", ("$b", branchId), ("$st", (int?)status));

    public void Update(PurchaseReceipt receipt)
    {
        _c.Command(_t, "UPDATE purchase_receipts SET status = $st, approved_at = $ap WHERE id = $id",
            ("$st", (int)receipt.Status), ("$id", receipt.Id),
            ("$ap", receipt.ApprovedAt is DateTime at ? SqliteDatabase.ToText(at) : null)).Execute();
        _c.Command(_t, "DELETE FROM purchase_lines WHERE receipt_id = $id", ("$id", receipt.Id)).Execute();
        WriteLines(receipt);
    }

    private void WriteLines(PurchaseReceipt receipt)
    {
        foreach (var line in receipt.Lines)
            _c.Command(_t, "INSERT INTO purchase_lines (receipt_id, ingredient_id, quantity, unit_price) VALUES ($r, $i, $q, $p)",
                ("$r", receipt.Id), ("$i", line.IngredientId), ("$q", line.Quantity), ("$p", (double)line.UnitPrice)).Execute();
    }

    /// <summary>Hai truy vấn: các dòng rồi các phiếu, ghép trong bộ nhớ (không N+1).</summary>
    private List<PurchaseReceipt> Load(string where, params (string, object)[] parameters)
    {
        var lines = _c.Command(_t, $@"
                SELECT l.receipt_id, l.ingredient_id, l.quantity, l.unit_price
                FROM purchase_lines l JOIN purchase_receipts r ON r.id = l.receipt_id
                WHERE {where} ORDER BY l.ingredient_id", parameters)
            .ReadAll(r => (ReceiptId: r.GetInt32(0), Line: new PurchaseLine(r.GetInt32(1), r.GetInt32(2), r.GetDecimal(3))))
            .ToLookup(x => x.ReceiptId, x => x.Line);

        return _c.Command(_t, $@"
                SELECT r.id, r.supplier_id, r.branch_id, r.created_at, r.status, r.approved_at
                FROM purchase_receipts r WHERE {where} ORDER BY r.id DESC", parameters)
            .ReadAll(r => new PurchaseReceipt(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2),
                SqliteDatabase.ToDateTime(r.GetString(3)), (ReceiptStatus)r.GetInt32(4),
                r.IsDBNull(5) ? null : SqliteDatabase.ToDateTime(r.GetString(5)), lines[r.GetInt32(0)]));
    }
}
