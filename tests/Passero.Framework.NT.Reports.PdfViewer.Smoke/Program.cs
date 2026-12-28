using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Windows.Forms.Platform.Headless;
using Passero.Framework.NT;
using Passero.Framework.NT.Reports.PdfViewer.WinFormsNT;

Application.SetPlatform(new HeadlessPlatform(new Size(900, 600)));
var request = new QbeReportRequest("F12", "fixture", QbeReportFormat.Pdf,
    new Dictionary<string, QbeReportData>(), new Dictionary<string, IReadOnlyList<string>>());
using var form = new Form { Width = 800, Height = 500 };
using var viewer = PdfViewerReportPresenter.CreateViewer(new(request, CreatePdf()));
form.Controls.Add(viewer);
if (viewer.Controller.PageCount != 1) throw new InvalidOperationException("Expected one PDF page.");
form.Show();
Application.DoEvents();
Console.WriteLine("PASS F12 PDFium in-memory PDF open on WinForms-NT headless.");

static byte[] CreatePdf()
{
    const string content = "BT /F1 14 Tf 50 100 Td (Passero F12 PDF viewer) Tj ET\n";
    var objects = new[]
    {
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 200] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        $"<< /Length {content.Length} >>\nstream\n{content}endstream"
    };
    var pdf = new StringBuilder("%PDF-1.4\n");
    var offsets = new List<int>();
    for (var i = 0; i < objects.Length; i++)
    {
        offsets.Add(pdf.Length);
        pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
    }
    var xref = pdf.Length;
    pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
    foreach (var offset in offsets) pdf.Append($"{offset:D10} 00000 n \n");
    pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    return Encoding.ASCII.GetBytes(pdf.ToString());
}
