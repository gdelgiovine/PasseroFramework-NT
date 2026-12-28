using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
#if WISEJ
namespace Passero.Framework.NT.Wisej;
#else
namespace Passero.Framework.NT.WinFormsNT;
#endif

public enum QbeExportFormat { JSON, XML, CSV, Excel }

internal static class QbeResultExport
{
    private static string Text(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    private static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);
    internal static byte[] Create(QbeExportFormat format, string[] headers, object?[][] rows)
    {
        switch (format)
        {
            case QbeExportFormat.JSON:
                using (var stream = new MemoryStream())
                {
                    using (var json = new Utf8JsonWriter(stream))
                    {
                        json.WriteStartObject(); json.WriteStartArray("columns");
                        foreach (var header in headers) json.WriteStringValue(header);
                        json.WriteEndArray(); json.WriteStartArray("rows");
                        foreach (var row in rows)
                        {
                            json.WriteStartArray();
                            foreach (var value in row)
                                if (value is null) json.WriteNullValue(); else json.WriteStringValue(Text(value));
                            json.WriteEndArray();
                        }
                        json.WriteEndArray(); json.WriteEndObject();
                    }
                    return stream.ToArray();
                }
            case QbeExportFormat.XML:
                return Utf8(new XElement("Results",
                    new XElement("Columns", headers.Select(h => new XElement("Column", h))),
                    rows.Select(row => new XElement("Row", row.Select(v => v is null
                        ? new XElement("Value", new XAttribute("null", true))
                        : new XElement("Value", Text(v)))))).ToString());
            case QbeExportFormat.CSV:
                static string Cell(object? value)
                {
                    string text = Text(value);
                    // Do not turn untrusted string values into spreadsheet formulas.
                    if (value is string && text.TrimStart().Length > 0 && "=+-@".Contains(text.TrimStart()[0])) text = "'" + text;
                    return "\"" + text.Replace("\"", "\"\"") + "\"";
                }
                return Utf8(string.Join("\r\n", new[] { string.Join(",", headers.Select(Cell)) }
                    .Concat(rows.Select(row => string.Join(",", row.Select(Cell))))));
            case QbeExportFormat.Excel:
                return Excel(headers, rows);
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }
    }

    private static byte[] Excel(string[] headers, object?[][] rows)
    {
        XNamespace sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Part(string path, string body)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                writer.Write(body);
            }
            Part("[Content_Types].xml", """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>""");
            Part("_rels/.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Part("xl/workbook.xml", """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Results" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            Part("xl/_rels/workbook.xml.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>""");
            XElement Row(IEnumerable<object?> values) => new(sheet + "row", values.Select(v =>
                new XElement(sheet + "c", new XAttribute("t", "inlineStr"),
                    new XElement(sheet + "is", new XElement(sheet + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), Text(v))))));
            Part("xl/worksheets/sheet1.xml", new XElement(sheet + "worksheet",
                new XElement(sheet + "sheetData", Row(headers), rows.Select(Row))).ToString());
        }
        return buffer.ToArray();
    }
}
