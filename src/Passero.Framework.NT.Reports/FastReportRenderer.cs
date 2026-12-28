using System.Collections;
using System.Data;
using System.Reflection;
using FastReport.Data;
using FastReport.Export.Html;
using FastReport.Export.PdfSimple;

namespace Passero.Framework.NT.Reports;

/// <summary>FRX rendering with injected data, adapted from the Dev report-schema injection path.
/// This optional engine module uses reflection for template-schema binding and is not certified for AOT/WASM.</summary>
public sealed class FastReportRenderer : IQbeReportRenderer
{
    private static readonly IReadOnlyList<QbeReportFormat> Supported = Array.AsReadOnly(new[]
    {
        QbeReportFormat.Pdf,
        new QbeReportFormat("HTML40", "html", "text/html"),
        new QbeReportFormat("HTML32", "html", "text/html"),
        new QbeReportFormat("MHTML", "mhtml", "message/rfc822"),
        QbeReportFormat.Excel,
        new QbeReportFormat("CSV", "csv", "text/csv"),
        new QbeReportFormat("XML", "xml", "application/xml"),
        new QbeReportFormat("JSON", "json", "application/json")
    });
    private static readonly object RegistrationLock = new();
    private static bool _registered;
    public IReadOnlyList<QbeReportFormat> Formats => Supported;

    public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Formats.Contains(request.Format)) throw new ArgumentException("Unsupported FastReport format.");
        lock (RegistrationLock)
        {
            if (!_registered)
            {
                FastReport.Utils.RegisteredObjects.AddConnection(typeof(MsSqlDataConnection), "MsSqlDataConnection");
                _registered = true;
            }
        }
        using var report = new FastReport.Report();
        report.Load(request.Template);
        // Keep dictionary names/relations intact, but do not use template database connections.
        foreach (DataConnectionBase connection in report.Dictionary.Connections)
            connection.Enabled = false;

        var tables = new List<KeyValuePair<string, DataTable>>();
        try
        {
            foreach (var data in request.DataSets.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (report.GetDataSource(data.Name) is not TableDataSource source)
                    throw new InvalidOperationException($"Report table '{data.Name}' is not configured in the template.");
                var table = BuildTable(source, data, cancellationToken);
                tables.Add(new(data.Name, table));
                source.Table = table;
                source.Reference = table;
                source.Enabled = true;
            }
            if (request.Parameters is { Count: > 0 })
                foreach (var parameter in request.Parameters)
                {
                    if (parameter.Value.Count != 1) throw new ArgumentException("FastReport adapter expects scalar report parameters.");
                    report.SetParameterValue(parameter.Key, parameter.Value[0]);
                }
            if (request.Format.Name is "EXCELOPENXML" or "CSV" or "XML" or "JSON")
                return Task.FromResult(ReportTableExport.Export(tables, request.Format, cancellationToken));
            // Only trusted, application-owned templates may be loaded: FRX can contain scripts.
            if (!report.Prepare()) throw new InvalidOperationException("FastReport preparation failed.");
            cancellationToken.ThrowIfCancellationRequested();
            using var stream = new MemoryStream();
            if (request.Format == QbeReportFormat.Pdf)
            {
                using var pdf = new PDFSimpleExport { ImageDpi = 100, ShowProgress = false };
                pdf.Export(report, stream);
            }
            else
            {
                using var html = new HTMLExport
                {
                    Format = request.Format.Name == "MHTML" ? HTMLExportFormat.MessageHTML : HTMLExportFormat.HTML,
                    Layers = true, EmbedPictures = true
                };
                html.Export(report, stream);
            }
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(stream.ToArray());
        }
        finally
        {
            foreach (var table in tables) table.Value.Dispose();
        }
    }

    private static DataTable BuildTable(TableDataSource source, QbeReportData data, CancellationToken ct)
    {
        var table = new DataTable(source.Name);
        try
        {
            // Resolve once per dataset, never once per row. Missing mapped fields fail closed.
            var properties = data.RowType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
            var accessors = new List<PropertyInfo>();
            foreach (FastReport.Data.Column column in source.Columns)
            {
                if (!properties.TryGetValue(column.Name, out var property))
                    throw new InvalidOperationException($"Report field '{column.Name}' is missing from dataset '{data.Name}'.");
                var type = column.DataType ?? typeof(string);
                table.Columns.Add(column.Name, Nullable.GetUnderlyingType(type) ?? type);
                accessors.Add(property);
            }
            foreach (var item in (IEnumerable)data.Rows)
            {
                ct.ThrowIfCancellationRequested();
                var row = table.NewRow();
                for (int i = 0; i < accessors.Count; i++)
                    row[i] = accessors[i].GetValue(item) ?? DBNull.Value;
                table.Rows.Add(row);
            }
            return table;
        }
        catch { table.Dispose(); throw; }
    }
}
