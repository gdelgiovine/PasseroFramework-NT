using Aspose.Pdf;

namespace Passero.Framework.NT.Reports.AsposePdf;

/// <summary>Explicit HTML-layout PDF export for trusted reports, not the native RDL print renderer.
/// Other formats use the original engine unchanged. No retry or silent fallback.</summary>
public sealed class HtmlPdfReportRenderer : IQbeReportRenderer
{
    private readonly IQbeReportRenderer _source;
    private readonly QbeReportFormat _html;

    public HtmlPdfReportRenderer(IQbeReportRenderer source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        _html = source.Formats.Single(f => f.Name == "HTML5" && f.MediaType == "text/html");
        Formats = Array.AsReadOnly(source.Formats.Append(QbeReportFormat.Pdf).Distinct().ToArray());
    }

    public IReadOnlyList<QbeReportFormat> Formats { get; }

    public async Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Formats.Contains(request.Format)) throw new ArgumentException("Unsupported report format.");
        if (request.Format != QbeReportFormat.Pdf)
            return await _source.RenderAsync(request, cancellationToken);
        var html = await _source.RenderAsync(request with { Format = _html }, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        using var document = Document.Open(html, new HtmlLoadOptions { WithoutExternalResources = true });
        using var output = new MemoryStream();
        document.Save(output);
        cancellationToken.ThrowIfCancellationRequested();
        var result = output.ToArray();
        if (!result.AsSpan().StartsWith("%PDF-"u8))
            throw new InvalidOperationException("HTML conversion did not generate PDF.");
        return result;
    }
}
