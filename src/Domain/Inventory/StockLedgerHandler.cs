using QuanLyChuoiCafe.Domain.Events;
using QuanLyChuoiCafe.Domain.Repositories;

namespace QuanLyChuoiCafe.Domain.Inventory;

/// <summary>
/// Bên nhận (Observer) của phân hệ Kho. Chạy trong CÙNG giao dịch với đơn hàng nên thiếu nguyên liệu hay thiếu
/// công thức thì cả đơn bị hoàn tác (quy tắc QT8, QT9, QT10, QT14). Chỉ dùng interface, không biết SQLite.
/// </summary>
public sealed class StockLedgerHandler : IOrderPaidHandler, IOrderCancelledHandler
{
    private readonly IProductRepository _products;

    public StockLedgerHandler(IProductRepository products) => _products = products;

    public void OnOrderPaid(OrderPaidEvent e, IUnitOfWork unitOfWork)
    {
        var recipes = unitOfWork.GetRequiredService<IRecipeRepository>().FindMany(e.Items.Select(i => i.ProductSizeId));
        var uses = StockDeductionPlanner.Requirements(e.Items, recipes, SizeNames());

        var stock = unitOfWork.GetRequiredService<IStockRepository>();
        var levels = stock.GetLevels(e.BranchId).ToDictionary(l => l.IngredientId);
        var names = unitOfWork.GetRequiredService<IIngredientRepository>().GetAll().ToDictionary(i => i.Id, i => i.Name);
        var movements = StockDeductionPlanner.Deduct(e.BranchId, e.PaidAt, e.OrderId, uses, levels,
            id => names.GetValueOrDefault(id, $"#{id}"));

        foreach (var use in uses) stock.Save(levels[use.IngredientId]);
        foreach (var movement in movements) stock.AddMovement(movement);
    }

    public void OnOrderCancelled(OrderCancelledEvent e, IUnitOfWork unitOfWork)
    {
        var stock = unitOfWork.GetRequiredService<IStockRepository>();
        foreach (var movement in StockDeductionPlanner.Waste(e.CancelledAt, e.OrderId, stock.GetSaleMovements(e.OrderId), e.Reason))
            stock.AddMovement(movement);
    }

    /// <summary>Tên "Món (size)" để thông báo lỗi thân thiện; chỉ tra khi cần.</summary>
    private Func<int, string> SizeNames()
    {
        Dictionary<int, string> map = null;
        return sizeId =>
        {
            map ??= _products.Search(null, null, false)
                .SelectMany(p => p.Sizes.Select(s => (s.Id, Name: $"{p.Name} ({s.Name})")))
                .ToDictionary(x => x.Id, x => x.Name);
            return map.GetValueOrDefault(sizeId, $"Size mã {sizeId}");
        };
    }
}
