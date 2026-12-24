using QuanLyChuoiCafe.Domain.Events;
using QuanLyChuoiCafe.Domain.Inventory;
using QuanLyChuoiCafe.Domain.Repositories;
using QuanLyChuoiCafe.Domain.Services;

namespace QuanLyChuoiCafe.Data;

/// <summary>
/// Nơi duy nhất ghép các đối tượng (composition root). Giao diện, bộ nạp dữ liệu mẫu và test đều dùng chung,
/// nên cách nối hai phân hệ qua sự kiện chỉ khai báo một lần.
/// </summary>
public sealed class ServiceGraph
{
    public ServiceGraph(SqliteDatabase database, Func<DateTime> clock)
    {
        Database = database;

        Products = new ProductRepository(database);
        Promotions = new PromotionRepository(database);
        Customers = new CustomerRepository(database);
        Branches = new BranchRepository(database);
        var users = new UserRepository(database);
        ShiftRepository = new ShiftRepository(database);
        var orders = new OrderQuery(database);
        var salesReports = new SalesReportSource(database);

        // Bên nhận sự kiện của phân hệ Kho đăng ký vào chủ thể của phân hệ Bán hàng.
        var stockHandler = new StockLedgerHandler(Products);
        Publisher = new OrderEventPublisher();
        Publisher.Subscribe((IOrderPaidHandler)stockHandler);
        Publisher.Subscribe((IOrderCancelledHandler)stockHandler);

        Auth = new AuthService(users);
        Shifts = new ShiftService(ShiftRepository, clock);
        Sales = new SalesService(new SqliteUnitOfWorkFactory(database), ShiftRepository, Publisher, clock);
        MasterData = new MasterDataService(users, Customers, Promotions, Branches, orders, Products);
        SalesReports = new SalesReportService(salesReports);

        var inventoryFactory = new SqliteInventoryUnitOfWorkFactory(database);
        Inventory = new InventoryService(inventoryFactory, clock);
        StockReports = new StockReportService(inventoryFactory, Inventory, salesReports);
    }

    public SqliteDatabase Database { get; }
    public IProductRepository Products { get; }
    public IPromotionRepository Promotions { get; }
    public ICustomerRepository Customers { get; }
    public IBranchRepository Branches { get; }
    public IShiftRepository ShiftRepository { get; }
    public OrderEventPublisher Publisher { get; }
    public AuthService Auth { get; }
    public ShiftService Shifts { get; }
    public SalesService Sales { get; }
    public MasterDataService MasterData { get; }
    public SalesReportService SalesReports { get; }
    public InventoryService Inventory { get; }
    public StockReportService StockReports { get; }
}
