using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

public sealed record StockOverviewRow(Ingredient Ingredient, int Quantity, decimal AvgCost)
{
    /// <summary>QT10: tồn dưới mức tối thiểu thì cảnh báo.</summary>
    public bool IsLow => Quantity < Ingredient.MinStock;

    /// <summary>Gợi ý nhập: đủ để tồn bằng 2 lần mức tối thiểu.</summary>
    public int SuggestedPurchase => IsLow ? Ingredient.MinStock * 2 - Quantity : 0;
}

/// <summary>Số đếm thực tế của một nguyên liệu khi kiểm kê.</summary>
public sealed record StockCount(int IngredientId, int Actual, string Reason);

/// <summary>Các use case của phân hệ Kho: danh mục, công thức, nhập kho, xuất hủy, kiểm kê.</summary>
public class InventoryService
{
    private readonly IInventoryUnitOfWorkFactory _factory;
    private readonly Func<DateTime> _clock;

    public InventoryService(IInventoryUnitOfWorkFactory factory, Func<DateTime> clock)
    {
        _factory = factory;
        _clock = clock;
    }

    // ---------------------------------------------------------------- truy vấn

    public IReadOnlyList<Ingredient> GetIngredients() => Read(u => u.Ingredients.GetAll());
    public IReadOnlyList<Supplier> GetSuppliers() => Read(u => u.Suppliers.GetAll());
    public IReadOnlyList<Recipe> GetRecipes() => Read(u => u.Recipes.GetAll());
    public IReadOnlyList<PurchaseReceipt> GetReceipts(int branchId, ReceiptStatus? status) => Read(u => u.Receipts.List(branchId, status));

    public IReadOnlyList<StockOverviewRow> GetStockOverview(int branchId) => Read(u =>
    {
        var levels = u.Stock.GetLevels(branchId).ToDictionary(l => l.IngredientId);
        return u.Ingredients.GetAll().Select(i =>
        {
            var level = levels.GetValueOrDefault(i.Id);
            return new StockOverviewRow(i, level?.Quantity ?? 0, level?.AvgCost ?? 0);
        }).ToList();
    });

    // ---------------------------------------------------------------- danh mục

    public void SaveIngredient(User user, Ingredient ingredient)
    {
        user.Demand(Permission.ManageStock);
        using var uow = _factory.Begin();
        if (ingredient.Id == 0) uow.Ingredients.Add(ingredient);
        else uow.Ingredients.Update(ingredient);
        uow.Commit();
    }

    public void AddSupplier(User user, Supplier supplier)
    {
        user.Demand(Permission.ManageStock);
        using var uow = _factory.Begin();
        uow.Suppliers.Add(supplier);
        uow.Commit();
    }

    /// <summary>Công thức do quản lý khai báo.</summary>
    public void SaveRecipe(User user, Recipe recipe)
    {
        user.Demand(Permission.ManageCatalog);
        using var uow = _factory.Begin();
        uow.Recipes.Save(recipe);
        uow.Commit();
    }

    // ---------------------------------------------------------------- nhập kho

    public PurchaseReceipt CreateReceipt(User user, int supplierId, int branchId)
    {
        user.DemandStock(branchId);
        var receipt = new PurchaseReceipt(0, supplierId, branchId, _clock());
        using var uow = _factory.Begin();
        uow.Receipts.Add(receipt);
        uow.Commit();
        return receipt;
    }

    public void AddReceiptLine(User user, int receiptId, int ingredientId, int quantity, decimal unitPrice) =>
        EditReceipt(user, receiptId, (_, receipt) => receipt.AddLine(ingredientId, quantity, unitPrice));

    public void RemoveReceiptLine(User user, int receiptId, int ingredientId) =>
        EditReceipt(user, receiptId, (_, receipt) => receipt.RemoveLine(ingredientId));

    /// <summary>Duyệt phiếu: cộng tồn, tính lại giá vốn bình quân và ghi nhật ký trong một giao dịch.</summary>
    public void ApproveReceipt(User user, int receiptId) => EditReceipt(user, receiptId, (uow, receipt) =>
    {
        var now = _clock();
        receipt.Approve(now);
        var levels = LevelsOf(uow, receipt.BranchId);
        foreach (var line in receipt.Lines)
        {
            var level = levels.GetValueOrDefault(line.IngredientId) ?? new StockLevel(receipt.BranchId, line.IngredientId, 0, 0);
            level.Receive(line.Quantity, line.UnitPrice);
            uow.Stock.Save(level);
            uow.Stock.AddMovement(new StockMovement(receipt.BranchId, line.IngredientId, StockMovementType.Purchase,
                line.Quantity, line.UnitPrice, now, $"Nhập phiếu #{receipt.Id}"));
        }
    });

    private void EditReceipt(User user, int receiptId, Action<IInventoryUnitOfWork, PurchaseReceipt> edit)
    {
        using var uow = _factory.Begin();
        var receipt = uow.Receipts.Find(receiptId) ?? throw new ValidationException("Không tìm thấy phiếu nhập.");
        user.DemandStock(receipt.BranchId);
        edit(uow, receipt);
        uow.Receipts.Update(receipt);
        uow.Commit();
    }

    // ---------------------------------------------------------------- xuất hủy, kiểm kê

    public void RecordWaste(User user, int branchId, int ingredientId, int quantity, string reason)
    {
        user.DemandStock(branchId);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Hãy ghi lý do xuất hủy.");
        using var uow = _factory.Begin();
        var level = LevelsOf(uow, branchId).GetValueOrDefault(ingredientId) ?? new StockLevel(branchId, ingredientId, 0, 0);
        level.Deduct(quantity, NameOf(uow, ingredientId));
        uow.Stock.Save(level);
        uow.Stock.AddMovement(new StockMovement(branchId, ingredientId, StockMovementType.Waste, -quantity,
            level.AvgCost, _clock(), reason.Trim()));
        uow.Commit();
    }

    /// <summary>
    /// QT12: chỉ quản lý được ghi kiểm kê; nguyên liệu có chênh lệch phải kèm lý do.
    /// Cả lần kiểm kê nằm trong một giao dịch: một dòng sai thì không dòng nào được ghi.
    /// </summary>
    public void RecordStockTake(User manager, int branchId, IReadOnlyList<StockCount> counts)
    {
        manager.Demand(Permission.ManageCatalog);
        if (counts.Count == 0) throw new ValidationException("Chưa nhập số đếm nào.");
        var now = _clock();
        using var uow = _factory.Begin();
        var levels = LevelsOf(uow, branchId);
        foreach (var count in counts)
        {
            var level = levels.GetValueOrDefault(count.IngredientId) ?? new StockLevel(branchId, count.IngredientId, 0, 0);
            var difference = level.SetCounted(count.Actual);
            if (difference == 0) continue;
            if (string.IsNullOrWhiteSpace(count.Reason))
                throw new ValidationException($"\"{NameOf(uow, count.IngredientId)}\" lệch {difference:#,##0}, phải ghi lý do.");

            uow.Stock.Save(level);
            uow.Stock.AddMovement(new StockMovement(branchId, count.IngredientId, StockMovementType.Adjustment, difference,
                level.AvgCost, now, "Kiểm kê: " + count.Reason.Trim()));
        }
        uow.Commit();
    }

    // ---------------------------------------------------------------- hỗ trợ

    /// <summary>Đọc tồn của cả chi nhánh bằng một truy vấn (không N+1).</summary>
    private static Dictionary<int, StockLevel> LevelsOf(IInventoryUnitOfWork uow, int branchId) =>
        uow.Stock.GetLevels(branchId).ToDictionary(l => l.IngredientId);

    private static string NameOf(IInventoryUnitOfWork uow, int ingredientId) =>
        uow.Ingredients.GetAll().First(i => i.Id == ingredientId).Name;

    private T Read<T>(Func<IInventoryUnitOfWork, T> read)
    {
        using var uow = _factory.Begin();
        return read(uow);
    }
}
