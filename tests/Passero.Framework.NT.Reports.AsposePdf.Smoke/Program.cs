using Passero.Framework.NT;
using Passero.Framework.NT.Reports.AsposePdf;
using Passero.Framework.NT.Reports.WinFormsNT;
using Aspose.Pdf;
using Aspose.Pdf.Text;

if (args.Length != 1) throw new ArgumentException("Use the pinned RDLC sample.");
var rows = new ReportItem[] { new("F12-Net10", 2m, 4), new("F12-Report", 3m, 2) };
var data = new Dictionary<string, QbeReportData>
{
    ["Items"] = new("Items", typeof(ReportItem), Array.AsReadOnly(rows), rows.Length)
};
var renderer = new HtmlPdfReportRenderer(new SsrsReportRenderer());
var request = new QbeReportRequest("F12", args[0], QbeReportFormat.Pdf, data,
    new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F12 smoke" } });
var result = await renderer.RenderAsync(request, CancellationToken.None);
using var pdf = Document.Open(result);
var absorber = new TextAbsorber();
pdf.Pages.Accept(absorber);
if (pdf.Pages.Count == 0 || !absorber.Text.Contains("F12-Net10") || !absorber.Text.Contains("F12-Report"))
    throw new InvalidOperationException("Converted PDF is missing injected report data.");
Console.WriteLine("PASS F12 RDLC HTML5 to PDF: searchable injected rows; layout fidelity not certified.");

public sealed record ReportItem(string Description, decimal Price, int Qty)
{
    public decimal Total => Price * Qty;
}
