namespace QuanLyChuoiCafe.App.Forms;

/// <summary>Khung chung cho các hộp thoại chi tiết: danh sách nhãn - ô nhập và hai nút Lưu, Hủy.</summary>
public abstract class DetailDialog : Form
{
    protected void Build(string title, params (string Label, Control Input)[] fields)
    {
        Ui.Prepare(this, title, 440, 90 + fields.Length * 44);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(16) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < fields.Length; i++)
        {
            fields[i].Input.Width = 250;
            layout.Controls.Add(Ui.Label(fields[i].Label), 0, i);
            layout.Controls.Add(fields[i].Input, 1, i);
        }

        var save = Ui.Button("Lưu", (_, _) => DialogResult = DialogResult.OK, primary: true);
        var cancel = Ui.Button("Hủy", (_, _) => DialogResult = DialogResult.Cancel);
        layout.Controls.Add(Ui.Row(save, cancel), 1, fields.Length);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(layout);
    }
}

/// <summary>Hộp thoại hỏi một dòng chữ.</summary>
public class PromptDialog : DetailDialog
{
    private readonly TextBox _text = new() { MaxLength = 200 };

    public PromptDialog(string title, string label)
    {
        SuspendLayout();
        Build(title, (label, _text));
        ResumeLayout();
    }

    public string Value => _text.Text.Trim();
}
