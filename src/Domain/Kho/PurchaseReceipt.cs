using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

public enum ReceiptStatus { Draft = 0, Approved = 1 }

public class PurchaseLine
{
    public PurchaseLine(int ingredientId, int quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new ValidationException("Số lượng nhập phải lớn hơn 0.");
        if (unitPrice < 0) throw new ValidationException("Đơn giá nhập không được âm.");
        IngredientId = ingredientId;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public int IngredientId { get; }
    public int Quantity { get; }
    public decimal UnitPrice { get; }
    public decimal LineTotal => Quantity * UnitPrice;
}

/// <summary>Phiếu nhập kho. QT11: phiếu đã duyệt không được sửa.</summary>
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

    public void AddLine(int ingredientId, int quantity, decimal unitPrice)
    {
        EnsureDraft();
        if (_lines.Any(l => l.IngredientId == ingredientId))
            throw new ValidationException("Nguyên liệu này đã có trong phiếu, hãy xóa dòng cũ trước khi thêm lại.");
        _lines.Add(new PurchaseLine(ingredientId, quantity, unitPrice));
    }

    public void RemoveLine(int ingredientId)
    {
        EnsureDraft();
        _lines.RemoveAll(l => l.IngredientId == ingredientId);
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
