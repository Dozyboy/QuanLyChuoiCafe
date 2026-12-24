using QuanLyChuoiCafe.Domain.Exceptions;

namespace QuanLyChuoiCafe.Domain.Entities;

public class Customer
{
    /// <summary>Mỗi 10.000 đ thanh toán được 1 điểm.</summary>
    public const decimal AmountPerPoint = 10_000m;

    public Customer(int id, string name, string phone, int points = 0)
    {
        Id = id;
        Points = points;
        Edit(name, phone);
    }

    public int Id { get; set; }
    public string Name { get; private set; }
    public string Phone { get; private set; }
    public int Points { get; }

    public void Edit(string name, string phone)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên khách hàng không được để trống.");
        if (string.IsNullOrWhiteSpace(phone) || phone.Length != 10 || !phone.All(char.IsDigit))
            throw new ValidationException("Số điện thoại phải gồm đúng 10 chữ số.");
        Name = name.Trim();
        Phone = phone;
    }

    public static int PointsFor(decimal paidAmount) => (int)(paidAmount / AmountPerPoint);

    public override string ToString() => $"{Name} - {Phone}";
}

public enum PromotionType { Percent = 0, FixedAmount = 1, BuyXGetOne = 2 }

/// <summary>Chương trình khuyến mãi lưu trong CSDL; cách tính do chiến lược tương ứng đảm nhận.</summary>
public class Promotion
{
    public Promotion(int id, string name, PromotionType type, decimal value, decimal minOrder, DateTime from, DateTime to)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên khuyến mãi không được để trống.");
        if (to.Date < from.Date) throw new ValidationException("Ngày kết thúc phải sau ngày bắt đầu.");
        if (value <= 0) throw new ValidationException("Giá trị khuyến mãi phải lớn hơn 0.");
        if (type == PromotionType.Percent && value > 100) throw new ValidationException("Phần trăm giảm tối đa là 100.");
        if (type == PromotionType.BuyXGetOne && value != decimal.Truncate(value))
            throw new ValidationException("Số ly cần mua phải là số nguyên.");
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
