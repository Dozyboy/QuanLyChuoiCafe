using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.BanHang;

public enum PromotionType { Percent = 0, FixedAmount = 1 }

/// <summary>Chương trình khuyến mãi lưu trong CSDL; cách tính do chiến lược tương ứng đảm nhận.</summary>
public class Promotion
{
    public Promotion(int id, string name, PromotionType type, decimal value, decimal minOrder, DateTime from, DateTime to)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên khuyến mãi không được để trống.");
        if (to.Date < from.Date) throw new ValidationException("Ngày kết thúc phải sau ngày bắt đầu.");
        if (value <= 0) throw new ValidationException("Giá trị khuyến mãi phải lớn hơn 0.");
        if (type == PromotionType.Percent && value > 100) throw new ValidationException("Phần trăm giảm tối đa là 100.");
        if (minOrder < 0) throw new ValidationException("Đơn tối thiểu không được âm.");
        Id = id;
        Name = name.Trim();
        Type = type;
        Value = value;
        MinOrder = minOrder;
        From = from.Date;
        To = to.Date;
    }

    public int Id { get; set; }
    public string Name { get; }
    public PromotionType Type { get; }
    public decimal Value { get; }
    public decimal MinOrder { get; }
    public DateTime From { get; }
    public DateTime To { get; }

    public bool IsValidOn(DateTime date) => date.Date >= From && date.Date <= To;

    public override string ToString() => Name;
}
