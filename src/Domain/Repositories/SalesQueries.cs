using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.Domain.Repositories;

public interface IBranchRepository
{
    IReadOnlyList<Branch> GetAll();
}

public sealed record OrderListItem(int Id, int ShiftId, int BranchId, string BranchName, string CashierName,
    string CustomerName, OrderStatus Status, decimal Total, decimal Discount, DateTime PaidAt, PaymentMethod Method,
    string CancelReason);

public sealed record OrderLineView(string ProductName, string SizeName, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Truy vấn chỉ đọc cho form hóa đơn và khách hàng.</summary>
public interface IOrderQuery
{
    IReadOnlyList<OrderListItem> Search(int? branchId, DateTime from, DateTime toExclusive, OrderStatus? status);
    IReadOnlyList<OrderListItem> GetByCustomer(int customerId);
    IReadOnlyList<OrderLineView> GetLines(int orderId);
    bool IsShiftOpen(int shiftId);
}

public sealed record DailyRevenueRow(DateTime Date, int Orders, decimal Gross, decimal Discount, decimal Revenue,
    decimal Cash, decimal Transfer);

public sealed record TopProductRow(string ProductName, int Quantity, decimal Revenue);

/// <summary>Nguồn dữ liệu cho báo cáo bán hàng, đồng thời cung cấp doanh thu cho báo cáo lãi gộp của Kho.</summary>
public interface ISalesReportSource : IRevenueSource
{
    IReadOnlyList<DailyRevenueRow> GetDailyRevenue(int branchId, DateTime from, DateTime toExclusive);
    IReadOnlyList<TopProductRow> GetTopProducts(int branchId, DateTime from, DateTime toExclusive);
}
