using Passero.Framework.NT;
#if WISEJ_REPORT_SMOKE
using Passero.Framework.NT.Reports;
#else
using Passero.Framework.NT.Reports.WinFormsNT;
using Passero.Framework.NT.Reports.WinFormsNT.Smoke;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Platform.Headless;
#endif
using System.Text;

if (args.Length is < 1 or > 2) throw new ArgumentException("Use the pinned ReportViewerCore-NT sample RDLC path.");
// Exercise the experimental managed backend only for Linux runtime smoke.
if (!OperatingSystem.IsWindows() && args.Length == 2 && args[1] is "pdf" or "viewer")
    AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
var rows = new ReportItem[] { new("F12-Net10", 2m, 4), new("F12-Report", 3m, 2) };
var data = new Dictionary<string, QbeReportData>
{
    ["Items"] = new("Items", typeof(ReportItem), Array.AsReadOnly(rows), rows.Length)
};
var renderer = new SsrsReportRenderer();
var format = renderer.Formats.Single(f => f.Name == "CSV");
var request = new QbeReportRequest("F12", args[0], format, data,
    new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F12 smoke" } });
#if !WISEJ_REPORT_SMOKE
if (args.Length == 2 && args[1] == "viewer")
{
    Application.SetPlatform(new HeadlessPlatform(new Size(900, 600)));
    using var form = new ReportSmokeForm();
    using var viewer = SsrsReportPresenter.CreateViewer(request);
    Exception? renderError = null;
    bool complete = false;
    viewer.RenderingComplete += (_, e) => { renderError = e.Exception; complete = true; };
    viewer.ReportError += (_, e) => { renderError = e.Exception; e.Handled = true; complete = true; };
    form.Controls.Add(viewer);
    form.Show();
    viewer.RefreshReport();
    var timeout = System.Diagnostics.Stopwatch.StartNew();
    while (!complete && timeout.Elapsed < TimeSpan.FromSeconds(30))
    {
        Application.DoEvents();
        Thread.Sleep(10);
    }
    if (!complete) throw new TimeoutException("Native ReportViewer rendering did not complete.");
    if (renderError is not null) throw new InvalidOperationException("Native ReportViewer rendering failed.", renderError);
    if (viewer.GetTotalPages() < 1) throw new InvalidOperationException("Native viewer has no pages.");
    Console.WriteLine("PASS F12 native ReportViewer headless report rendering");
    return;
}
#endif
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

