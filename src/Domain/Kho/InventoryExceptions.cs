using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

/// <summary>Món chưa khai báo công thức nên không biết trừ nguyên liệu nào.</summary>
public class MissingRecipeException : DomainException
{
    public MissingRecipeException(string productName)
        : base($"\"{productName}\" chưa có công thức định lượng nên không bán được.") { }
}

/// <summary>Không đủ nguyên liệu trong kho.</summary>
public class InsufficientStockException : DomainException
{
    public InsufficientStockException(string ingredient, int available, int required)
        : base($"Không đủ \"{ingredient}\": tồn {available:#,##0}, cần {required:#,##0}.") { }
}
