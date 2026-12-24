namespace QuanLyChuoiCafe.Domain.Chung;

/// <summary>Doanh thu do phân hệ Bán hàng cung cấp cho báo cáo lãi gộp của Kho (cầu nối Bán hàng → Kho).</summary>
public interface IRevenueSource
{
    /// <summary>Doanh thu đơn đã thanh toán và chưa hủy, gom theo tháng (khóa là ngày đầu tháng).</summary>
    IReadOnlyDictionary<DateTime, decimal> GetMonthlyRevenue(int branchId, DateTime from, DateTime toExclusive);
}
