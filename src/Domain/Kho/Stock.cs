using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

/// <summary>Tồn kho của một nguyên liệu tại một chi nhánh, kèm giá vốn bình quân gia quyền.</summary>
public class StockLevel
{
    public StockLevel(int branchId, int ingredientId, int quantity, decimal avgCost)
    {
        BranchId = branchId;
        IngredientId = ingredientId;
        Quantity = quantity;
        AvgCost = avgCost;
    }

    public int BranchId { get; }
    public int IngredientId { get; }
    public int Quantity { get; private set; }
    public decimal AvgCost { get; private set; }

    /// <summary>Nhập kho: giá vốn mới = (giá trị tồn cũ + giá trị nhập) / tổng số lượng.</summary>
    public void Receive(int quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new ValidationException("Số lượng nhập phải lớn hơn 0.");
        if (unitPrice < 0) throw new ValidationException("Đơn giá nhập không được âm.");
        var total = Quantity + quantity;
        AvgCost = Math.Round((Quantity * AvgCost + quantity * unitPrice) / total, 2);
        Quantity = total;
    }

    /// <summary>QT9: tồn kho không được âm.</summary>
    public void Deduct(int quantity, string ingredientName)
    {
        if (quantity <= 0) throw new ValidationException("Số lượng xuất phải lớn hơn 0.");
        if (quantity > Quantity) throw new InsufficientStockException(ingredientName, Quantity, quantity);
        Quantity -= quantity;
    }

    /// <summary>Kiểm kê: đặt tồn bằng số đếm thực tế và trả về chênh lệch.</summary>
    public int SetCounted(int actual)
    {
        if (actual < 0) throw new ValidationException("Số đếm thực tế không được âm.");
        var difference = actual - Quantity;
        Quantity = actual;
        return difference;
    }
}

public enum StockMovementType { Purchase = 0, Sale = 1, Waste = 2, Adjustment = 3 }

/// <summary>Một dòng nhật ký kho. Delta dương là vào kho, âm là ra kho; tồn kho luôn bằng tổng Delta.</summary>
public class StockMovement
{
    public StockMovement(int branchId, int ingredientId, StockMovementType type, int delta, decimal unitCost,
        DateTime createdAt, string note)
    {
        BranchId = branchId;
        IngredientId = ingredientId;
        Type = type;
        Delta = delta;
        UnitCost = unitCost;
        CreatedAt = createdAt;
        Note = note;
    }

    public int BranchId { get; }
    public int IngredientId { get; }
    public StockMovementType Type { get; }
    public int Delta { get; }
    public decimal UnitCost { get; }
    public DateTime CreatedAt { get; }
    public string Note { get; }
}
