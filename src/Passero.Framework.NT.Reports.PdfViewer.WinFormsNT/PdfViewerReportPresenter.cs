using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
using ReportPdfControl = global::WinFormsNT.PdfViewer.PdfViewer;

namespace Passero.Framework.NT.Reports.PdfViewer.WinFormsNT;

/// <summary>Read-only PDFium preview of generated report bytes. Other outputs and desktop export
/// are delegated to the existing presenter. Requires supported PDFium runtime assets.</summary>
public sealed class PdfViewerReportPresenter : IQbeReportPresenter
{
    private readonly WinFormsNtReportPresenter _fallback = new();

    public static ReportPdfControl CreateViewer(QbeReportOutput output)
    {
        if (output.Request.Format.MediaType != "application/pdf")
            throw new ArgumentException("PDF output required.", nameof(output));
        var viewer = new ReportPdfControl
        {
            Dock = DockStyle.Fill,
            AllowEditing = false,
            OpenLinksExternally = false,
            ConfirmExternalLinks = true
        };
        try
        {
            using var stream = new MemoryStream(output.Bytes, writable: false);
            if (!viewer.Open(stream, output.Request.Name + ".pdf"))
                throw new InvalidOperationException("PDF viewer could not open report.");
            return viewer;
        }
        catch { viewer.Dispose(); throw; }
    }

    public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (export || output.Request.Format.MediaType != "application/pdf")
            return _fallback.PresentAsync(output, export, cancellationToken);
        var form = new Form { Text = output.Request.Name, Width = 1000, Height = 750 };
        try
        {
            form.Controls.Add(CreateViewer(output));
            cancellationToken.ThrowIfCancellationRequested();
            form.FormClosed += (_, _) => form.Dispose();
            form.Show();
        }
        catch { form.Dispose(); throw; }
        return Task.CompletedTask;
    }
}
