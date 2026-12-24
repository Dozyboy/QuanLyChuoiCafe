using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.BanHang;

/// <summary>Use case bán hàng, thanh toán và hủy đơn.</summary>
public class SalesService
{
    private readonly IUnitOfWorkFactory _unitOfWorkFactory;
    private readonly IShiftRepository _shifts;
    private readonly OrderEventPublisher _publisher;
    private readonly Func<DateTime> _clock;

    public SalesService(IUnitOfWorkFactory unitOfWorkFactory, IShiftRepository shifts,
        OrderEventPublisher publisher, Func<DateTime> clock)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
        _shifts = shifts;
        _publisher = publisher;
        _clock = clock;
    }

    /// <summary>QT1: chỉ được bán khi đang mở ca.</summary>
    public Order NewOrder(User cashier)
    {
        cashier.Demand(Permission.Sell);
        var shift = _shifts.FindOpenByCashier(cashier.Id)
                    ?? throw new ShiftException("Hãy mở ca trước khi bán hàng.");
        return new Order(shift.BranchId, shift.Id, cashier.Id);
    }

    /// <summary>QT7: lưu đơn và trừ kho trong CÙNG một giao dịch; một bước lỗi thì không bước nào được ghi.</summary>
    public Payment Checkout(User cashier, Order order, PaymentMethod method, decimal amountReceived)
    {
        cashier.Demand(Permission.Sell);
        var shift = _shifts.FindOpenByCashier(cashier.Id);
        if (shift == null || shift.Id != order.ShiftId)
            throw new ShiftException("Đơn không thuộc ca đang mở của bạn.");

        order.Pay(method, amountReceived, _clock());
        try
        {
            using var unitOfWork = _unitOfWorkFactory.Begin();
            unitOfWork.Orders.Add(order);
            var items = order.Lines.Select(l => new SoldItem(l.ProductSizeId, $"{l.ProductName} ({l.SizeName})", l.Quantity)).ToList();
            _publisher.Publish(new OrderPaidEvent(order.Id, order.BranchId, order.Payment.PaidAt, items), unitOfWork);
            unitOfWork.Commit();
        }
        catch
        {
            order.UndoPayment();   // đơn trong bộ nhớ cũng trở lại bản nháp để thu ngân sửa rồi thử lại
            throw;
        }
        return order.Payment;
    }

    /// <summary>
    /// QT6: người hủy phải có quyền, có lý do, đơn đã thanh toán trong ca còn mở.
    /// QT13: nguyên liệu đã pha chế nên KHÔNG hoàn kho, chỉ đổi trạng thái đơn.
    /// </summary>
    public void Cancel(User manager, int orderId, string reason)
    {
        manager.Demand(Permission.CancelOrder);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Hãy ghi lý do hủy đơn.");

        using var unitOfWork = _unitOfWorkFactory.Begin();
        var state = unitOfWork.Orders.FindState(orderId) ?? throw new ValidationException("Không tìm thấy đơn hàng.");
        if (state.Status != OrderStatus.Paid) throw new ValidationException("Chỉ hủy được đơn đã thanh toán.");
        if (!state.IsShiftOpen) throw new ShiftException("Ca của đơn này đã đóng nên không hủy được.");

        unitOfWork.Orders.MarkCancelled(orderId, reason.Trim(), _clock());
        unitOfWork.Commit();
    }
}
