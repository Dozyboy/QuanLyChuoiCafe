using QuanLyChuoiCafe.Domain.Entities;

namespace QuanLyChuoiCafe.App;

/// <summary>Các hàm dựng điều khiển và thao tác lưới dùng chung cho mọi form.</summary>
public static class UiX
{
    public static NumericUpDown Number(decimal max, int decimals = 0, decimal increment = 1, int width = 130) => new()
    {
        Minimum = 0, Maximum = max, DecimalPlaces = decimals, Increment = increment, ThousandsSeparator = true, Width = width
    };

    public static ComboBox Combo<T>(IEnumerable<T> items, int width = 200)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };
        foreach (var item in items) combo.Items.Add(item);
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static DateTimePicker Date(DateTime value) => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Value = value, Width = 120
    };

    /// <summary>Đối tượng gắn vào dòng đang chọn của lưới.</summary>
    public static T Selected<T>(this DataGridView grid) where T : class => grid.CurrentRow?.Tag as T;

    /// <summary>Đổ lại dữ liệu và giữ nguyên dòng đang chọn nếu còn.</summary>
    public static void Fill<T>(this DataGridView grid, IEnumerable<T> items, Func<T, object[]> cells,
        Func<T, object> key = null, Action<DataGridViewRow, T> style = null) where T : class
    {
        var keep = key == null ? null : grid.CurrentRow?.Tag is T old ? key(old) : null;
        grid.Rows.Clear();
        foreach (var item in items)
        {
            var index = grid.Rows.Add(cells(item));
            var row = grid.Rows[index];
            row.Tag = item;
            style?.Invoke(row, item);
            if (keep != null && Equals(keep, key(item))) grid.CurrentCell = row.Cells[0];
        }
    }

    public static TableLayoutPanel Stack(params (Control Control, SizeType Type)[] rows)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var (control, type) in rows)
        {
            panel.RowStyles.Add(type == SizeType.Percent ? new RowStyle(type, 50) : new RowStyle(type));
            control.Dock = DockStyle.Fill;
            panel.Controls.Add(control);
        }
        return panel;
    }

    public static bool Confirm(string message) =>
        MessageBox.Show(message, "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}

/// <summary>Chọn chi nhánh: quản lý chọn tự do, vai trò khác chỉ thấy chi nhánh của mình.</summary>
public sealed class BranchPicker : FlowLayoutPanel
{
    private readonly ComboBox _combo;

    public BranchPicker(IReadOnlyList<Branch> branches, User user)
    {
        AutoSize = true;
        Margin = new Padding(0);
        Controls.Add(Ui.Label("Chi nhánh"));
        var own = branches.FirstOrDefault(b => b.Id == user.BranchId) ?? branches[0];

        _combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, DisplayMember = nameof(Branch.Name) };
        foreach (var branch in user.Role == Role.Manager ? branches : new[] { own }) _combo.Items.Add(branch);
        _combo.SelectedItem = _combo.Items.Cast<Branch>().First(b => b.Id == own.Id);
        _combo.Enabled = user.Role == Role.Manager;
        _combo.SelectedIndexChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        Controls.Add(_combo);
    }

    public int BranchId => ((Branch)_combo.SelectedItem).Id;
    public event EventHandler Changed;
}
