using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Domain.Kho;

// Danh mục của Kho. Số lượng luôn là số nguyên theo đơn vị nhỏ nhất (g, ml, cái).

public class Ingredient
{
    public Ingredient(int id, string name, string unit, int minStock)
    {
        Id = id;
        Update(name, unit, minStock);
    }

    public int Id { get; set; }
    public string Name { get; private set; }
    public string Unit { get; private set; }
    public int MinStock { get; private set; }

    public void Update(string name, string unit, int minStock)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên nguyên liệu không được để trống.");
        if (string.IsNullOrWhiteSpace(unit)) throw new ValidationException("Đơn vị tính không được để trống.");
        if (minStock < 0) throw new ValidationException("Mức tồn tối thiểu không được âm.");
        Name = name.Trim();
        Unit = unit.Trim();
        MinStock = minStock;
    }

    public override string ToString() => $"{Name} ({Unit})";
}

public class Supplier
{
    public Supplier(int id, string name, string phone, string address)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Tên nhà cung cấp không được để trống.");
        phone = (phone ?? "").Trim();
        if (phone.Length > 0 && (phone.Length < 9 || phone.Length > 11 || !phone.All(char.IsDigit)))
            throw new ValidationException("Số điện thoại phải gồm 9 đến 11 chữ số.");
        Id = id;
        Name = name.Trim();
        Phone = phone;
        Address = (address ?? "").Trim();
    }

    public int Id { get; set; }
    public string Name { get; }
    public string Phone { get; }
    public string Address { get; }

    public override string ToString() => Name;
}

public class RecipeLine
{
    public RecipeLine(int ingredientId, int quantity)
    {
        if (quantity <= 0) throw new ValidationException("Định lượng phải lớn hơn 0.");
        IngredientId = ingredientId;
        Quantity = quantity;
    }

    public int IngredientId { get; }
    public int Quantity { get; }
}

/// <summary>Công thức định lượng cho một món ở một size (quan hệ n-n Món-size với Nguyên liệu).</summary>
public class Recipe
{
    public Recipe(int productSizeId, IEnumerable<RecipeLine> lines)
    {
        Lines = lines.ToList();
        if (Lines.Count == 0) throw new ValidationException("Công thức phải có ít nhất một nguyên liệu.");
        if (Lines.DistinctBy(l => l.IngredientId).Count() < Lines.Count)
            throw new ValidationException("Mỗi nguyên liệu chỉ xuất hiện một lần trong công thức.");
        ProductSizeId = productSizeId;
    }

    public int ProductSizeId { get; }
    public IReadOnlyList<RecipeLine> Lines { get; }
}
