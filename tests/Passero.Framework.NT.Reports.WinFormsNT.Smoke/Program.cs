using Passero.Framework.NT;
using Passero.Framework.NT.Reports.WinFormsNT;
using System.Text;

if (args.Length != 1) throw new ArgumentException("Use the pinned ReportViewerCore-NT sample RDLC path.");
var rows = new ReportItem[] { new("F12-Net10", 2m, 4), new("F12-Report", 3m, 2) };
var data = new Dictionary<string, QbeReportData>
{
    ["Items"] = new("Items", typeof(ReportItem), Array.AsReadOnly(rows), rows.Length)
};
var renderer = new SsrsReportRenderer();
var format = renderer.Formats.Single(f => f.Name == "CSV");
var request = new QbeReportRequest("F12", args[0], format, data,
    new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F12 smoke" } });
var csv = await renderer.RenderAsync(request, CancellationToken.None);
var text = Encoding.UTF8.GetString(csv);
if (!text.Contains("F12-Net10") || !text.Contains("F12-Report"))
    throw new InvalidOperationException("Native SSRS output missing injected rows.");
Console.WriteLine("PASS F12 source-built WinForms-NT ReportViewer CSV render with injected rows and parameters");
public sealed record ReportItem(string Description, decimal Price, int Qty)
{
    public decimal Total => Price * Qty;
}
