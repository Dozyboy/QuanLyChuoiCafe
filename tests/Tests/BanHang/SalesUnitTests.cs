namespace QuanLyChuoiCafe.Tests.BanHang;

public class DiscountTests                                                       // QT4, mẫu Strategy
{
    [Theory]
    [InlineData(99_000, 0)]        // ngay dưới ngưỡng
    [InlineData(100_000, 10_000)]  // đúng ngưỡng
    [InlineData(200_000, 20_000)]
    public void Percent_discount_applies_from_minimum_order(int price, int expected)
    {
        var order = Sample.Order((price, 1));
        order.ApplyDiscount(new PercentDiscount("10%", 10, 100_000));
        Assert.Equal(expected, order.DiscountAmount);
    }

    [Fact]
    public void Discount_never_exceeds_subtotal()
    {
        var order = Sample.Order((15_000, 1));
        order.ApplyDiscount(new FixedAmountDiscount("Giảm 20k", 20_000));
        Assert.Equal(15_000, order.DiscountAmount);
        Assert.Equal(0, order.Total);
    }

    [Fact]
    public void Expired_promotion_is_rejected()
    {
        var promotion = new Promotion(1, "Cũ", PromotionType.Percent, 10, 0, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));
        Assert.Throws<ValidationException>(() => DiscountSelector.For(promotion, Sample.Now));
    }
}

public class OrderTests
{
    [Fact]
    public void Adding_same_size_merges_lines()
    {
        var product = new Product(1, "Cà phê", 1);
        var size = new ProductSize(1, 1, "M", 25_000);
        var order = new Order(1, 1, 1);
        order.AddItem(product, size, 1);
        order.AddItem(product, size, 2);

        Assert.Single(order.Lines);
        Assert.Equal(75_000, order.Subtotal);
    }

    [Theory]                                                                     // QT2
    [InlineData(0)]
    [InlineData(101)]
    public void Quantity_outside_1_to_100_is_rejected(int quantity) =>
        Assert.Throws<ValidationException>(() => Sample.Order((25_000, quantity)));

    [Fact]
    public void Empty_order_cannot_be_paid() =>                                  // QT2
        Assert.Throws<ValidationException>(() => Sample.Order().Pay(PaymentMethod.Cash, 0, Sample.Now));

    [Fact]
    public void Line_keeps_price_at_time_of_sale()                               // QT3
    {
        var product = new Product(1, "Cà phê", 1);
        var size = new ProductSize(1, 1, "M", 25_000);
        var order = new Order(1, 1, 1);
        order.AddItem(product, size, 1);
        size.ChangePrice(30_000);

        Assert.Equal(25_000, order.Subtotal);
    }

    [Theory]                                                                     // QT5
    [InlineData(PaymentMethod.Cash, 49_999)]          // tiền mặt thiếu
    [InlineData(PaymentMethod.BankTransfer, 50_001)]  // chuyển khoản thừa
    public void Wrong_amount_is_rejected_and_order_stays_draft(PaymentMethod method, int received)
    {
        var order = Sample.Order((25_000, 2));
        Assert.Throws<ValidationException>(() => order.Pay(method, received, Sample.Now));
        Assert.Equal(OrderStatus.Draft, order.Status);
    }

    [Fact]
    public void Paid_order_returns_change_and_cannot_be_edited()                 // QT5, QT6
    {
        var order = Sample.Order((25_000, 2));
        order.Pay(PaymentMethod.Cash, 100_000, Sample.Now);

        Assert.Equal(50_000, order.Payment.Change);
        Assert.Throws<ValidationException>(() => order.RemoveItem(1));
    }
}

public class ShiftAndAccessTests
{
    [Fact]
    public void Cashier_cannot_open_two_shifts()                                 // QT1
    {
        var service = new ShiftService(new FakeShiftRepository(), () => Sample.Now);
        service.Open(Sample.Cashier, 500_000);
        Assert.Throws<ShiftException>(() => service.Open(Sample.Cashier, 500_000));
    }

    [Fact]
    public void Closing_shift_reports_cash_difference()
    {
        var service = new ShiftService(new FakeShiftRepository { CashSales = 200_000 }, () => Sample.Now);
        service.Open(Sample.Cashier, 500_000);
        Assert.Equal(-10_000, service.Close(Sample.Cashier, 690_000).Difference);
    }

    [Fact]
    public void Password_hash_verifies_only_the_right_password()
    {
        var hash = PasswordHasher.Hash("mat-khau-thu");
        Assert.True(PasswordHasher.Verify("mat-khau-thu", hash));
        Assert.False(PasswordHasher.Verify("sai", hash));
        Assert.NotEqual(hash, PasswordHasher.Hash("mat-khau-thu"));   // muối ngẫu nhiên
    }
}

/// <summary>Bán hàng với bản giả của phân hệ Kho (IOrderPaidHandler): không cần CSDL.</summary>
public class SalesWithFakeStockTests
{
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeStockHandler _stock = new();
    private readonly SalesService _sales;

    public SalesWithFakeStockTests()
    {
        var publisher = new OrderEventPublisher();
        publisher.Subscribe(_stock);
        var shifts = new FakeShiftRepository { Open = new Shift(1, 1, 2, Sample.Now, 0) };
        _sales = new SalesService(_unitOfWork, shifts, publisher, () => Sample.Now);
    }

    [Fact]
    public void Failing_stock_handler_stops_the_commit_and_reverts_the_order()   // QT7
    {
        _stock.OutOfStock = true;
        var order = Sample.Order((25_000, 2));

        Assert.Throws<InsufficientStockException>(() => _sales.Checkout(Sample.Cashier, order, PaymentMethod.Cash, 100_000));

        Assert.False(_unitOfWork.Committed);
        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(0, order.Id);
    }

    [Fact]
    public void Stock_handler_receives_the_sold_items()                          // mẫu Observer
    {
        var order = Sample.Order((25_000, 2), (30_000, 1));

        _sales.Checkout(Sample.Cashier, order, PaymentMethod.Cash, 100_000);

        var received = Assert.Single(_stock.Received);
        Assert.Equal(order.Id, received.OrderId);
        Assert.Equal(new[] { 2, 1 }, received.Items.Select(i => i.Quantity));
        Assert.True(_unitOfWork.Committed);
    }

    [Fact]
    public void Stock_keeper_is_not_allowed_to_sell() =>
        Assert.Throws<PermissionDeniedException>(() => _sales.NewOrder(Sample.StockKeeper));

    [Fact]
    public void Cancelling_needs_permission_and_a_reason()                       // QT6
    {
        Assert.Throws<PermissionDeniedException>(() => _sales.Cancel(Sample.Cashier, 1, "Khách đổi ý"));
        Assert.Throws<ValidationException>(() => _sales.Cancel(Sample.Manager, 1, " "));
    }
}
