using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.Domain.Services;

public sealed record StockOverviewRow(Ingredient Ingredient, decimal Quantity, decimal AvgCost)
{
    /// <summary>Quy tắc: tồn dưới mức tối thiểu thì cảnh báo.</summary>
    public bool IsLow => Quantity < Ingredient.MinStock;
}

/// <summary>Các use case của phân hệ Kho: danh mục, công thức, nhập, xuất hủy, chuyển kho, kiểm kê.</summary>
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
    public IReadOnlyList<SupplierIngredient> GetSupplierPrices(int supplierId) => Read(u => u.Suppliers.GetPrices(supplierId));
    public Recipe GetRecipe(int productSizeId) => Read(u => u.Recipes.Find(productSizeId));
    public IReadOnlyDictionary<int, int> GetRecipeLineCounts() => Read(u => u.Recipes.CountLines());
    public IReadOnlyList<PurchaseReceipt> GetReceipts(int branchId, ReceiptStatus? status) => Read(u => u.Receipts.List(branchId, status));
    public IReadOnlyList<StockTake> GetStockTakes(int branchId) => Read(u => u.StockTakes.List(branchId));
    public StockTake GetStockTake(int id) => Read(u => u.StockTakes.Find(id));

    public IReadOnlyList<StockOverviewRow> GetStockOverview(int branchId) => Read(u =>
    {
        var levels = u.Stock.GetLevels(branchId).ToDictionary(l => l.IngredientId);
        return u.Ingredients.GetAll().Select(i =>
        {
            levels.TryGetValue(i.Id, out var level);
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

    public void SaveSupplier(User user, Supplier supplier)
    {
        user.Demand(Permission.ManageStock);
        using var uow = _factory.Begin();
        if (supplier.Id == 0) uow.Suppliers.Add(supplier);
        else uow.Suppliers.Update(supplier);
        uow.Commit();
    }

    public void SetSupplierPrice(User user, int supplierId, int ingredientId, decimal price)
    {
        user.Demand(Permission.ManageStock);
        if (price < 0) throw new ValidationException("Giá nhập không được âm.");
        using var uow = _factory.Begin();
        uow.Suppliers.SetPrice(new SupplierIngredient(supplierId, ingredientId, price));
        uow.Commit();
    }

    public void RemoveSupplierPrice(User user, int supplierId, int ingredientId)
    {
        user.Demand(Permission.ManageStock);
        using var uow = _factory.Begin();
        uow.Suppliers.RemovePrice(supplierId, ingredientId);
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

    public void AddReceiptLine(User user, int receiptId, int ingredientId, decimal quantity, decimal unitPrice) =>
        EditReceipt(user, receiptId, receipt => receipt.AddLine(ingredientId, quantity, unitPrice));

    public void RemoveReceiptLine(User user, int receiptId, int ingredientId) =>
        EditReceipt(user, receiptId, receipt => receipt.RemoveLine(ingredientId));

    private void EditReceipt(User user, int receiptId, Action<PurchaseReceipt> edit)
    {
        using var uow = _factory.Begin();
        var receipt = uow.Receipts.Find(receiptId) ?? throw new ValidationException("Không tìm thấy phiếu nhập.");
        user.DemandStock(receipt.BranchId);
        edit(receipt);
        uow.Receipts.Update(receipt);
        uow.Commit();
    }

    /// <summary>Duyệt phiếu: cộng tồn, tính lại giá vốn bình quân, ghi nhật ký, trong một giao dịch.</summary>
    public void ApproveReceipt(User user, int receiptId)
    {
        using var uow = _factory.Begin();
        var receipt = uow.Receipts.Find(receiptId) ?? throw new ValidationException("Không tìm thấy phiếu nhập.");
        user.DemandStock(receipt.BranchId);
        var now = _clock();
        receipt.Approve(now);

        foreach (var line in receipt.Lines)
        {
            var level = uow.Stock.Find(receipt.BranchId, line.IngredientId)
                        ?? new StockLevel(receipt.BranchId, line.IngredientId, 0, 0);
            level.Receive(line.Quantity, line.UnitPrice);
            uow.Stock.Save(level);
            uow.Stock.AddMovement(new StockMovement(receipt.BranchId, line.IngredientId, StockMovementType.Purchase,
                line.Quantity, line.Quantity, line.UnitPrice, now, receipt.Id, $"Nhập phiếu #{receipt.Id}"));
        }
        uow.Receipts.Update(receipt);
        uow.Commit();
    }

    // ---------------------------------------------------------------- xuất hủy, chuyển kho

    public void RecordWaste(User user, int branchId, int ingredientId, decimal quantity, string reason)
    {
        user.DemandStock(branchId);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Hãy ghi lý do xuất hủy.");
        using var uow = _factory.Begin();
        var ingredient = FindIngredient(uow, ingredientId);
        var level = uow.Stock.Find(branchId, ingredientId) ?? new StockLevel(branchId, ingredientId, 0, 0);
        level.Deduct(quantity, ingredient.Name);
        uow.Stock.Save(level);
        uow.Stock.AddMovement(new StockMovement(branchId, ingredientId, StockMovementType.Waste, quantity, -quantity,
            level.AvgCost, _clock(), null, reason.Trim()));
        uow.Commit();
    }

    /// <summary>Chuyển kho giữ nguyên giá vốn: kho nhận tính theo giá vốn bình quân của kho gửi.</summary>
    public void Transfer(User user, int fromBranchId, int toBranchId, int ingredientId, decimal quantity)
    {
        user.DemandStock(fromBranchId);
        if (fromBranchId == toBranchId) throw new ValidationException("Kho gửi và kho nhận phải khác nhau.");
        using var uow = _factory.Begin();
        var ingredient = FindIngredient(uow, ingredientId);
        var from = uow.Stock.Find(fromBranchId, ingredientId) ?? new StockLevel(fromBranchId, ingredientId, 0, 0);
        var to = uow.Stock.Find(toBranchId, ingredientId) ?? new StockLevel(toBranchId, ingredientId, 0, 0);
        var now = _clock();

        var cost = from.AvgCost;
        from.Deduct(quantity, ingredient.Name);
        to.Receive(quantity, cost);
        uow.Stock.Save(from);
        uow.Stock.Save(to);
        uow.Stock.AddMovement(new StockMovement(fromBranchId, ingredientId, StockMovementType.TransferOut, quantity,
            -quantity, cost, now, toBranchId, $"Chuyển sang chi nhánh {toBranchId}"));
        uow.Stock.AddMovement(new StockMovement(toBranchId, ingredientId, StockMovementType.TransferIn, quantity,
            quantity, cost, now, fromBranchId, $"Nhận từ chi nhánh {fromBranchId}"));
        uow.Commit();
    }

    // ---------------------------------------------------------------- kiểm kê

    public StockTake StartStockTake(User user, int branchId)
    {
        user.DemandStock(branchId);
        using var uow = _factory.Begin();
        var levels = uow.Stock.GetLevels(branchId).ToDictionary(l => l.IngredientId);
        var lines = uow.Ingredients.GetAll().Select(i =>
        {
            levels.TryGetValue(i.Id, out var level);
            return new StockTakeLine(i.Id, level?.Quantity ?? 0);
        });
        var take = new StockTake(0, branchId, _clock(), lines);
        uow.StockTakes.Add(take);
        uow.Commit();
        return take;
    }

    public void SetCount(User user, int takeId, int ingredientId, decimal actual, string reason)
    {
        using var uow = _factory.Begin();
        var take = uow.StockTakes.Find(takeId) ?? throw new ValidationException("Không tìm thấy phiếu kiểm kê.");
        user.DemandStock(take.BranchId);
        take.SetActual(ingredientId, actual, reason);
        uow.StockTakes.Update(take);
        uow.Commit();
    }

    /// <summary>Quy tắc: chỉ quản lý được duyệt kiểm kê; duyệt xong tồn kho được chỉnh theo chênh lệch đã đếm.</summary>
    public void ApproveStockTake(User manager, int takeId)
    {
        manager.Demand(Permission.ManageCatalog);
        using var uow = _factory.Begin();
        var take = uow.StockTakes.Find(takeId) ?? throw new ValidationException("Không tìm thấy phiếu kiểm kê.");
        var now = _clock();
        take.Approve(manager.Id, now);
        EnsureNotAdjustedSince(uow, take);

        foreach (var line in take.Lines.Where(l => l.Difference != 0))
        {
            var level = uow.Stock.Find(take.BranchId, line.IngredientId)
                        ?? new StockLevel(take.BranchId, line.IngredientId, 0, 0);
            level.Adjust(line.Difference, FindIngredient(uow, line.IngredientId).Name);
            uow.Stock.Save(level);
            uow.Stock.AddMovement(new StockMovement(take.BranchId, line.IngredientId, StockMovementType.Adjustment,
                Math.Abs(line.Difference), line.Difference, level.AvgCost, now, take.Id, line.Reason));
        }
        uow.StockTakes.Update(take);
        uow.Commit();
    }

    /// <summary>
    /// Hai phiếu lập trên cùng một tồn sổ sẽ ghi nhận cùng một khoản lệch hai lần, nên phiếu duyệt sau bị từ chối.
    /// </summary>
    private static void EnsureNotAdjustedSince(IInventoryUnitOfWork uow, StockTake take)
    {
        var differing = take.Lines.Where(l => l.Difference != 0).Select(l => l.IngredientId).ToHashSet();
        var other = uow.StockTakes.List(take.BranchId).FirstOrDefault(t => t.Id != take.Id && t.ApprovedAt >= take.TakenAt &&
            t.Lines.Any(l => l.Difference != 0 && differing.Contains(l.IngredientId)));
        if (other != null)
            throw new ValidationException($"Phiếu kiểm kê số {other.Id} đã chỉnh tồn sau khi lập phiếu này. Hãy lập phiếu kiểm kê mới.");
    }

    // ---------------------------------------------------------------- hỗ trợ

    private static Ingredient FindIngredient(IInventoryUnitOfWork uow, int id) =>
        uow.Ingredients.Find(id) ?? throw new ValidationException("Không tìm thấy nguyên liệu.");

    private T Read<T>(Func<IInventoryUnitOfWork, T> read)
    {
        using var uow = _factory.Begin();
        return read(uow);
    }
}
