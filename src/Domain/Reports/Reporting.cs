namespace QuanLyChuoiCafe.Domain.Reports;

/// <summary>Kết quả của một báo cáo, đủ để hiển thị lên lưới hoặc xuất ra tệp.</summary>
public sealed class ReportTable
{
    public ReportTable(string title, IReadOnlyList<string> columns, IReadOnlyList<object[]> rows)
    {
        Title = title;
        Columns = columns;
        Rows = rows;
    }

    public string Title { get; }
    public IReadOnlyList<string> Columns { get; }
    public IReadOnlyList<object[]> Rows { get; }

    /// <summary>Định dạng một ô: số có dấu phân cách hàng nghìn, ngày theo dd/MM/yyyy.</summary>
    public static string Format(object value) => value switch
    {
        null => "",
        DateTime d => d.ToString("dd/MM/yyyy"),
        decimal m => m == decimal.Truncate(m) ? m.ToString("#,##0") : m.ToString("#,##0.##"),
        double x => x.ToString("#,##0.##"),
        int i => i.ToString("#,##0"),
        long l => l.ToString("#,##0"),
        _ => value.ToString()
    };
}

public enum ExportFormat { Csv, Excel, Pdf }

public interface IReportExporter
{
    string FileExtension { get; }
    void Export(ReportTable table, string path);
}

/// <summary>
/// Mẫu Factory Method: lớp cha cài sẵn quy trình xuất, lớp con quyết định tạo bộ xuất nào.
/// </summary>
public abstract class ReportExportJob
{
    public string FileExtension => CreateExporter().FileExtension;

    public void Run(ReportTable table, string path)
    {
        if (table == null) throw new ArgumentNullException(nameof(table));
        CreateExporter().Export(table, path);
    }

    /// <summary>Factory Method.</summary>
    protected abstract IReportExporter CreateExporter();
}
