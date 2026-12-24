using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Events;
using QuanLyChuoiCafe.Domain.Exceptions;

namespace QuanLyChuoiCafe.Domain.Inventory;

public sealed record IngredientUse(int IngredientId, decimal Amount);

/// <summary>
/// Tính toán thuần (không đụng CSDL) cho việc trừ kho theo công thức. Tách riêng để test không cần SQLite.
/// </summary>
public static class StockDeductionPlanner
{
    /// <summary>Nhu cầu nguyên liệu của một đơn: số ly nhân định lượng, gom theo nguyên liệu.</summary>
    public static IReadOnlyList<IngredientUse> Requirements(IEnumerable<SoldItem> items,
        IReadOnlyDictionary<int, Recipe> recipes, Func<int, string> sizeName)
    {
        var totals = new Dictionary<int, decimal>();
        foreach (var item in items)
        {
            if (!recipes.TryGetValue(item.ProductSizeId, out var recipe))
                throw new MissingRecipeException(sizeName(item.ProductSizeId));

            foreach (var line in recipe.Lines)
            {
                totals.TryGetValue(line.IngredientId, out var current);
                totals[line.IngredientId] = current + line.Quantity * item.Quantity;
            }
        }
        return totals.OrderBy(t => t.Key).Select(t => new IngredientUse(t.Key, Math.Round(t.Value, 3))).ToList();
    }

    /// <summary>Trừ tồn trong bộ nhớ và trả về các dòng nhật ký; thiếu nguyên liệu thì ném InsufficientStockException.</summary>
    public static IReadOnlyList<StockMovement> Deduct(int branchId, DateTime at, int orderId,
        IReadOnlyList<IngredientUse> uses, IDictionary<int, StockLevel> levels, Func<int, string> ingredientName)
    {
        var movements = new List<StockMovement>();
        foreach (var use in uses)
        {
            if (!levels.TryGetValue(use.IngredientId, out var level))
            {
                level = new StockLevel(branchId, use.IngredientId, 0, 0);
                levels[use.IngredientId] = level;
            }
            level.Deduct(use.Amount, ingredientName(use.IngredientId));
            movements.Add(new StockMovement(branchId, use.IngredientId, StockMovementType.Sale, use.Amount,
                -use.Amount, level.AvgCost, at, orderId, $"Bán đơn #{orderId}"));
        }
        return movements;
    }

    /// <summary>
    /// Hủy đơn đã pha chế: nguyên liệu đã dùng nên KHÔNG hoàn kho, chỉ ghi nhận hao hụt (Delta = 0).
    /// Lượng và giá vốn lấy từ chính các dòng đã trừ lúc bán, nên đổi công thức hay nhập giá mới sau đó không làm lệch báo cáo.
    /// </summary>
    public static IReadOnlyList<StockMovement> Waste(DateTime at, int orderId, IEnumerable<StockMovement> sales, string reason) =>
        sales.Select(s => new StockMovement(s.BranchId, s.IngredientId, StockMovementType.CancelledWaste, s.Amount, 0,
            s.UnitCost, at, orderId, $"Hủy đơn #{orderId}: {reason}")).ToList();
}
