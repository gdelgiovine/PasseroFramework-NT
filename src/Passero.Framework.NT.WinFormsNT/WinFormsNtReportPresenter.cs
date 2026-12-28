using System.Text;
using System.Windows.Forms;

namespace Passero.Framework.NT.WinFormsNT;

/// <summary>HTML preview for non-RDL reports and desktop file export.
/// SSRS RDL preview belongs to the native ReportViewerCore-NT presenter.</summary>
public sealed class WinFormsNtReportPresenter : IQbeReportPresenter
{
    public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (export)
        {
            var extension = output.Request.Format.Extension;
            var name = string.Concat(output.Request.Name.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
            using var dialog = new SaveFileDialog { FileName = name + "." + extension, Filter = $"Report (*.{extension})|*.{extension}" };
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                cancellationToken.ThrowIfCancellationRequested();
                File.WriteAllBytes(dialog.FileName, output.Bytes);
            }
            return Task.CompletedTask;
        }

        if (output.Request.Format.MediaType != "text/html")
            throw new NotSupportedException("Use the native ReportViewerCore-NT presenter for RDL preview.");
        var form = new Form { Text = output.Request.Name, Width = 1000, Height = 750 };
        try
        {
            form.Controls.Add(new WebBrowser { Dock = DockStyle.Fill, DocumentText = Encoding.UTF8.GetString(output.Bytes) });
            cancellationToken.ThrowIfCancellationRequested();
            form.FormClosed += (_, _) => form.Dispose();
            form.Show();
        }
        catch { form.Dispose(); throw; }
        return Task.CompletedTask;
    }
}
