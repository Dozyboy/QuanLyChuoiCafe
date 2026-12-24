using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Danh mục khuyến mãi; kiểu giảm quyết định lớp chiến lược (Strategy) được dùng khi bán hàng.</summary>
public class frm_dm_khuyen_mai : Form
{
    private readonly AppServices _services;
    private readonly User _admin;
    private readonly DataGridView _grid = Ui.Grid(("name", "Khuyến mãi", 30, null), ("type", "Kiểu", 20, null),
        ("value", "Giá trị", 10, "#,##0"), ("min", "Đơn tối thiểu (đ)", 14, "#,##0"), ("from", "Từ ngày", 12, null),
        ("to", "Đến ngày", 12, null), ("state", "Hôm nay", 12, null));

    public frm_dm_khuyen_mai(AppServices services, User admin)
    {
        _services = services;
        _admin = admin;
        SuspendLayout();
        Ui.Prepare(this, "Khuyến mãi", 980, 560);

        var top = Ui.Row(Ui.Button("Thêm khuyến mãi", (_, _) => Save(null), true), Ui.Button("Sửa khuyến mãi", (_, _) => Edit()));
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_grid, SizeType.Percent)));
        ResumeLayout();
        Load += (_, _) => Reload();
    }

    private static string TypeName(PromotionType type) => type switch
    {
        PromotionType.Percent => "Giảm theo phần trăm",
        PromotionType.FixedAmount => "Giảm số tiền cố định",
        _ => "Mua X ly tặng 1 ly"
    };

    private void Reload()
    {
        IReadOnlyList<Promotion> promotions = Array.Empty<Promotion>();
        Ui.Try(() => promotions = _services.MasterData.GetPromotions(_admin));
        _grid.Fill(promotions, p => new object[]
        {
            p.Name, TypeName(p.Type), p.Value, p.MinOrder, p.From.ToString("dd/MM/yyyy"), p.To.ToString("dd/MM/yyyy"),
            p.IsValidOn(DateTime.Today) ? "Đang áp dụng" : "Không áp dụng"
        }, p => p.Id);
    }

    private void Edit()
    {
        var promotion = _grid.Selected<Promotion>();
        if (promotion != null) Save(promotion);
    }

    private void Save(Promotion existing)
    {
        using var dialog = new PromotionDialog(existing);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Ui.Try(() => _services.MasterData.SavePromotion(_admin,
            new Promotion(existing?.Id ?? 0, dialog.PromotionName, dialog.Type, dialog.Value, dialog.MinOrder, dialog.From, dialog.To)));
        Reload();
    }
}
