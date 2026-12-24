using System.IO.Compression;
using System.Security;
using System.Text;
using QuanLyChuoiCafe.Domain.Reports;

namespace QuanLyChuoiCafe.Data.Export;

/// <summary>Sản phẩm của Factory Method: xuất CSV (UTF-8 có BOM để Excel đọc đúng tiếng Việt).</summary>
public sealed class CsvReportExporter : IReportExporter
{
    public string FileExtension => ".csv";

    public void Export(ReportTable table, string path)
    {
        var builder = new StringBuilder();
        builder.AppendLine(Quote(table.Title));
        builder.AppendLine(string.Join(",", table.Columns.Select(Quote)));
        foreach (var row in table.Rows)
            builder.AppendLine(string.Join(",", row.Select(cell => Quote(ReportTable.Format(cell)))));
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(true));
    }

    private static string Quote(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
}

/// <summary>Xuất tệp .xlsx tối giản (một trang tính), tự ghi bằng ZIP + XML nên không cần thư viện ngoài.</summary>
public sealed class XlsxReportExporter : IReportExporter
{
    public string FileExtension => ".xlsx";

    public void Export(ReportTable table, string path)
    {
        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Add(zip, "[Content_Types].xml", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
<Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
<Default Extension=""xml"" ContentType=""application/xml""/>
<Override PartName=""/xl/workbook.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml""/>
<Override PartName=""/xl/worksheets/sheet1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
<Override PartName=""/xl/styles.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml""/>
</Types>");
        Add(zip, "_rels/.rels", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
<Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""xl/workbook.xml""/>
</Relationships>");
        Add(zip, "xl/workbook.xml", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<workbook xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">
<sheets><sheet name=""Bao cao"" sheetId=""1"" r:id=""rId1""/></sheets></workbook>");
        Add(zip, "xl/_rels/workbook.xml.rels", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
<Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet1.xml""/>
<Relationship Id=""rId2"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"" Target=""styles.xml""/>
</Relationships>");
        // Kiểu 0: thường, 1: tiêu đề đậm, 2: số có dấu phân cách hàng nghìn.
        Add(zip, "xl/styles.xml", @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<styleSheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
<numFmts count=""1""><numFmt numFmtId=""164"" formatCode=""#,##0.##""/></numFmts>
<fonts count=""2""><font><sz val=""11""/><name val=""Calibri""/></font><font><b/><sz val=""11""/><name val=""Calibri""/></font></fonts>
<fills count=""2""><fill><patternFill patternType=""none""/></fill><fill><patternFill patternType=""gray125""/></fill></fills>
<borders count=""1""><border><left/><right/><top/><bottom/><diagonal/></border></borders>
<cellStyleXfs count=""1""><xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0""/></cellStyleXfs>
<cellXfs count=""3""><xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0""/>
<xf numFmtId=""0"" fontId=""1"" fillId=""0"" borderId=""0"" xfId=""0"" applyFont=""1""/>
<xf numFmtId=""164"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0"" applyNumberFormat=""1""/></cellXfs>
</styleSheet>");
        Add(zip, "xl/worksheets/sheet1.xml", Sheet(table));
    }

    private static string Sheet(ReportTable table)
    {
        var xml = new StringBuilder(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main""><cols>");
        for (var c = 1; c <= table.Columns.Count; c++)
            xml.Append($"<col min=\"{c}\" max=\"{c}\" width=\"{(c == 1 ? 30 : 18)}\" customWidth=\"1\"/>");
        xml.Append("</cols><sheetData>");

        var rowNumber = 1;
        xml.Append($"<row r=\"{rowNumber++}\">{Text(1, 1, table.Title, 1)}</row>");
        rowNumber++;
        xml.Append($"<row r=\"{rowNumber}\">");
        for (var c = 0; c < table.Columns.Count; c++) xml.Append(Text(c + 1, rowNumber, table.Columns[c], 1));
        xml.Append("</row>");
        rowNumber++;

        foreach (var row in table.Rows)
        {
            xml.Append($"<row r=\"{rowNumber}\">");
            for (var c = 0; c < row.Length; c++) xml.Append(Cell(c + 1, rowNumber, row[c]));
            xml.Append("</row>");
            rowNumber++;
        }
        xml.Append("</sheetData></worksheet>");
        return xml.ToString();
    }

    private static string Cell(int column, int row, object value) => value switch
    {
        null => "",
        int or long or decimal or double => $"<c r=\"{Ref(column, row)}\" s=\"2\"><v>{Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)}</v></c>",
        DateTime d => Text(column, row, d.ToString("dd/MM/yyyy"), 0),
        _ => Text(column, row, value.ToString(), 0)
    };

    private static string Text(int column, int row, string value, int style) =>
        $"<c r=\"{Ref(column, row)}\" t=\"inlineStr\" s=\"{style}\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(value)}</t></is></c>";

    private static string Ref(int column, int row)
    {
        var name = "";
        for (var n = column; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
        return name + row;
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}

public sealed class CsvExportJob : ReportExportJob
{
    protected override IReportExporter CreateExporter() => new CsvReportExporter();
}

public sealed class ExcelExportJob : ReportExportJob
{
    protected override IReportExporter CreateExporter() => new XlsxReportExporter();
}
