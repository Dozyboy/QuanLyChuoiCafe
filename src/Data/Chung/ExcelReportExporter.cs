using ClosedXML.Excel;
using QuanLyChuoiCafe.Domain.Chung;

namespace QuanLyChuoiCafe.Data;

/// <summary>Sản phẩm của Factory Method: xuất báo cáo ra tệp .xlsx bằng thư viện ClosedXML.</summary>
public sealed class ExcelReportExporter : IReportExporter
{
    public string FileExtension => ".xlsx";

    public void Export(ReportTable table, string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Bao cao");
        sheet.Cell(1, 1).Value = table.Title;
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Row(3).Style.Font.Bold = true;

        for (var c = 0; c < table.Columns.Count; c++)
        {
            sheet.Cell(3, c + 1).Value = table.Columns[c];
            sheet.Column(c + 1).Width = c == 0 ? 30 : 18;
            for (var r = 0; r < table.Rows.Count; r++)
            {
                var cell = sheet.Cell(r + 4, c + 1);
                cell.Value = XLCellValue.FromObject(table.Rows[r][c]);
                cell.Style.NumberFormat.Format = table.Rows[r][c] is DateTime ? "dd/MM/yyyy" : "#,##0.##";
            }
        }
        workbook.SaveAs(path);
    }
}

public sealed class ExcelExportJob : ReportExportJob
{
    protected override IReportExporter CreateExporter() => new ExcelReportExporter();
}
