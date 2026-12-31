using System.Globalization;
using System.Net;
using System.Text;

namespace Passero.Framework.NT.PasseroDemo;

/// <summary>Portable, encoded tabular report over the same typed QBE fields and authorization.
/// No external renderer, template executable code or mutation of the editor.</summary>
public static class DemoReports
{
    public static readonly QbeReportFormat Html = new("HTML5", "html", "text/html");

    public static QbeReport<T> Create<T>(IPasseroRepository<T> repository, QuerySpec? scope = null)
        where T : class, new() => Create(repository, scope, null);

    public static QbeReport<T> Create<T>(IPasseroRepository<T> repository, QuerySpec? scope, IReportOutputPolicy? outputPolicy)
        where T : class, new()
    {
        var definition = QbeQuery<T>.ForEntity(fixedQuery: scope);
        return new QbeReport<T>("PasseroDemo — " + typeof(T).Name, "Records matching the report criteria",
            "PasseroDemo.Table", "Items", new QbeSession<T>(definition, repository), new TableRenderer<T>(definition.Fields),
            secondary: null, parameters: null, outputPolicy: outputPolicy);
    }

    private sealed class TableRenderer<T>(IReadOnlyList<QbeField<T>> fields) : IQbeReportRenderer where T : class, new()
    {
        public IReadOnlyList<QbeReportFormat> Formats { get; } = [Html];

        public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var data = (IReadOnlyList<T>)request.DataSets["Items"].Rows;
            var html = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>")
                .Append(WebUtility.HtmlEncode(request.Name))
                .Append("</title><style>body{font:14px sans-serif;margin:24px}table{border-collapse:collapse;width:100%}td,th{border:1px solid #bbb;padding:6px;text-align:left}th{background:#eee}thead{display:table-header-group}tr{break-inside:avoid}</style></head><body><h1>")
                .Append(WebUtility.HtmlEncode(request.Name)).Append("</h1><table><thead><tr>");
            foreach (var field in fields) html.Append("<th>").Append(WebUtility.HtmlEncode(field.Caption)).Append("</th>");
            html.Append("</tr></thead><tbody>");
            foreach (var row in data)
            {
                ct.ThrowIfCancellationRequested();
                html.Append("<tr>");
                foreach (var field in fields)
                    html.Append("<td>").Append(WebUtility.HtmlEncode(Convert.ToString(field.GetValue(row), CultureInfo.InvariantCulture) ?? "")).Append("</td>");
                html.Append("</tr>");
            }
            html.Append("</tbody></table><p>").Append(data.Count).Append(" record(s)</p></body></html>");
            return Task.FromResult(Encoding.UTF8.GetBytes(html.ToString()));
        }
    }
}
