using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.Domain.Repositories;

public interface IIngredientRepository
{
    IReadOnlyList<Ingredient> GetAll();
    Ingredient Find(int id);
    void Add(Ingredient ingredient);
    void Update(Ingredient ingredient);
}

public interface ISupplierRepository
{
    IReadOnlyList<Supplier> GetAll();
    void Add(Supplier supplier);
    void Update(Supplier supplier);
    IReadOnlyList<SupplierIngredient> GetPrices(int supplierId);
    void SetPrice(SupplierIngredient price);
    void RemovePrice(int supplierId, int ingredientId);
}

public interface IRecipeRepository
{
    Recipe Find(int productSizeId);
    IReadOnlyDictionary<int, Recipe> FindMany(IEnumerable<int> productSizeIds);
    /// <summary>Số dòng công thức của từng size đã có công thức.</summary>
    IReadOnlyDictionary<int, int> CountLines();
    void Save(Recipe recipe);
}

public interface IStockRepository
{
    StockLevel Find(int branchId, int ingredientId);
    IReadOnlyList<StockLevel> GetLevels(int branchId);
    void Save(StockLevel level);
    void AddMovement(StockMovement movement);
    IReadOnlyList<StockMovement> GetMovements(int branchId, DateTime from, DateTime toExclusive);
    /// <summary>Các dòng nhật ký đã trừ kho khi bán đơn hàng này.</summary>
    IReadOnlyList<StockMovement> GetSaleMovements(int orderId);
}

public interface IReceiptRepository
{
    void Add(PurchaseReceipt receipt);
    PurchaseReceipt Find(int id);
    IReadOnlyList<PurchaseReceipt> List(int branchId, ReceiptStatus? status);
    /// <summary>Ghi lại trạng thái và toàn bộ dòng của phiếu.</summary>
    void Update(PurchaseReceipt receipt);
}

public interface IStockTakeRepository
{
    void Add(StockTake take);
    StockTake Find(int id);
    IReadOnlyList<StockTake> List(int branchId);
    void Update(StockTake take);
}

/// <summary>Một giao dịch CSDL của phân hệ Kho; Dispose mà chưa Commit thì hoàn tác.</summary>
public interface IInventoryUnitOfWork : IDisposable
{
    IIngredientRepository Ingredients { get; }
    ISupplierRepository Suppliers { get; }
    IRecipeRepository Recipes { get; }
    IStockRepository Stock { get; }
    IReceiptRepository Receipts { get; }
    IStockTakeRepository StockTakes { get; }
    void Commit();
}

public interface IInventoryUnitOfWorkFactory
{
    IInventoryUnitOfWork Begin();
}

/// <summary>Dữ liệu doanh thu do phân hệ Bán hàng cung cấp cho báo cáo lãi gộp (cầu nối Bán hàng → Kho).</summary>
public interface IRevenueSource
{
    /// <summary>Doanh thu đơn đã thanh toán và chưa hủy, gom theo tháng (khóa là ngày đầu tháng).</summary>
    IReadOnlyDictionary<DateTime, decimal> GetMonthlyRevenue(int branchId, DateTime from, DateTime toExclusive);
}
