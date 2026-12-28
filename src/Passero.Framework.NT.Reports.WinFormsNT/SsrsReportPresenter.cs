using Microsoft.Reporting.WinForms;
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;

namespace Passero.Framework.NT.Reports.WinFormsNT;

/// <summary>Native WinForms-NT RDL viewer with print/navigation toolbar and desktop file export.
/// The viewer is created per preview and owns its LocalReport; no second repository read.</summary>
public sealed class SsrsReportPresenter : IQbeNativeReportPresenter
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

        return PresentNativeAsync(output.Request, cancellationToken);
    }

    public Task PresentNativeAsync(QbeReportRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var form = new Form { Text = request.Name, Width = 1000, Height = 750 };
        var viewer = new ReportViewer { Dock = DockStyle.Fill };
        form.Controls.Add(viewer);
        try
        {
            SsrsReportRenderer.Prepare(viewer.LocalReport, request, cancellationToken);
            viewer.RefreshReport();
            cancellationToken.ThrowIfCancellationRequested();
            form.FormClosed += (_, _) => form.Dispose();
            form.Show();
        }
        catch { form.Dispose(); throw; }
        return Task.CompletedTask;
    }
}
