namespace Passero.Framework.NT;

/// <summary>Application output boundary. NativePreview grants the capabilities of the supplied viewer.</summary>
public enum ReportOutputAction { Preview, Export, NativePreview }

public sealed record ReportOutputAccess(string ReportName, ReportOutputAction Action, QbeReportFormat Format);

/// <summary>Trusted host-supplied restriction, scoped to the report/session. No implicit grants.</summary>
public interface IReportOutputPolicy
{
    bool IsAllowed(ReportOutputAccess request);
}

/// <summary>Preview is restricted to rendered PDF/HTML. Native viewers can consume dataset requests
/// without an intermediate document; export supports any advertised renderer format.</summary>
public static class ReportOutputSelection
{
    public static bool Supports(QbeReportFormat format, ReportOutputAction action) => action switch
    {
        ReportOutputAction.Preview => format == QbeReportFormat.Pdf || format.MediaType == "text/html",
        ReportOutputAction.Export or ReportOutputAction.NativePreview => true,
        _ => false
    };

    public static QbeReportFormat? PreferredPreview(IEnumerable<QbeReportFormat> choices, bool preferHtml)
    {
        ArgumentNullException.ThrowIfNull(choices);
        var available = choices.ToArray();
        var html = available.FirstOrDefault(x => x.MediaType == "text/html" && x.Name == "HTML5")
            ?? available.FirstOrDefault(x => x.MediaType == "text/html");
        var pdf = available.FirstOrDefault(x => x == QbeReportFormat.Pdf);
        return preferHtml ? html ?? pdf : pdf ?? html;
    }
}
