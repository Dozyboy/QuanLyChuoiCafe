using System.Drawing.Printing;
using QuanLyChuoiCafe.Data.Export;
using QuanLyChuoiCafe.Domain.Exceptions;
using QuanLyChuoiCafe.Domain.Reports;

namespace QuanLyChuoiCafe.App.Export;

/// <summary>
/// Xuất PDF bằng máy in ảo "Microsoft Print to PDF" của Windows nên chữ tiếng Việt luôn đúng font, không cần thư viện ngoài.
/// </summary>
public sealed class PdfReportExporter : IReportExporter
{
    private const string PrinterName = "Microsoft Print to PDF";
    public string FileExtension => ".pdf";

    public void Export(ReportTable table, string path)
    {
        if (!PrinterSettings.InstalledPrinters.Cast<string>().Contains(PrinterName))
            throw new ValidationException($"Máy tính chưa có máy in ảo \"{PrinterName}\" nên không xuất được PDF.");
        if (File.Exists(path)) File.Delete(path);

        using var document = new PrintDocument();
        document.PrinterSettings.PrinterName = PrinterName;
        document.PrinterSettings.PrintToFile = true;
        document.PrinterSettings.PrintFileName = path;
        document.DefaultPageSettings.Landscape = true;
        document.DocumentName = table.Title;

        var nextRow = 0;
        var page = 0;
        document.PrintPage += (_, e) =>
        {
            page++;
            DrawPage(e, table, ref nextRow, page);
        };
        document.Print();
    }

    private static void DrawPage(PrintPageEventArgs e, ReportTable table, ref int nextRow, int page)
    {
        var graphics = e.Graphics;
        using var titleFont = new Font("Segoe UI", 14, FontStyle.Bold);
        using var headFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 9.5f);
        using var grid = new Pen(Color.Gray, 0.5f);
        using var shade = new SolidBrush(Color.FromArgb(236, 226, 214));

        var area = e.MarginBounds;
        var y = (float)area.Top;
        graphics.DrawString(table.Title, titleFont, Brushes.Black, area.Left, y);
        y += titleFont.GetHeight(graphics) + 12;

        // Cột đầu rộng gấp đôi, các cột còn lại chia đều.
        var weights = table.Columns.Select((_, i) => i == 0 ? 2f : 1f).ToArray();
        var unit = area.Width / weights.Sum();
        var xs = new float[weights.Length + 1];
        xs[0] = area.Left;
        for (var i = 0; i < weights.Length; i++) xs[i + 1] = xs[i] + weights[i] * unit;

        var rowHeight = bodyFont.GetHeight(graphics) + 8;
        DrawRow(graphics, table.Columns, xs, y, rowHeight, headFont, shade, grid, header: true);
        y += rowHeight;

        while (nextRow < table.Rows.Count && y + rowHeight < area.Bottom - 20)
        {
            var row = table.Rows[nextRow++].Select(ReportTable.Format).ToList();
            DrawRow(graphics, row, xs, y, rowHeight, bodyFont, null, grid, header: false, rightAlignNumbers: true);
            y += rowHeight;
        }

        graphics.DrawString($"Trang {page}", bodyFont, Brushes.Gray, area.Right - 60, area.Bottom);
        e.HasMorePages = nextRow < table.Rows.Count;
    }

    private static void DrawRow(Graphics graphics, IReadOnlyList<string> cells, float[] xs, float y, float height,
        Font font, Brush shade, Pen grid, bool header, bool rightAlignNumbers = false)
    {
        for (var i = 0; i < cells.Count; i++)
        {
            var box = new RectangleF(xs[i], y, xs[i + 1] - xs[i], height);
            if (shade != null) graphics.FillRectangle(shade, box);
            graphics.DrawRectangle(grid, box.X, box.Y, box.Width, box.Height);

            var numeric = rightAlignNumbers && i > 0 && cells[i].Length > 0 &&
                          cells[i].All(c => char.IsDigit(c) || c is ',' or '.' or '-' or '%');
            using var format = new StringFormat
            {
                Alignment = numeric ? StringAlignment.Far : StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };
            var inner = new RectangleF(box.X + 4, box.Y, box.Width - 8, box.Height);
            graphics.DrawString(cells[i], font, Brushes.Black, inner, format);
        }
    }
}

public sealed class PdfExportJob : ReportExportJob
{
    protected override IReportExporter CreateExporter() => new PdfReportExporter();
}

/// <summary>Chọn công việc xuất đúng theo định dạng người dùng yêu cầu.</summary>
public static class ExportJobs
{
    public static ReportExportJob For(ExportFormat format) => format switch
    {
        ExportFormat.Csv => new CsvExportJob(),
        ExportFormat.Excel => new ExcelExportJob(),
        ExportFormat.Pdf => new PdfExportJob(),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };
}
