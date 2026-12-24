using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

/// <summary>
/// Bên nhận (Observer) của phân hệ Kho: trừ nguyên liệu khi đơn được thanh toán. Chạy trong CÙNG giao dịch với đơn
/// hàng nên thiếu nguyên liệu hay thiếu công thức thì cả đơn bị hoàn tác (QT7, QT8, QT9). Chỉ dùng interface, không biết SQLite.
/// </summary>
public sealed class StockLedgerHandler : IOrderPaidHandler
{
    public void OnOrderPaid(OrderPaidEvent e, IInventoryUnitOfWork unitOfWork)
    {
        var recipes = unitOfWork.Recipes.GetAll().ToDictionary(r => r.ProductSizeId);
        var names = unitOfWork.Ingredients.GetAll().ToDictionary(i => i.Id, i => i.Name);
        var levels = unitOfWork.Stock.GetLevels(e.BranchId).ToDictionary(l => l.IngredientId);

        foreach (var (ingredientId, amount) in StockDeductionPlanner.Requirements(e.Items, recipes))
        {
            var level = levels.GetValueOrDefault(ingredientId) ?? new StockLevel(e.BranchId, ingredientId, 0, 0);
            level.Deduct(amount, names[ingredientId]);
            unitOfWork.Stock.Save(level);
            unitOfWork.Stock.AddMovement(new StockMovement(e.BranchId, ingredientId, StockMovementType.Sale, -amount,
                level.AvgCost, e.PaidAt, $"Bán đơn #{e.OrderId}"));
        }
    }
}
