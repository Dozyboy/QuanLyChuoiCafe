namespace QuanLyChuoiCafe.Domain.Kho;

// Các cổng truy cập dữ liệu của phân hệ Kho. Domain chỉ biết interface; tầng Data cài đặt.

public interface IIngredientRepository
{
    IReadOnlyList<Ingredient> GetAll();
    void Add(Ingredient ingredient);
    void Update(Ingredient ingredient);
}

public interface ISupplierRepository
{
    IReadOnlyList<Supplier> GetAll();
    void Add(Supplier supplier);
}

public interface IRecipeRepository
{
    IReadOnlyList<Recipe> GetAll();
    void Save(Recipe recipe);
}

public interface IStockRepository
{
    IReadOnlyList<StockLevel> GetLevels(int branchId);
    void Save(StockLevel level);
    void AddMovement(StockMovement movement);
    IReadOnlyList<StockMovement> GetMovements(int branchId, DateTime from, DateTime toExclusive);
}

public interface IReceiptRepository
{
    void Add(PurchaseReceipt receipt);
    PurchaseReceipt Find(int id);
    IReadOnlyList<PurchaseReceipt> List(int branchId, ReceiptStatus? status);
    /// <summary>Ghi lại trạng thái và toàn bộ dòng của phiếu.</summary>
    void Update(PurchaseReceipt receipt);
}

/// <summary>Một giao dịch CSDL của phân hệ Kho; Dispose mà chưa Commit thì hoàn tác.</summary>
public interface IInventoryUnitOfWork : IDisposable
{
    IIngredientRepository Ingredients { get; }
    ISupplierRepository Suppliers { get; }
    IRecipeRepository Recipes { get; }
    IStockRepository Stock { get; }
    IReceiptRepository Receipts { get; }
    void Commit();
}

public interface IInventoryUnitOfWorkFactory
{
    IInventoryUnitOfWork Begin();
}
