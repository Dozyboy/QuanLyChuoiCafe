using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

/// <summary>Tính lượng nguyên liệu một đơn cần dùng. Hàm thuần, không đụng CSDL nên test được trực tiếp.</summary>
public static class StockDeductionPlanner
{
    /// <summary>Số ly nhân định lượng, cộng dồn theo nguyên liệu. Kết quả: mã nguyên liệu → lượng cần.</summary>
    public static IReadOnlyDictionary<int, int> Requirements(IEnumerable<SoldItem> items, IReadOnlyDictionary<int, Recipe> recipes)
    {
        var totals = new SortedDictionary<int, int>();
        foreach (var item in items)
        {
            // QT8: món chưa có công thức thì không bán được.
            if (!recipes.TryGetValue(item.ProductSizeId, out var recipe))
                throw new MissingRecipeException(item.ProductName);

            foreach (var line in recipe.Lines)
                totals[line.IngredientId] = totals.GetValueOrDefault(line.IngredientId) + line.Quantity * item.Quantity;
        }
        return totals;
    }
}
