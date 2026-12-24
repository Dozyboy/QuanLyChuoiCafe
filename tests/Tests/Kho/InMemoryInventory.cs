using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.Tests.Kho;

/// <summary>
/// Kho dữ liệu trong bộ nhớ để test dịch vụ Kho mà không cần SQLite. Chỉ cài các hàm test cần.
/// Một "giao dịch" chỉ giữ dữ liệu khi gọi Commit (đủ để kiểm tra việc hoàn tác).
/// </summary>
internal sealed class InMemoryInventory : IInventoryUnitOfWorkFactory
{
    public Dictionary<int, Ingredient> Ingredients { get; } = new();
    public Dictionary<(int Branch, int Ingredient), StockLevel> Levels { get; } = new();
    public List<StockMovement> Movements { get; } = new();
    public Dictionary<int, PurchaseReceipt> Receipts { get; } = new();
    public Dictionary<int, StockTake> Takes { get; } = new();

    public InMemoryInventory WithIngredients(params Ingredient[] ingredients)
    {
        foreach (var i in ingredients) Ingredients[i.Id] = i;
        return this;
    }

    public IInventoryUnitOfWork Begin() => new Unit(this);

    private sealed class Unit : IInventoryUnitOfWork
    {
        private readonly InMemoryInventory _data;
        private readonly Dictionary<(int, int), StockLevel> _levels;
        private readonly List<StockMovement> _movements;
        private readonly Dictionary<int, PurchaseReceipt> _receipts;
        private readonly Dictionary<int, StockTake> _takes;

        public Unit(InMemoryInventory data)
        {
            _data = data;
            // Bản sao làm việc: Commit mới ghi đè dữ liệu thật.
            _levels = data.Levels.ToDictionary(p => p.Key, p => new StockLevel(p.Value.BranchId, p.Value.IngredientId, p.Value.Quantity, p.Value.AvgCost));
            _movements = data.Movements.ToList();
            _receipts = new Dictionary<int, PurchaseReceipt>(data.Receipts);
            _takes = new Dictionary<int, StockTake>(data.Takes);
            Ingredients = new IngredientStore(data.Ingredients);
            Stock = new StockStore(_levels, _movements);
            Receipts = new ReceiptStore(_receipts);
            StockTakes = new TakeStore(_takes);
        }

        public IIngredientRepository Ingredients { get; }
        public ISupplierRepository Suppliers => throw new NotSupportedException();
        public IRecipeRepository Recipes => throw new NotSupportedException();
        public IStockRepository Stock { get; }
        public IReceiptRepository Receipts { get; }
        public IStockTakeRepository StockTakes { get; }

        public void Commit()
        {
            _data.Levels.Clear();
            foreach (var p in _levels) _data.Levels[p.Key] = p.Value;
            _data.Movements.Clear();
            _data.Movements.AddRange(_movements);
            _data.Receipts.Clear();
            foreach (var p in _receipts) _data.Receipts[p.Key] = p.Value;
            _data.Takes.Clear();
            foreach (var p in _takes) _data.Takes[p.Key] = p.Value;
        }

        public void Dispose() { }
    }

    private sealed class IngredientStore : IIngredientRepository
    {
        private readonly Dictionary<int, Ingredient> _items;
        public IngredientStore(Dictionary<int, Ingredient> items) => _items = items;
        public IReadOnlyList<Ingredient> GetAll() => _items.Values.OrderBy(i => i.Name).ToList();
        public Ingredient Find(int id) => _items.GetValueOrDefault(id);
        public void Add(Ingredient ingredient) { ingredient.Id = _items.Count + 1; _items[ingredient.Id] = ingredient; }
        public void Update(Ingredient ingredient) => _items[ingredient.Id] = ingredient;
    }

    private sealed class StockStore : IStockRepository
    {
        private readonly Dictionary<(int, int), StockLevel> _levels;
        private readonly List<StockMovement> _movements;
        public StockStore(Dictionary<(int, int), StockLevel> levels, List<StockMovement> movements)
        {
            _levels = levels;
            _movements = movements;
        }
        public StockLevel Find(int branchId, int ingredientId) => _levels.GetValueOrDefault((branchId, ingredientId));
        public IReadOnlyList<StockLevel> GetLevels(int branchId) => _levels.Values.Where(l => l.BranchId == branchId).ToList();
        public void Save(StockLevel level) => _levels[(level.BranchId, level.IngredientId)] = level;
        public void AddMovement(StockMovement movement) { movement.Id = _movements.Count + 1; _movements.Add(movement); }
        public IReadOnlyList<StockMovement> GetMovements(int branchId, DateTime from, DateTime toExclusive) =>
            _movements.Where(m => m.BranchId == branchId && m.CreatedAt >= from && m.CreatedAt < toExclusive).ToList();
        public IReadOnlyList<StockMovement> GetSaleMovements(int orderId) =>
            _movements.Where(m => m.Type == StockMovementType.Sale && m.RefId == orderId).ToList();
    }

    private sealed class ReceiptStore : IReceiptRepository
    {
        private readonly Dictionary<int, PurchaseReceipt> _items;
        public ReceiptStore(Dictionary<int, PurchaseReceipt> items) => _items = items;
        public void Add(PurchaseReceipt receipt) { receipt.Id = _items.Count + 1; _items[receipt.Id] = receipt; }
        public PurchaseReceipt Find(int id) => _items.GetValueOrDefault(id);
        public IReadOnlyList<PurchaseReceipt> List(int branchId, ReceiptStatus? status) =>
            _items.Values.Where(r => r.BranchId == branchId && (status == null || r.Status == status)).ToList();
        public void Update(PurchaseReceipt receipt) => _items[receipt.Id] = receipt;
    }

    private sealed class TakeStore : IStockTakeRepository
    {
        private readonly Dictionary<int, StockTake> _items;
        public TakeStore(Dictionary<int, StockTake> items) => _items = items;
        public void Add(StockTake take) { take.Id = _items.Count + 1; _items[take.Id] = take; }
        public StockTake Find(int id) => _items.GetValueOrDefault(id);
        public IReadOnlyList<StockTake> List(int branchId) => _items.Values.Where(t => t.BranchId == branchId).ToList();
        public void Update(StockTake take) => _items[take.Id] = take;
    }
}

/// <summary>Bản giả của phân hệ Bán hàng cho báo cáo lãi gộp (mock chéo phân hệ).</summary>
internal sealed class FakeRevenueSource : IRevenueSource
{
    public Dictionary<DateTime, decimal> Revenue { get; } = new();
    public IReadOnlyDictionary<DateTime, decimal> GetMonthlyRevenue(int branchId, DateTime from, DateTime toExclusive) => Revenue;
}
