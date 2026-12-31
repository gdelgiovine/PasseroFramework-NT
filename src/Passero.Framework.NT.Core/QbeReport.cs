using System.Collections.ObjectModel;

namespace Passero.Framework.NT;

/// <summary>A named, typed snapshot for a renderer. No database or UI dependency.</summary>
public sealed record QbeReportData(string Name, Type RowType, object Rows, int Count)
{
    internal static QbeReportData From<T>(string name, IReadOnlyList<T> rows) =>
        new(name, typeof(T), Array.AsReadOnly(rows.ToArray()), rows.Count);
}

/// <summary>Secondary dataset using independently configured F11 criteria and repository authorization.</summary>
public sealed class QbeReportDataSet
{
    public string Name { get; }
    private readonly Func<CancellationToken, Task<QbeReportData>> _load;
    private QbeReportDataSet(string name, Func<CancellationToken, Task<QbeReportData>> load)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        _load = load;
    }

    public static QbeReportDataSet Create<T>(string name, QbeSession<T> session, QuerySpec trustedQuery)
        where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(trustedQuery);
        if (session.HasTarget) throw new ArgumentException("Report datasets cannot target a ViewModel.");
        return new(name, async ct => QbeReportData.From(name, await session.PreviewAsync(trustedQuery, ct)));
    }

    internal Task<QbeReportData> LoadAsync(CancellationToken ct) => _load(ct);
}

public sealed record QbeReportFormat(string Name, string Extension, string MediaType)
{
    public static QbeReportFormat Pdf { get; } = new("PDF", "pdf", "application/pdf");
    public static QbeReportFormat Excel { get; } = new("EXCELOPENXML", "xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    public override string ToString() => Name;
}

public sealed record QbeReportRequest(string Name, string Template, QbeReportFormat Format,
    IReadOnlyDictionary<string, QbeReportData> DataSets,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Parameters = null);

/// <summary>Implement using a licensed or open-source report engine in the host, not the ORM or UI layer.</summary>
public interface IQbeReportRenderer
{
    IReadOnlyList<QbeReportFormat> Formats { get; }
    Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken);
}

public sealed record QbeReportOutput(QbeReportRequest Request, byte[] Bytes);

public sealed class QbeReportRenderingEventArgs(QbeReportRequest request) : EventArgs
{
    public QbeReportRequest Request { get; } = request;
    public bool Cancel { get; set; }
}

public sealed class QbeReportRenderedEventArgs(QbeReportRequest? request, QbeReportOutput? output, Exception? error, bool presented = false) : EventArgs
{
    public QbeReportRequest? Request { get; } = request;
    public QbeReportOutput? Output { get; } = output;
    public Exception? Error { get; } = error;
    public bool Presented { get; } = presented;
    public bool Success => Output is not null || Presented;
}

/// <summary>Report definition and execution. Primary criteria come from F11; secondary queries stay independent.
/// Instances are intended for one UI/session, not concurrent rendering.</summary>
public sealed class QbeReport<T> where T : class, new()
{
    private readonly IQbeReportRenderer _renderer;
    private readonly IReadOnlyList<QbeReportDataSet> _secondary;
    private readonly IReportOutputPolicy? _outputPolicy;
    private int _busy;
    public string Name { get; }
    public string Description { get; }
    public string Template { get; }
    public string PrimaryDataSetName { get; }
    public QbeSession<T> Session { get; }
    public IReadOnlyList<QbeReportFormat> Formats { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Parameters { get; }
    public bool HasOutputPolicy => _outputPolicy is not null;
    public bool IsBusy => Volatile.Read(ref _busy) != 0;
    public event EventHandler<QbeReportRenderingEventArgs>? ReportRenderRequest;
    public event EventHandler<QbeReportRenderedEventArgs>? ReportAfterRender;

    public QbeReport(string name, string description, string template, string primaryDataSetName,
        QbeSession<T> session, IQbeReportRenderer renderer, IEnumerable<QbeReportDataSet>? secondary = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? parameters = null)
        : this(name, description, template, primaryDataSetName, session, renderer, secondary, parameters, null) { }

    public QbeReport(string name, string description, string template, string primaryDataSetName,
        QbeSession<T> session, IQbeReportRenderer renderer, IEnumerable<QbeReportDataSet>? secondary,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? parameters, IReportOutputPolicy? outputPolicy)
    {
        _outputPolicy = outputPolicy;
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        ArgumentException.ThrowIfNullOrWhiteSpace(primaryDataSetName);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(renderer);
        if (session.HasTarget) throw new ArgumentException("Report sessions cannot target a ViewModel.");
        Name = name; Description = description; Template = template; PrimaryDataSetName = primaryDataSetName;
        Session = session; _renderer = renderer;
        var dataSets = (secondary ?? []).ToArray();
        if (dataSets.Any(d => d is null) || dataSets.Select(d => d.Name).Prepend(primaryDataSetName)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count() != dataSets.Length + 1)
            throw new ArgumentException("Dataset names must be unique.", nameof(secondary));
        _secondary = Array.AsReadOnly(dataSets);
        var formats = renderer.Formats.ToArray();
        if (formats.Length == 0 || formats.Any(f => f is null || string.IsNullOrWhiteSpace(f.Name) ||
            string.IsNullOrWhiteSpace(f.MediaType) || string.IsNullOrWhiteSpace(f.Extension) ||
            !f.Extension.All(char.IsAsciiLetterOrDigit)) ||
            formats.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != formats.Length)
            throw new ArgumentException("Renderer formats must be unique and valid.", nameof(renderer));
        Formats = Array.AsReadOnly(formats);
        var values = (parameters ?? new Dictionary<string, IReadOnlyList<string>>()).ToDictionary(
            p => p.Key, p => (IReadOnlyList<string>)Array.AsReadOnly(p.Value.ToArray()), StringComparer.Ordinal);
        if (values.Any(p => string.IsNullOrWhiteSpace(p.Key) || p.Value.Count == 0))
            throw new ArgumentException("Invalid report parameters.", nameof(parameters));
        Parameters = new ReadOnlyDictionary<string, IReadOnlyList<string>>(values);
    }

    /// <summary>Advisory format availability, rechecked at execution boundaries. Policy exceptions deny.</summary>
    public bool CanOutput(QbeReportFormat format, ReportOutputAction action)
    {
        if (format is null || !Formats.Contains(format) || !ReportOutputSelection.Supports(format, action))
            return false;
        try { return _outputPolicy?.IsAllowed(new(Name, action, format)) ?? true; }
        catch (Exception) { return false; }
    }

    public IReadOnlyList<QbeReportFormat> AvailableFormats(ReportOutputAction action) =>
        Array.AsReadOnly(Formats.Where(f => CanOutput(f, action)).ToArray());

    public void EnsureOutputAllowed(QbeReportFormat format, ReportOutputAction action)
    {
        if (!Formats.Contains(format) || !ReportOutputSelection.Supports(format, action))
            throw new ArgumentException("Unsupported report output or format.", nameof(format));
        if (!CanOutput(format, action)) throw new PasseroAuthorizationException();
    }

    /// <summary>Raw output bytes are an export. Use a trusted QuerySpec built by Session.Definition.</summary>
    public Task<QbeReportOutput> RenderAsync(QuerySpec query, QbeReportFormat format, CancellationToken ct = default)
        => RenderForAsync(query, format, ReportOutputAction.Export, ct);

    /// <summary>Render for a specified application output boundary, not a native viewer.</summary>
    public Task<QbeReportOutput> RenderForAsync(QuerySpec query, QbeReportFormat format, ReportOutputAction action,
        CancellationToken ct = default)
    {
        if (action is not (ReportOutputAction.Preview or ReportOutputAction.Export))
            throw new ArgumentOutOfRangeException(nameof(action));
        return ExecuteAsync(query, format, action, async (request, token) =>
        {
            var bytes = await _renderer.RenderAsync(request, token);
            token.ThrowIfCancellationRequested();
            if (bytes is null || bytes.Length == 0) throw new InvalidOperationException("Renderer returned no document.");
            // A revocation while an asynchronous engine ran must block publication.
            EnsureOutputAllowed(format, action);
            return new QbeReportOutput(request, bytes);
        }, ct);
    }

    /// <summary>Present native report data once, without an unnecessary PDF/other export.</summary>
    public Task<QbeReportRequest> PresentNativeAsync(QuerySpec query, QbeReportFormat format,
        Func<QbeReportRequest, CancellationToken, Task> present, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(present);
        return ExecuteAsync(query, format, ReportOutputAction.NativePreview, async (request, token) =>
        {
            await present(request, token);
            return request;
        }, ct);
    }

    private async Task<TResult> ExecuteAsync<TResult>(QuerySpec query, QbeReportFormat format, ReportOutputAction action,
        Func<QbeReportRequest, CancellationToken, Task<TResult>> execute, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        EnsureOutputAllowed(format, action);
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            throw new InvalidOperationException("Report already running.");
        QbeReportRequest? request = null;
        QbeReportOutput? output = null;
        bool presented = false;
        Exception? error = null;
        TResult result;
        try
        {
            ct.ThrowIfCancellationRequested();
            var data = new Dictionary<string, QbeReportData>(StringComparer.OrdinalIgnoreCase)
            {
                [PrimaryDataSetName] = QbeReportData.From(PrimaryDataSetName, await Session.PreviewAsync(query, ct))
            };
            foreach (var secondary in _secondary)
            {
                ct.ThrowIfCancellationRequested();
                data.Add(secondary.Name, await secondary.LoadAsync(ct));
            }
            EnsureOutputAllowed(format, action);
            request = new(Name, Template, format, new ReadOnlyDictionary<string, QbeReportData>(data), Parameters);
            var args = new QbeReportRenderingEventArgs(request);
            ReportRenderRequest?.Invoke(this, args);
            if (args.Cancel) throw new OperationCanceledException("Report rendering vetoed.");
            ct.ThrowIfCancellationRequested();
            EnsureOutputAllowed(format, action);
            result = await execute(request, ct);
            ct.ThrowIfCancellationRequested();
            if (result is QbeReportOutput rendered) output = rendered;
            else presented = true;
        }
        catch (Exception ex) { error = ex; throw; }
        finally
        {
            try { ReportAfterRender?.Invoke(this, new(request, output, error, presented)); }
            finally { Volatile.Write(ref _busy, 0); }
        }
        // A trusted after-render observer can change policy before bytes leave the report.
        // A native presenter already consumed its data; do not imply that delivery can be recalled.
        if (result is QbeReportOutput)
        {
            ct.ThrowIfCancellationRequested();
            EnsureOutputAllowed(format, action);
        }
        return result;
    }
}
