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

    /// <summary>Prepares a native control for a host form; caller owns it and starts RefreshReport after attachment.</summary>
    public static ReportViewer CreateViewer(QbeReportRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var viewer = new ReportViewer { Dock = DockStyle.Fill, ProcessingMode = ProcessingMode.Local };
        try
        {
            SsrsReportRenderer.Prepare(viewer.LocalReport, request, cancellationToken);
            return viewer;
        }
        catch { viewer.Dispose(); throw; }
    }

    public Task PresentNativeAsync(QbeReportRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var form = new Form { Text = request.Name, Width = 1000, Height = 750 };
        try
        {
            var viewer = CreateViewer(request, cancellationToken);
            form.Controls.Add(viewer);
            form.FormClosed += (_, _) => form.Dispose();
            form.Show();
            viewer.RefreshReport();
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch { form.Dispose(); throw; }
        return Task.CompletedTask;
    }
}
