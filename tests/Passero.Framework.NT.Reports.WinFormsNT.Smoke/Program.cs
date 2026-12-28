using Passero.Framework.NT;
#if WISEJ_REPORT_SMOKE
using Passero.Framework.NT.Reports;
#else
using Passero.Framework.NT.Reports.WinFormsNT;
#endif
using System.Text;

if (args.Length is < 1 or > 2) throw new ArgumentException("Use the pinned ReportViewerCore-NT sample RDLC path.");
var rows = new ReportItem[] { new("F12-Net10", 2m, 4), new("F12-Report", 3m, 2) };
var data = new Dictionary<string, QbeReportData>
{
    ["Items"] = new("Items", typeof(ReportItem), Array.AsReadOnly(rows), rows.Length)
};
var renderer = new SsrsReportRenderer();
var format = renderer.Formats.Single(f => f.Name == "CSV");
var request = new QbeReportRequest("F12", args[0], format, data,
    new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F12 smoke" } });
if (args.Length == 2 && args[1] == "pdf")
{
    var pdf = await renderer.RenderAsync(request with { Format = QbeReportFormat.Pdf }, CancellationToken.None);
    if (pdf.Length < 100 || !pdf.AsSpan().StartsWith("%PDF-"u8))
        throw new InvalidOperationException("Native SSRS PDF render did not return a PDF document.");
    Console.WriteLine("PASS F12 source-built ReportViewerCore-NT PDF render");
    return;
}
if (args.Length == 2 && args[1] == "html")
{
    var html = await renderer.RenderAsync(request with { Format = renderer.Formats.Single(f => f.Name == "HTML5") }, CancellationToken.None);
    var body = Encoding.UTF8.GetString(html);
    if (!body.Contains("F12-Net10") || !body.Contains("F12-Report"))
        throw new InvalidOperationException("Native SSRS HTML output missing injected rows.");
    Console.WriteLine("PASS F12 source-built ReportViewerCore-NT HTML5 render");
    return;
}
if (args.Length != 1) throw new ArgumentException("Unknown report smoke mode.");
var csv = await renderer.RenderAsync(request, CancellationToken.None);
var text = Encoding.UTF8.GetString(csv);
if (!text.Contains("F12-Net10") || !text.Contains("F12-Report"))
    throw new InvalidOperationException("Native SSRS output missing injected rows.");
Console.WriteLine("PASS F12 source-built ReportViewerCore-NT CSV render with injected rows and parameters");
var xlsx = await renderer.RenderAsync(request with { Format = QbeReportFormat.Excel }, CancellationToken.None);
if (xlsx.Length < 100 || xlsx[0] != (byte)'P' || xlsx[1] != (byte)'K')
    throw new InvalidOperationException("Native SSRS XLSX export did not return an OOXML archive.");
Console.WriteLine("PASS F12 source-built ReportViewerCore-NT XLSX render");

public sealed record ReportItem(string Description, decimal Price, int Qty)
{
    public decimal Total => Price * Qty;
}
