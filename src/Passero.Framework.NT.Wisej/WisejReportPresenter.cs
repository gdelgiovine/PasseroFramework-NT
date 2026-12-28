using Wisej.Web;

namespace Passero.Framework.NT.Wisej;

/// <summary>Wisej PDF preview and client download. The preview stream lives until the viewer closes.</summary>
public sealed class WisejReportPresenter : IQbeReportPresenter
{
    public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (export)
        {
            var name = string.Concat(output.Request.Name.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
            using var stream = new MemoryStream(output.Bytes, writable: false);
            Application.Download(stream, name + "." + output.Request.Format.Extension);
            return Task.CompletedTask;
        }
        if (output.Request.Format != QbeReportFormat.Pdf)
            throw new NotSupportedException("The Wisej preview requires PDF.");
        var preview = new Form { Text = output.Request.Name, Width = 1000, Height = 750 };
        var pdf = new PdfViewer { Dock = DockStyle.Fill };
        var content = new MemoryStream(output.Bytes, writable: false);
        try
        {
            pdf.PdfStream = content;
            preview.Controls.Add(pdf);
            preview.FormClosed += (_, _) => { pdf.PdfStream = null; content.Dispose(); preview.Dispose(); };
            preview.Show();
        }
        catch { content.Dispose(); preview.Dispose(); throw; }
        return Task.CompletedTask;
    }
}
