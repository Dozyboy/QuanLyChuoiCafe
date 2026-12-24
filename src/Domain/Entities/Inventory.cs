using QuanLyChuoiCafe.Domain.Exceptions;

namespace QuanLyChuoiCafe.Domain.Entities;

// Phân hệ Kho. Số lượng tính theo đơn vị cơ bản của nguyên liệu (g, ml, cái); làm tròn 3 chữ số thập phân.

public class Ingredient
{
    public Ingredient(int id, string name, string unit, decimal minStock)
    {
        Id = id;
        Update(name, unit, minStock);
    }

    public int Id { get; set; }
    public string Name { get; private set; }
    public string Unit { get; private set; }
    public decimal MinStock { get; private set; }

    public void Update(string name, string unit, decimal minStock)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên nguyên liệu không được để trống.");
        if (string.IsNullOrWhiteSpace(unit)) throw new ValidationException("Đơn vị tính không được để trống.");
        if (minStock < 0) throw new ValidationException("Mức tồn tối thiểu không được âm.");
        Name = name.Trim();
        Unit = unit.Trim();
        MinStock = minStock;
    }

    public override string ToString() => $"{Name} ({Unit})";
}

public class Supplier
{
    public Supplier(int id, string name, string phone, string address)
    {
        Id = id;
        Update(name, phone, address);
    }

    public int Id { get; set; }
    public string Name { get; private set; }
    public string Phone { get; private set; }
    public string Address { get; private set; }

    public void Update(string name, string phone, string address)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên nhà cung cấp không được để trống.");
        phone = (phone ?? "").Trim();
        if (phone.Length > 0 && (phone.Length < 9 || phone.Length > 11 || !phone.All(char.IsDigit)))
            throw new ValidationException("Số điện thoại phải gồm 9 đến 11 chữ số.");
        Name = name.Trim();
        Phone = phone;
        Address = (address ?? "").Trim();
    }

    public override string ToString() => Name;
}

/// <summary>Giá nhập một đơn vị nguyên liệu của một nhà cung cấp (quan hệ n-n có thuộc tính).</summary>
public sealed record SupplierIngredient(int SupplierId, int IngredientId, decimal Price);

public class RecipeLine
{
    public RecipeLine(int ingredientId, decimal quantity)
    {
        if (quantity <= 0) throw new ValidationException("Định lượng phải lớn hơn 0.");
        IngredientId = ingredientId;
        Quantity = Math.Round(quantity, 3);
    }

    public int IngredientId { get; }
    public decimal Quantity { get; }
}

/// <summary>Công thức định lượng cho một món ở một size (quan hệ n-n Món-size với Nguyên liệu).</summary>
public class Recipe
{
    public Recipe(int productSizeId, IEnumerable<RecipeLine> lines)
    {
        var list = (lines ?? Enumerable.Empty<RecipeLine>()).ToList();
        if (list.Count == 0) throw new ValidationException("Công thức phải có ít nhất một nguyên liệu.");
        if (list.GroupBy(l => l.IngredientId).Any(g => g.Count() > 1))
            throw new ValidationException("Mỗi nguyên liệu chỉ xuất hiện một lần trong công thức.");
        ProductSizeId = productSizeId;
        Lines = list;
    }

    public int ProductSizeId { get; }
    public IReadOnlyList<RecipeLine> Lines { get; }
}

/// <summary>Tồn kho của một nguyên liệu tại một chi nhánh, kèm giá vốn bình quân gia quyền.</summary>
public class StockLevel
{
    public StockLevel(int branchId, int ingredientId, decimal quantity, decimal avgCost)
    {
        BranchId = branchId;
        IngredientId = ingredientId;
        Quantity = Math.Round(quantity, 3);
        AvgCost = avgCost;
    }

    public int BranchId { get; }
    public int IngredientId { get; }
    public decimal Quantity { get; private set; }
    public decimal AvgCost { get; private set; }

    public void Receive(decimal quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new ValidationException("Số lượng nhập phải lớn hơn 0.");
        if (unitPrice < 0) throw new ValidationException("Đơn giá nhập không được âm.");
        var total = Quantity + quantity;
        AvgCost = Math.Round((Quantity * AvgCost + quantity * unitPrice) / total, 2);
        Quantity = Math.Round(total, 3);
    }

    /// <summary>Quy tắc: tồn kho không được âm.</summary>
    public void Deduct(decimal quantity, string ingredientName)
    {
        if (quantity <= 0) throw new ValidationException("Số lượng xuất phải lớn hơn 0.");
        if (quantity > Quantity) throw new InsufficientStockException(ingredientName, Quantity, quantity);
        Quantity = Math.Round(Quantity - quantity, 3);
    }

    /// <summary>Chỉnh tồn theo chênh lệch kiểm kê. Cộng vào tồn hiện tại để không mất phần bán, nhập phát sinh trong lúc kiểm.</summary>
    public void Adjust(decimal difference, string ingredientName)
    {
        if (Quantity + difference < 0)
            throw new ValidationException($"Chỉnh \"{ingredientName}\" theo phiếu này sẽ làm tồn âm. Hãy lập phiếu kiểm kê mới.");
        Quantity = Math.Round(Quantity + difference, 3);
    }
}

public enum StockMovementType
{
    Purchase = 0,
    Sale = 1,
    CancelledWaste = 2,
    Waste = 3,
    TransferOut = 4,
    TransferIn = 5,
    Adjustment = 6
}

/// <summary>Một dòng nhật ký kho. Delta là ảnh hưởng tới tồn kho (có thể bằng 0), Amount là lượng liên quan.</summary>
public class StockMovement
{
    public StockMovement(int branchId, int ingredientId, StockMovementType type, decimal amount, decimal delta,
        decimal unitCost, DateTime createdAt, int? refId = null, string note = null)
    {
        BranchId = branchId;
        IngredientId = ingredientId;
        Type = type;
        Amount = Math.Round(amount, 3);
        Delta = Math.Round(delta, 3);
        UnitCost = unitCost;
        CreatedAt = createdAt;
        RefId = refId;
        Note = note;
    }

    public int Id { get; set; }
    public int BranchId { get; }
    public int IngredientId { get; }
    public StockMovementType Type { get; }
    public decimal Amount { get; }
    public decimal Delta { get; }
    public decimal UnitCost { get; }
    public DateTime CreatedAt { get; }
    public int? RefId { get; }
    public string Note { get; }
}

public enum ReceiptStatus { Draft = 0, Approved = 1 }

public class PurchaseLine
{
    public PurchaseLine(int ingredientId, decimal quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new ValidationException("Số lượng nhập phải lớn hơn 0.");
        if (unitPrice < 0) throw new ValidationException("Đơn giá nhập không được âm.");
        IngredientId = ingredientId;
        Quantity = Math.Round(quantity, 3);
        UnitPrice = unitPrice;
    }

    public int IngredientId { get; }
    public decimal Quantity { get; }
    public decimal UnitPrice { get; }
    public decimal LineTotal => Quantity * UnitPrice;
}

/// <summary>Phiếu nhập kho. Quy tắc: phiếu đã duyệt không được sửa.</summary>
public class PurchaseReceipt
{
    private readonly List<PurchaseLine> _lines = new();

    public PurchaseReceipt(int id, int supplierId, int branchId, DateTime createdAt,
        ReceiptStatus status = ReceiptStatus.Draft, DateTime? approvedAt = null, IEnumerable<PurchaseLine> lines = null)
    {
        Id = id;
        SupplierId = supplierId;
        BranchId = branchId;
        CreatedAt = createdAt;
        Status = status;
        ApprovedAt = approvedAt;
        if (lines != null) _lines.AddRange(lines);
    }

    public int Id { get; set; }
    public int SupplierId { get; }
    public int BranchId { get; }
    public DateTime CreatedAt { get; }
    public ReceiptStatus Status { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public IReadOnlyList<PurchaseLine> Lines => _lines;
    public decimal Total => _lines.Sum(l => l.LineTotal);

    public void AddLine(int ingredientId, decimal quantity, decimal unitPrice)
    {
        EnsureDraft();
        if (_lines.Any(l => l.IngredientId == ingredientId))
            throw new ValidationException("Nguyên liệu này đã có trong phiếu, hãy xóa dòng cũ trước khi thêm lại.");
        _lines.Add(new PurchaseLine(ingredientId, quantity, unitPrice));
    }

    public void RemoveLine(int ingredientId)
    {
        EnsureDraft();
        if (_lines.RemoveAll(l => l.IngredientId == ingredientId) == 0)
            throw new ValidationException("Không có dòng nào của nguyên liệu này trong phiếu.");
    }

    public void Approve(DateTime at)
    {
        EnsureDraft();
        if (_lines.Count == 0) throw new ValidationException("Phiếu nhập chưa có dòng nào.");
        Status = ReceiptStatus.Approved;
        ApprovedAt = at;
    }

    private void EnsureDraft()
    {
        if (Status != ReceiptStatus.Draft) throw new ValidationException("Phiếu nhập đã duyệt, không được sửa.");
    }
}

public enum StockTakeStatus { Draft = 0, Approved = 1 }

public class StockTakeLine
{
    public StockTakeLine(int ingredientId, decimal bookQty, decimal? actualQty = null, string reason = null)
    {
        IngredientId = ingredientId;
        BookQty = Math.Round(bookQty, 3);
        ActualQty = actualQty;
        Reason = reason;
    }

    public int IngredientId { get; }
    public decimal BookQty { get; }
    public decimal? ActualQty { get; private set; }
    public string Reason { get; private set; }
    public bool IsCounted => ActualQty != null;
    public decimal Difference => (ActualQty ?? BookQty) - BookQty;

    internal void Count(decimal actual, string reason)
    {
        if (actual < 0) throw new ValidationException("Số đếm thực tế không được âm.");
        ActualQty = Math.Round(actual, 3);
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}

/// <summary>Phiếu kiểm kê. Quy tắc: dòng có chênh lệch phải có lý do, và cần quản lý duyệt.</summary>
public class StockTake
{
    private readonly List<StockTakeLine> _lines;

    public StockTake(int id, int branchId, DateTime takenAt, IEnumerable<StockTakeLine> lines,
        StockTakeStatus status = StockTakeStatus.Draft, DateTime? approvedAt = null, int? approvedBy = null)
    {
        Id = id;
        BranchId = branchId;
        TakenAt = takenAt;
        _lines = lines.ToList();
        Status = status;
        ApprovedAt = approvedAt;
        ApprovedBy = approvedBy;
    }

    public int Id { get; set; }
    public int BranchId { get; }
    public DateTime TakenAt { get; }
    public StockTakeStatus Status { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public int? ApprovedBy { get; private set; }
    public IReadOnlyList<StockTakeLine> Lines => _lines;

    public void SetActual(int ingredientId, decimal actual, string reason)
    {
        EnsureDraft();
        var line = _lines.FirstOrDefault(l => l.IngredientId == ingredientId)
                   ?? throw new ValidationException("Nguyên liệu không có trong phiếu kiểm kê.");
        line.Count(actual, reason);
    }

    /// <summary>Kiểm tra đủ điều kiện duyệt rồi chuyển trạng thái. Việc chỉnh tồn do dịch vụ thực hiện.</summary>
    public void Approve(int approverId, DateTime at)
    {
        EnsureDraft();
        if (_lines.Any(l => !l.IsCounted))
            throw new ValidationException("Còn nguyên liệu chưa nhập số đếm thực tế.");
        var missing = _lines.FirstOrDefault(l => l.Difference != 0 && string.IsNullOrWhiteSpace(l.Reason));
        if (missing != null)
            throw new ValidationException("Dòng có chênh lệch phải ghi lý do trước khi duyệt.");
        Status = StockTakeStatus.Approved;
        ApprovedAt = at;
        ApprovedBy = approverId;
    }

    private void EnsureDraft()
    {
        if (Status != StockTakeStatus.Draft) throw new ValidationException("Phiếu kiểm kê đã duyệt, không được sửa.");
    }
}
