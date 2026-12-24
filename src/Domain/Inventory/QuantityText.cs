using System.Globalization;
using System.Text.RegularExpressions;
using QuanLyChuoiCafe.Domain.Exceptions;

namespace QuanLyChuoiCafe.Domain.Inventory;

/// <summary>
/// Đọc số lượng do người dùng gõ vào lưới. Chấp nhận dấu phẩy hoặc dấu chấm thập phân. Chuỗi như "1,500" có thể là
/// 1500 hoặc 1,5 nên bị từ chối thay vì đoán, vì đoán sai sẽ làm lệch tồn kho 1000 lần.
/// </summary>
public static class QuantityText
{
    public static decimal Parse(string text, string itemName)
    {
        var value = (text ?? "").Trim();
        if (!Regex.IsMatch(value, @"^[0-9]{1,9}([.,][0-9]{1,3})?$"))
            throw new ValidationException($"Số lượng của \"{itemName}\" không hợp lệ: chỉ gõ chữ số, phần lẻ tối đa 3 chữ số.");
        if (Regex.IsMatch(value, @"^[1-9][0-9]{0,2}[.,][0-9]{3}$"))
            throw new ValidationException($"Số lượng \"{value}\" của \"{itemName}\" không rõ ràng. Hãy gõ không có dấu phân cách hàng nghìn, ví dụ 1500 hoặc 1,5.");
        return decimal.Parse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }
}
