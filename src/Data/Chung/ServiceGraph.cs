using QuanLyChuoiCafe.Domain.BanHang;
using QuanLyChuoiCafe.Domain.Chung;
using QuanLyChuoiCafe.Domain.Kho;

namespace QuanLyChuoiCafe.Data;

/// <summary>
/// Nơi duy nhất ghép các đối tượng (composition root). Giao diện, bộ nạp dữ liệu mẫu và test đều dùng chung,
/// nên cách nối hai phân hệ qua sự kiện chỉ khai báo một lần.
/// </summary>
public sealed class ServiceGraph
{
    public ServiceGraph(SqliteDatabase database, Func<DateTime> clock)
    {
        var unitOfWork = new SqliteUnitOfWorkFactory(database);
        var users = new UserRepository(database);
        var shifts = new ShiftRepository(database);
        var salesReports = new SalesReportSource(database);
        Products = new ProductRepository(database);
        Promotions = new PromotionRepository(database);

        // Phân hệ Kho đăng ký nhận sự kiện "đơn đã thanh toán" của phân hệ Bán hàng.
        var publisher = new OrderEventPublisher();
        publisher.Subscribe(new StockLedgerHandler());

        Auth = new AuthService(users);
        Shifts = new ShiftService(shifts, clock);
        Sales = new SalesService(unitOfWork, shifts, publisher, clock);
        MasterData = new MasterDataService(users, Promotions, new BranchRepository(database), new OrderQuery(database), Products);
        SalesReports = new SalesReportService(salesReports);

        Inventory = new InventoryService(unitOfWork, clock);
        StockReports = new StockReportService(unitOfWork, Inventory, salesReports);
    }

    public IProductRepository Products { get; }
    public IPromotionRepository Promotions { get; }
    public AuthService Auth { get; }
    public ShiftService Shifts { get; }
    public SalesService Sales { get; }
    public MasterDataService MasterData { get; }
    public SalesReportService SalesReports { get; }
    public InventoryService Inventory { get; }
    public StockReportService StockReports { get; }
}
