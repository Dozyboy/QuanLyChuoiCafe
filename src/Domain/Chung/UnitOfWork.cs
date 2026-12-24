using QuanLyChuoiCafe.Domain.BanHang;
using QuanLyChuoiCafe.Domain.Kho;

namespace QuanLyChuoiCafe.Domain.Chung;

/// <summary>
/// Giao dịch thanh toán: gồm phần Kho (kế thừa) và phần ghi đơn hàng, dùng chung một kết nối và một transaction.
/// Không gọi Commit thì mọi thay đổi bị hoàn tác khi Dispose.
/// </summary>
public interface IUnitOfWork : IInventoryUnitOfWork
{
    IOrderWriter Orders { get; }
}

public interface IUnitOfWorkFactory
{
    IUnitOfWork Begin();
}
