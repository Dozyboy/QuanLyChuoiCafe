using QuanLyChuoiCafe.Domain.Kho;

namespace QuanLyChuoiCafe.Domain.Chung;

// Mẫu Observer, cũng là HỢP ĐỒNG ghép nối giữa phân hệ Bán hàng (TV1) và Kho (TV2).
// Bán hàng chỉ phát sự kiện, không biết phân hệ Kho xử lý thế nào.

public sealed record SoldItem(int ProductSizeId, string ProductName, int Quantity);

public sealed record OrderPaidEvent(int OrderId, int BranchId, DateTime PaidAt, IReadOnlyList<SoldItem> Items);

/// <summary>
/// Bên nhận (Observer). Được gọi TRONG giao dịch thanh toán và chỉ thấy các repository của Kho.
/// Ném DomainException thì toàn bộ đơn bị hoàn tác (ví dụ: không đủ nguyên liệu).
/// </summary>
public interface IOrderPaidHandler
{
    void OnOrderPaid(OrderPaidEvent e, IInventoryUnitOfWork unitOfWork);
}

/// <summary>Chủ thể (Subject) của mẫu Observer.</summary>
public class OrderEventPublisher
{
    private readonly List<IOrderPaidHandler> _handlers = new();

    public void Subscribe(IOrderPaidHandler handler)
    {
        if (!_handlers.Contains(handler)) _handlers.Add(handler);
    }

    public void Publish(OrderPaidEvent e, IInventoryUnitOfWork unitOfWork)
    {
        foreach (var handler in _handlers) handler.OnOrderPaid(e, unitOfWork);
    }
}
