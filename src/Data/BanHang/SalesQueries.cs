using System.Globalization;
using QuanLyChuoiCafe.Domain.BanHang;

namespace QuanLyChuoiCafe.Data;

/// <summary>Truy vấn chỉ đọc cho hóa đơn: mỗi hàm là một câu JOIN duy nhất.</summary>
public class OrderQuery : IOrderQuery
{
    private readonly SqliteDatabase _db;
    public OrderQuery(SqliteDatabase db) => _db = db;

    public IReadOnlyList<OrderListItem> Search(int? branchId, DateTime from, DateTime toExclusive, OrderStatus? status)
    {
        using var connection = _db.Open();
        return connection.Command(null, @"
            SELECT o.id, u.full_name, o.status, p.amount_due, o.discount, p.paid_at, p.method, COALESCE(o.cancel_reason, '')
            FROM orders o
            JOIN shifts s ON s.id = o.shift_id
            JOIN users u ON u.id = s.cashier_id
            JOIN payments p ON p.order_id = o.id
            WHERE ($branch IS NULL OR s.branch_id = $branch) AND p.paid_at >= $from AND p.paid_at < $to
              AND ($status IS NULL OR o.status = $status)
            ORDER BY p.paid_at DESC, o.id DESC",
            ("$branch", branchId), ("$from", SqliteDatabase.ToText(from)), ("$to", SqliteDatabase.ToText(toExclusive)),
            ("$status", (int?)status))
            .ReadAll(r => new OrderListItem(r.GetInt32(0), r.GetString(1), (OrderStatus)r.GetInt32(2), r.GetInt64(3), r.GetInt64(4),
                SqliteDatabase.ToDateTime(r.GetString(5)), (PaymentMethod)r.GetInt32(6), r.GetString(7)));
    }

    public IReadOnlyList<OrderLineView> GetLines(int orderId)
    {
        using var connection = _db.Open();
        return connection.Command(null, @"
            SELECT pr.name, ps.name, ol.quantity, ol.unit_price
            FROM order_lines ol
            JOIN product_sizes ps ON ps.id = ol.product_size_id
            JOIN products pr ON pr.id = ps.product_id
            WHERE ol.order_id = $o ORDER BY pr.name, ps.name", ("$o", orderId))
            .ReadAll(r => new OrderLineView(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetInt64(3)));
    }
}

/// <summary>Nguồn dữ liệu báo cáo bán hàng; chỉ tính đơn đã thanh toán và chưa hủy.</summary>
public class SalesReportSource : ISalesReportSource
{
    private readonly SqliteDatabase _db;
    public SalesReportSource(SqliteDatabase db) => _db = db;

    public IReadOnlyList<DailyRevenueRow> GetDailyRevenue(int branchId, DateTime from, DateTime toExclusive)
    {
        using var connection = _db.Open();
        return connection.Command(null, @"
            SELECT date(p.paid_at), COUNT(*), SUM(p.amount_due + o.discount), SUM(o.discount), SUM(p.amount_due),
                   SUM(CASE WHEN p.method = 0 THEN p.amount_due ELSE 0 END),
                   SUM(CASE WHEN p.method = 1 THEN p.amount_due ELSE 0 END)
            FROM orders o JOIN shifts s ON s.id = o.shift_id JOIN payments p ON p.order_id = o.id
            WHERE o.status = 1 AND s.branch_id = $b AND p.paid_at >= $from AND p.paid_at < $to
            GROUP BY date(p.paid_at) ORDER BY date(p.paid_at)",
            ("$b", branchId), ("$from", SqliteDatabase.ToText(from)), ("$to", SqliteDatabase.ToText(toExclusive)))
            .ReadAll(r => new DailyRevenueRow(DateTime.ParseExact(r.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.GetInt32(1), r.GetInt64(2), r.GetInt64(3), r.GetInt64(4), r.GetInt64(5), r.GetInt64(6)));
    }

    public IReadOnlyList<TopProductRow> GetTopProducts(int branchId, DateTime from, DateTime toExclusive)
    {
        using var connection = _db.Open();
        return connection.Command(null, @"
            SELECT pr.name, SUM(ol.quantity), SUM(ol.quantity * ol.unit_price)
            FROM order_lines ol
            JOIN orders o ON o.id = ol.order_id
            JOIN payments p ON p.order_id = o.id
            JOIN shifts s ON s.id = o.shift_id
            JOIN product_sizes ps ON ps.id = ol.product_size_id
            JOIN products pr ON pr.id = ps.product_id
            WHERE o.status = 1 AND s.branch_id = $b AND p.paid_at >= $from AND p.paid_at < $to
            GROUP BY pr.id ORDER BY SUM(ol.quantity) DESC, pr.name",
            ("$b", branchId), ("$from", SqliteDatabase.ToText(from)), ("$to", SqliteDatabase.ToText(toExclusive)))
            .ReadAll(r => new TopProductRow(r.GetString(0), r.GetInt32(1), r.GetInt64(2)));
    }

    public IReadOnlyDictionary<DateTime, decimal> GetMonthlyRevenue(int branchId, DateTime from, DateTime toExclusive)
    {
        using var connection = _db.Open();
        return connection.Command(null, @"
            SELECT strftime('%Y-%m', p.paid_at), SUM(p.amount_due)
            FROM orders o JOIN shifts s ON s.id = o.shift_id JOIN payments p ON p.order_id = o.id
            WHERE o.status = 1 AND s.branch_id = $b AND p.paid_at >= $from AND p.paid_at < $to
            GROUP BY strftime('%Y-%m', p.paid_at)",
            ("$b", branchId), ("$from", SqliteDatabase.ToText(from)), ("$to", SqliteDatabase.ToText(toExclusive)))
            .ReadAll(r => (Month: DateTime.ParseExact(r.GetString(0) + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Revenue: (decimal)r.GetInt64(1)))
            .ToDictionary(x => x.Month, x => x.Revenue);
    }
}
