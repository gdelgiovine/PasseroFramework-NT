using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniExcelLibs;

namespace Passero.Framework.NT.Reports;

/// <summary>Data export (not layout export), based on the WFNT FastReport report tables.</summary>
internal static class ReportTableExport
{
    internal static byte[] Export(IReadOnlyList<KeyValuePair<string, DataTable>> tables, QbeReportFormat format, CancellationToken ct)
    {
        if (tables.Count == 0) throw new InvalidOperationException("No report datasets.");
        ct.ThrowIfCancellationRequested();
        using var stream = new MemoryStream();
        switch (format.Name)
        {
            case "EXCELOPENXML":
                var sheets = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in tables)
                {
                    ct.ThrowIfCancellationRequested();
                    sheets.Add(SheetName(entry.Key, sheets.Keys), entry.Value);
                }
                // One DataTable per worksheet, preserving schema even for empty tables.
                MiniExcel.SaveAs(stream, sheets, true, "Sheet1", ExcelType.XLSX);
                break;
            case "XML":
                using (var dataSet = new DataSet("Report"))
                {
                    foreach (var entry in tables)
                    {
                        ct.ThrowIfCancellationRequested();
                        var copy = entry.Value.Copy();
                        copy.TableName = entry.Key;
                        dataSet.Tables.Add(copy);
                    }
                    dataSet.WriteXml(stream, XmlWriteMode.WriteSchema);
                }
                break;
            case "JSON":
                var all = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in tables)
                {
                    var items = new List<Dictionary<string, object?>>();
                    foreach (DataRow row in entry.Value.Rows)
                    {
                        ct.ThrowIfCancellationRequested();
                        items.Add(entry.Value.Columns.Cast<DataColumn>().ToDictionary(c => c.ColumnName,
                            c => row.IsNull(c) ? null : row[c]));
                    }
                    all.Add(entry.Key, items);
                }
                JsonSerializer.Serialize(stream, all.Count == 1 ? all.Values.Single() : all);
                break;
            case "CSV":
                using (var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true))
                {
                    foreach (var entry in tables)
                    {
                        ct.ThrowIfCancellationRequested();
                        var columns = entry.Value.Columns.Cast<DataColumn>().ToArray();
                        if (tables.Count > 1) writer.WriteLine(Csv(entry.Key));
                        writer.WriteLine(string.Join(",", columns.Select(c => Csv(c.ColumnName))));
                        foreach (DataRow row in entry.Value.Rows)
                        {
                            ct.ThrowIfCancellationRequested();
                            writer.WriteLine(string.Join(",", columns.Select(c => Csv(row[c]))));
                        }
                        if (tables.Count > 1) writer.WriteLine();
                    }
                }
                break;
            default: throw new ArgumentException("Unsupported data export format.");
        }
        ct.ThrowIfCancellationRequested();
        return stream.ToArray();
    }

    private static string Csv(object value)
    {
        var text = value == DBNull.Value ? "" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        // Prevent spreadsheet formula interpretation of untrusted text; numeric cells stay numeric.
        if (value is string && text.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')
            text = "'" + text;
        return text.IndexOfAny([',', '"', '\r', '\n']) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private static string SheetName(string name, IEnumerable<string> existing)
    {
        var stem = new string(name.Select(c => "[]:*?/\\".Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim('\'');
        if (string.IsNullOrWhiteSpace(stem)) stem = "Sheet";
        stem = stem[..Math.Min(stem.Length, 31)];
        var candidate = stem;
        for (int i = 2; existing.Contains(candidate, StringComparer.OrdinalIgnoreCase); i++)
        {
            var suffix = "_" + i.ToString(CultureInfo.InvariantCulture);
            candidate = stem[..Math.Min(stem.Length, 31 - suffix.Length)] + suffix;
        }
        return candidate;
    }
}
