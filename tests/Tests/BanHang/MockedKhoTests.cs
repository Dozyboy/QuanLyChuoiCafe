using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Events;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Domain.Repositories;
using QuanLyChuoiCafe.Domain.Services;

namespace QuanLyChuoiCafe.Tests.BanHang;

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public bool Committed { get; private set; }
    public IOrderWriter Orders { get; } = new FakeOrderWriter();
    public void Commit() => Committed = true;
    public object GetService(Type serviceType) => null;
    public void Dispose() { }

    private sealed class FakeOrderWriter : IOrderWriter
    {
        public void Add(Order order) => order.Id = 1;
        public OrderSummary FindSummary(int orderId) => null;
        public void MarkCancelled(int orderId, string reason, DateTime cancelledAt) { }
        public void AddCustomerPoints(int customerId, int points) { }
    }
}

internal sealed class FakeUnitOfWorkFactory : IUnitOfWorkFactory
{
    public FakeUnitOfWork Last { get; private set; }

    public IUnitOfWork Begin()
    {
        Last = new FakeUnitOfWork();
        return Last;
    }
}

/// <summary>
/// Test đơn vị của Bán hàng với bản giả của phân hệ Kho (IOrderPaidHandler): không cần CSDL.
/// </summary>
public class SalesWithFakeStockTests
{
    private static (SalesService Service, FakeUnitOfWorkFactory Factory, FakeStockHandler Stock) Build(bool outOfStock)
    {
        var factory = new FakeUnitOfWorkFactory();
        var stock = new FakeStockHandler { OutOfStock = outOfStock };
        var publisher = new OrderEventPublisher();
        publisher.Subscribe(stock);
        var shifts = new FakeShiftRepository { Open = new Shift(1, 1, 2, Sample.Now, 0) };
        return (new SalesService(factory, shifts, publisher, () => Sample.Now), factory, stock);
    }

    [Fact]
    public void Failing_stock_handler_stops_the_commit_and_reverts_the_order()
    {
        var (service, factory, _) = Build(outOfStock: true);
        var order = Sample.Order((25_000, 2));

        Assert.Throws<ValidationException>(() => service.Checkout(Sample.Cashier(), order, PaymentMethod.Cash, 100_000));

        Assert.False(factory.Last.Committed);
        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(0, order.Id);
    }

    [Fact]
    public void Stock_handler_receives_sold_items_before_commit()
    {
        var (service, factory, stock) = Build(outOfStock: false);
        var order = Sample.Order((25_000, 2), (30_000, 1));

        service.Checkout(Sample.Cashier(), order, PaymentMethod.Cash, 100_000);

        var received = Assert.Single(stock.Received);
        Assert.Equal(new[] { 2, 1 }, received.Items.Select(i => i.Quantity));
        Assert.Equal(order.Id, received.OrderId);
        Assert.True(factory.Last.Committed);
    }
}
