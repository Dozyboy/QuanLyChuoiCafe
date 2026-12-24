using System.Text.Json;
using QuanLyChuoiCafe.Data;
using QuanLyChuoiCafe.Domain.Events;
using QuanLyChuoiCafe.Domain.Repositories;
using QuanLyChuoiCafe.Domain.Services;

namespace QuanLyChuoiCafe.App;

/// <summary>
/// Cầu nối giữa giao diện và <see cref="ServiceGraph"/> (nơi ghép toàn bộ đối tượng, dùng chung với test và bộ nạp dữ liệu mẫu).
/// Form nhận đối tượng này qua constructor.
/// </summary>
public class AppServices
{
    public AppServices(string databasePath)
    {
        var database = new SqliteDatabase(databasePath);
        database.Initialize(Path.Combine(AppContext.BaseDirectory, "Database"));
        Graph = new ServiceGraph(database, () => DateTime.Now);
    }

    public ServiceGraph Graph { get; }
    public SqliteDatabase Database => Graph.Database;

    public IProductRepository Products => Graph.Products;
    public IPromotionRepository Promotions => Graph.Promotions;
    public ICustomerRepository Customers => Graph.Customers;
    public OrderEventPublisher Publisher => Graph.Publisher;
    public AuthService Auth => Graph.Auth;
    public ShiftService Shifts => Graph.Shifts;
    public SalesService Sales => Graph.Sales;
    public MasterDataService MasterData => Graph.MasterData;
    public SalesReportService SalesReports => Graph.SalesReports;
    public InventoryService Inventory => Graph.Inventory;
    public StockReportService StockReports => Graph.StockReports;

    /// <summary>Đường dẫn CSDL đọc từ appsettings.json; đường dẫn tương đối tính từ thư mục chương trình.</summary>
    public static string ReadDatabasePath()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using var json = JsonDocument.Parse(File.ReadAllText(file));
        var path = json.RootElement.GetProperty("database").GetString();
        return Path.GetFullPath(path, AppContext.BaseDirectory);
    }
}
