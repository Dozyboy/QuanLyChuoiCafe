namespace QuanLyChuoiCafe.Tests.Kho;

/// <summary>
/// Kho dữ liệu trong bộ nhớ để test dịch vụ Kho mà không cần SQLite. Test đưa sẵn dữ liệu vào các danh sách,
/// chạy dịch vụ rồi đọc lại. Việc hoàn tác thật được kiểm tra ở test tích hợp.
/// </summary>
internal sealed class InMemoryInventory : IInventoryUnitOfWorkFactory, IInventoryUnitOfWork,
    IIngredientRepository, IRecipeRepository, IStockRepository
{
    public List<Ingredient> Ingredients { get; } = new();
    public List<Recipe> Recipes { get; } = new();
    public List<StockLevel> Levels { get; } = new();
    public List<StockMovement> Movements { get; } = new();

    public int Quantity(int ingredientId) => Levels.Single(l => l.IngredientId == ingredientId).Quantity;

    public IInventoryUnitOfWork Begin() => this;
    public void Commit() { }
    public void Dispose() { }

    IIngredientRepository IInventoryUnitOfWork.Ingredients => this;
    IRecipeRepository IInventoryUnitOfWork.Recipes => this;
    public IStockRepository Stock => this;
    public ISupplierRepository Suppliers => throw new NotSupportedException();
    public IReceiptRepository Receipts => throw new NotSupportedException();

    IReadOnlyList<Ingredient> IIngredientRepository.GetAll() => Ingredients;
    public void Add(Ingredient ingredient) => Ingredients.Add(ingredient);
    public void Update(Ingredient ingredient) { }

    IReadOnlyList<Recipe> IRecipeRepository.GetAll() => Recipes;
    public void Save(Recipe recipe) => Recipes.Add(recipe);

    public IReadOnlyList<StockLevel> GetLevels(int branchId) => Levels.Where(l => l.BranchId == branchId).ToList();
    public void Save(StockLevel level)
    {
        if (!Levels.Contains(level)) Levels.Add(level);
    }
    public void AddMovement(StockMovement movement) => Movements.Add(movement);
    public IReadOnlyList<StockMovement> GetMovements(int branchId, DateTime from, DateTime toExclusive) =>
        Movements.Where(m => m.BranchId == branchId && m.CreatedAt >= from && m.CreatedAt < toExclusive).ToList();
}

/// <summary>Đứng thay phân hệ Bán hàng (TV1) khi test báo cáo lãi gộp.</summary>
internal sealed class FakeRevenueSource : IRevenueSource
{
    public Dictionary<DateTime, decimal> Revenue { get; } = new();
    public IReadOnlyDictionary<DateTime, decimal> GetMonthlyRevenue(int branchId, DateTime from, DateTime toExclusive) => Revenue;
}
