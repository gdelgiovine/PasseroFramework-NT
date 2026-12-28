using System.Collections;
#if WFINREPORT
using Microsoft.Reporting.WinForms;
#else
using Microsoft.Reporting.NETCore;
#endif

#if WFINREPORT
namespace Passero.Framework.NT.Reports.WinFormsNT;
#else
namespace Passero.Framework.NT.Reports;
#endif

/// <summary>Local RDL/RDLC rendering. Templates must be trusted application assets.
/// Rendering is synchronous inside the engine; cancellation is checked at its boundaries.</summary>
public sealed class SsrsReportRenderer : IQbeReportRenderer
{
    private static readonly IReadOnlyList<QbeReportFormat> Supported = Array.AsReadOnly(new[]
    {
        QbeReportFormat.Pdf, QbeReportFormat.Excel,
        new QbeReportFormat("EXCEL", "xls", "application/vnd.ms-excel"),
        new QbeReportFormat("WORD", "doc", "application/msword"),
        new QbeReportFormat("WORDOPENXML", "docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
        new QbeReportFormat("HTML40", "html", "text/html"),
        new QbeReportFormat("HTML5", "html", "text/html"),
        new QbeReportFormat("MHTML", "mhtml", "message/rfc822"),
        new QbeReportFormat("TIFF", "tiff", "image/tiff"),
        new QbeReportFormat("EMF", "emf", "image/emf"),
        new QbeReportFormat("CSV", "csv", "text/csv")
    });
    public IReadOnlyList<QbeReportFormat> Formats => Supported;

    public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Formats.Contains(request.Format)) throw new ArgumentException("Unsupported SSRS format.");
        using var report = new LocalReport();
        Prepare(report, request, cancellationToken);
        var format = request.Format.Name;
        string? deviceInfo = format is "HTML5" or "HTML40"
            ? "<DeviceInfo><HTMLFragment>True</HTMLFragment><Section>0</Section><JavaScript>False</JavaScript></DeviceInfo>" : null;
        if (format is "TIFF" or "EMF")
        {
            deviceInfo = format == "TIFF"
                ? "<DeviceInfo><OutputFormat>TIFF</OutputFormat><DpiX>300</DpiX><DpiY>300</DpiY></DeviceInfo>"
                : "<DeviceInfo><OutputFormat>EMF</OutputFormat></DeviceInfo>";
            format = "IMAGE";
        }
        var bytes = report.Render(format, deviceInfo);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(bytes);
    }

    internal static void Prepare(LocalReport report, QbeReportRequest request, CancellationToken cancellationToken)
    {
        report.ReportPath = request.Template;
        report.DataSources.Clear();
        var required = report.GetDataSourceNames();
        foreach (var name in required)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!request.DataSets.TryGetValue(name, out var data))
                throw new InvalidOperationException($"Report dataset '{name}' is not configured.");
            report.DataSources.Add(new ReportDataSource(name, (IEnumerable)data.Rows));
        }
        if (request.Parameters is { Count: > 0 })
            report.SetParameters(request.Parameters.Select(p => new ReportParameter(p.Key, p.Value.ToArray())));
    }
}
