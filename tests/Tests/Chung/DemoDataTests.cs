namespace QuanLyChuoiCafe.Tests;

/// <summary>Kiểm tra bộ nạp dữ liệu mẫu và tính nhất quán của dữ liệu nhiều tháng.</summary>
public sealed class DemoDataTests : IDisposable
{
    private static readonly DateTime From = new(2026, 9, 1);
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public void Seeded_months_are_consistent_between_sales_and_stock()
    {
        var to = new DateTime(2026, 10, 31);
        var summary = new DemoDataSeeder(_w.Db).Run(From, to);

        Assert.True(summary.TotalRows >= 120);
        Assert.All(summary.RowCounts, table => Assert.True(table.Value > 0, $"Bảng {table.Key} chưa có dữ liệu."));
        Assert.True(summary.OrdersCancelled > 0);
        Assert.Equal(2, _w.Scalar("SELECT COUNT(DISTINCT strftime('%Y-%m', paid_at)) FROM payments"));

        // Tồn hiện tại = tổng delta của nhật ký kho, ở mọi chi nhánh và mọi nguyên liệu.
        Assert.Equal(0, _w.Scalar(@"
            SELECT COUNT(*) FROM stock_levels l
            WHERE l.quantity <> (SELECT SUM(delta) FROM stock_movements m
                                 WHERE m.branch_id = l.branch_id AND m.ingredient_id = l.ingredient_id)"));

        // Tổng doanh thu của BC01 = tổng tiền các đơn chưa hủy trong CSDL.
        var expected = _w.Scalar(@"SELECT SUM(p.amount_due) FROM payments p JOIN orders o ON o.id = p.order_id
                                   JOIN shifts s ON s.id = o.shift_id WHERE o.status = 1 AND s.branch_id = 1");
        Assert.Equal((decimal)expected, _w.Graph.SalesReports.DailyRevenue(_w.Manager, 1, From, to).Rows.Last()[4]);
    }

    [Fact]
    public void Seeder_refuses_to_run_twice()
    {
        var seeder = new DemoDataSeeder(_w.Db);
        seeder.Run(From, From.AddDays(13));
        Assert.Throws<ValidationException>(() => seeder.Run(From, From.AddDays(13)));
    }
}
