using Microsoft.Data.Sqlite;
using QuanLyChuoiCafe.Domain.BanHang;
using QuanLyChuoiCafe.Domain.Chung;
using QuanLyChuoiCafe.Domain.Kho;

namespace QuanLyChuoiCafe.Data;

/// <summary>Mở giao dịch cho cả hai phân hệ. Bán hàng nhận IUnitOfWork, Kho chỉ nhận IInventoryUnitOfWork.</summary>
public class SqliteUnitOfWorkFactory : IUnitOfWorkFactory, IInventoryUnitOfWorkFactory
{
    private readonly SqliteDatabase _db;
    public SqliteUnitOfWorkFactory(SqliteDatabase db) => _db = db;

    public IUnitOfWork Begin() => new SqliteUnitOfWork(_db);
    IInventoryUnitOfWork IInventoryUnitOfWorkFactory.Begin() => Begin();
}

/// <summary>Một giao dịch ACID: mọi repository dùng chung một kết nối và một transaction nên cùng ghi hoặc cùng hoàn tác.</summary>
internal sealed class SqliteUnitOfWork : IUnitOfWork
{
    private readonly SqliteConnection _connection;
    private readonly SqliteTransaction _transaction;
    private bool _committed;

    public SqliteUnitOfWork(SqliteDatabase db)
    {
        _connection = db.Open();
        _transaction = _connection.BeginTransaction();
        Orders = new OrderWriter(_connection, _transaction);
        Ingredients = new IngredientRepository(_connection, _transaction);
        Suppliers = new SupplierRepository(_connection, _transaction);
        Recipes = new RecipeRepository(_connection, _transaction);
        Stock = new StockRepository(_connection, _transaction);
        Receipts = new ReceiptRepository(_connection, _transaction);
    }

    public IOrderWriter Orders { get; }
    public IIngredientRepository Ingredients { get; }
    public ISupplierRepository Suppliers { get; }
    public IRecipeRepository Recipes { get; }
    public IStockRepository Stock { get; }
    public IReceiptRepository Receipts { get; }

    public void Commit()
    {
        _transaction.Commit();
        _committed = true;
    }

    public void Dispose()
    {
        if (!_committed) _transaction.Rollback();
        _transaction.Dispose();
        _connection.Dispose();
    }
}
