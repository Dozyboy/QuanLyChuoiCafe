using QuanLyChuoiCafe.Domain.Entities;
using QuanLyChuoiCafe.Domain.Inventory;

namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Kiểm kê: danh sách phiếu (master), số đếm thực tế và lý do của từng nguyên liệu (detail, sửa trực tiếp trên lưới).</summary>
public class frm_nv_kiem_ke : Form
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly BranchPicker _branch;
    private Dictionary<int, Ingredient> _ingredients = new();
    private readonly DataGridView _master = Ui.Grid(("id", "Số phiếu", 15, "0"), ("date", "Ngày lập", 30, null),
        ("diff", "Số dòng lệch", 20, "0"), ("state", "Trạng thái", 35, null));
    private readonly DataGridView _lines = Ui.Grid(("name", "Nguyên liệu", 30, null), ("unit", "ĐVT", 8, null),
        ("book", "Tồn sổ", 14, "#,##0.###"), ("actual", "Thực tế (nhập số đếm)", 18, "0.###"),
        ("diff", "Chênh lệch", 12, "#,##0.###"), ("reason", "Lý do (bắt buộc nếu lệch)", 28, null));
    private readonly Button _save;
    private readonly Button _approve;

    public frm_nv_kiem_ke(AppServices services, User user)
    {
        _services = services;
        _user = user;
        SuspendLayout();
        Ui.Prepare(this, "Kiểm kê kho", 1040, 680);

        _branch = new BranchPicker(services.MasterData.GetBranches(), user);
        _save = Ui.Button("Lưu số đếm", (_, _) => SaveCounts(), true);
        _approve = Ui.Button("Duyệt phiếu", (_, _) => Approve(), true);
        _approve.Enabled = user.Role.Allows(Permission.ManageCatalog);   // QT13: chỉ quản lý duyệt

        var top = Ui.Row(_branch, Ui.Button("Lập phiếu kiểm kê", (_, _) => Start(), true),
            Ui.Label("Dòng lệch phải có lý do; chỉ quản lý được duyệt."));
        var bottom = Ui.Row(Ui.Label("Số đếm thực tế", bold: true), _save, _approve);

        _lines.ReadOnly = false;
        foreach (DataGridViewColumn column in _lines.Columns) column.ReadOnly = column.Name is not ("actual" or "reason");
        Controls.Add(UiX.Stack((top, SizeType.AutoSize), (_master, SizeType.Percent), (bottom, SizeType.AutoSize),
            (_lines, SizeType.Percent)));
        ResumeLayout();

        _branch.Changed += (_, _) => Reload();
        _master.SelectionChanged += (_, _) => ShowLines();
        Load += (_, _) => Reload();
    }

    private void Reload(int? selectId = null)
    {
        _ingredients = _services.Inventory.GetIngredients().ToDictionary(i => i.Id);
        _master.Fill(_services.Inventory.GetStockTakes(_branch.BranchId), t => new object[]
        {
            t.Id, t.TakenAt.ToString("dd/MM/yyyy HH:mm"), t.Lines.Count(l => l.IsCounted && l.Difference != 0),
            t.Status == StockTakeStatus.Approved ? "Đã duyệt" : "Đang kiểm"
        }, t => t.Id);
        if (selectId != null)
            foreach (DataGridViewRow row in _master.Rows)
                if (row.Tag is StockTake t && t.Id == selectId) _master.CurrentCell = row.Cells[0];
        ShowLines();
    }

    private void ShowLines()
    {
        var take = _master.Selected<StockTake>();
        var editable = take is { Status: StockTakeStatus.Draft };
        _lines.ReadOnly = !editable;
        _save.Enabled = editable;
        _approve.Enabled = editable && _user.Role.Allows(Permission.ManageCatalog);

        _lines.Rows.Clear();
        foreach (var line in take?.Lines ?? (IReadOnlyList<StockTakeLine>)Array.Empty<StockTakeLine>())
        {
            var ingredient = _ingredients[line.IngredientId];
            var index = _lines.Rows.Add(ingredient.Name, ingredient.Unit, line.BookQty, line.ActualQty, line.Difference, line.Reason);
            _lines.Rows[index].Tag = line;
            if (line.IsCounted && line.Difference != 0) _lines.Rows[index].DefaultCellStyle.BackColor = Color.FromArgb(255, 241, 204);
        }
    }

    private void Start()
    {
        StockTake created = null;
        if (Ui.Try(() => created = _services.Inventory.StartStockTake(_user, _branch.BranchId))) Reload(created.Id);
    }

    /// <summary>Lưu mọi số đếm đã nhập; trả về false nếu có dòng sai để không duyệt nhầm phiếu dở dang.</summary>
    private bool SaveCounts()
    {
        var take = _master.Selected<StockTake>();
        if (take == null) return false;
        _lines.EndEdit();
        foreach (DataGridViewRow row in _lines.Rows)
        {
            var cell = row.Cells["actual"].Value;
            var line = (StockTakeLine)row.Tag;
            if (string.IsNullOrWhiteSpace(Convert.ToString(cell)))
            {
                if (!line.IsCounted) continue;
                Ui.Info($"Số đếm của \"{_ingredients[line.IngredientId].Name}\" đã lưu trước đó. Hãy gõ số mới thay vì xóa trống.");
                return false;
            }
            var reason = Convert.ToString(row.Cells["reason"].Value);
            var saved = Ui.Try(() =>
            {
                var actual = cell is decimal unchanged ? unchanged : QuantityText.Parse(Convert.ToString(cell), _ingredients[line.IngredientId].Name);
                _services.Inventory.SetCount(_user, take.Id, line.IngredientId, actual, reason);
            });
            if (!saved) return false;
        }
        Reload(take.Id);
        return true;
    }

    private void Approve()
    {
        var take = _master.Selected<StockTake>();
        if (take == null) return;
        if (!SaveCounts()) return;
        if (!UiX.Confirm($"Duyệt phiếu kiểm kê số {take.Id}? Tồn kho sẽ được chỉnh theo chênh lệch đã đếm.")) return;
        Ui.Try(() => _services.Inventory.ApproveStockTake(_user, take.Id));
        Reload(take.Id);
    }
}
