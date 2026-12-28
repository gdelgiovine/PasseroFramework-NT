using System.Text;
using System.Windows.Forms;

namespace Passero.Framework.NT.WinFormsNT;

/// <summary>WinForms-NT browser fallback for rendered PDF/HTML and desktop export.
/// In-process native SSRS viewer is provided separately by the source-integrated report module.</summary>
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

        var form = new Form { Text = output.Request.Name, Width = 1000, Height = 750 };
        var browser = new WebBrowser { Dock = DockStyle.Fill };
        string? temporary = null;
        void Cleanup()
        {
            if (temporary is null) return;
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        try
        {
            form.Controls.Add(browser);
            if (output.Request.Format.MediaType == "application/pdf")
            {
                temporary = Path.Combine(Path.GetTempPath(), "passero-report-" + Guid.NewGuid().ToString("N") + ".pdf");
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    stream.Write(output.Bytes);
                browser.Navigate(new Uri(temporary).AbsoluteUri);
            }
            else if (output.Request.Format.MediaType == "text/html")
                browser.DocumentText = Encoding.UTF8.GetString(output.Bytes);
            else throw new NotSupportedException("The browser preview supports PDF and HTML.");
            cancellationToken.ThrowIfCancellationRequested();
            form.FormClosed += (_, _) => { form.Dispose(); Cleanup(); };
            form.Show();
        }
        catch { form.Dispose(); Cleanup(); throw; }
        return Task.CompletedTask;
    }
}
