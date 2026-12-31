using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Host-specific PDF viewing, printing and file delivery. The report form is identical on both platforms.</summary>
public interface IQbeReportPresenter
{
    Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken);
}

/// <summary>Presenter using a native report viewer directly, with no intermediate rendered document.</summary>
public interface IQbeNativeReportPresenter : IQbeReportPresenter
{
    Task PresentNativeAsync(QbeReportRequest request, CancellationToken cancellationToken);
}

public sealed class QbeGridPresetEventArgs(string? json = null) : EventArgs
{
    public string? Json { get; set; } = json;
    public bool Cancel { get; set; }
}

/// <summary>Report-specific extension of the F11 editors; never applies data to a ViewModel.</summary>
public sealed class QBEReport<T> : QBEForm<T> where T : class, new()
{
    private readonly QbeReport<T> _report;
    private readonly IQbeReportPresenter _presenter;
    private readonly List<Sort> _sorts = [];
    private readonly ComboBox _fields = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly ComboBox _selectedSort = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly ComboBox _format = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly CheckBox _desc = new() { Text = "Descending", AutoSize = true };
    private readonly FlowLayoutPanel _sortActions = new() { Name = "ReportSortActions", Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
    private readonly FlowLayoutPanel _reportActions = new() { Name = "ReportPreviewActions", Dock = DockStyle.Top, Height = 42, WrapContents = true, AutoScroll = true };
    private readonly FlowLayoutPanel _exportActions = new() { Name = "ReportExportActions", Dock = DockStyle.Top, Height = 48, WrapContents = true };
    private CancellationTokenSource? _render;
    private readonly ComboBox _previewFormats = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private IReadOnlyList<QbeReportFormat> _previewChoices = [], _exportChoices = [];
    private readonly Button _previewButton = new() { Text = "Preview / Print", AutoSize = true };
    private readonly Button _exportButton = new() { Text = "Export", AutoSize = true };
    private readonly Label _previewLabel = new() { Text = "Preview format", AutoSize = true };
    private bool _refreshingOutputs, _outputsInitialized;
    private ReportOutputAction _lastAction;
    private ReportOutputAction PreviewAction => _presenter is IQbeNativeReportPresenter
        ? ReportOutputAction.NativePreview : ReportOutputAction.Preview;
    private QbeReportFormat _previewFormat = QbeReportFormat.Pdf;
    // Renderer capabilities and platform determine the runtime preview format.
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public QbeReportFormat PreviewFormat
    {
        get => _previewFormat;
        set
        {
            _report.EnsureOutputAllowed(value, PreviewAction);
            _previewFormat = value;
            var index = _previewChoices.ToList().IndexOf(value);
            if (index >= 0 && index < _previewFormats.Items.Count && _previewFormats.SelectedIndex != index) _previewFormats.SelectedIndex = index;
        }
    }
    public QbeReportOutput? LastOutput { get; private set; }
    public QbeReportRequest? LastNativePreview { get; private set; }
    public Exception? LastRenderError { get; private set; }

    public QBEReport(QbeReport<T> report, IQbeReportPresenter presenter)
        : base((report ?? throw new ArgumentNullException(nameof(report))).Session)
    {
        _report = report;
        _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        Text = report.Name;
        PageLimit = 500;
        HideSingleSort();
        ShowFilterPresetButtons = true;
        Height = 740;
        foreach (var field in report.Session.Definition.Fields) _fields.Items.Add(field.Caption);
        _fields.SelectedIndex = 0;
        _reportActions.Controls.Add(new Label { Text = report.Description, AutoSize = true });
        _sortActions.Controls.Add(_fields);
        _sortActions.Controls.Add(_desc);
        AddButton("Add sort", () =>
        {
            if (_fields.SelectedIndex < 0) return;
            var property = report.Session.Definition.Fields[_fields.SelectedIndex].Property;
            if (!_sorts.Any(s => s.Property == property))
                SetSorts(_sorts.Append(new Sort(property, _desc.Checked)));
        });
        _sortActions.Controls.Add(_selectedSort);
        AddButton("Remove", () =>
        {
            if (_selectedSort.SelectedIndex < 0) return;
            SetSorts(_sorts.Where((_, i) => i != _selectedSort.SelectedIndex));
        });
        AddButton("Up", () => MoveSort(-1));
        AddButton("Down", () => MoveSort(1));
        _exportActions.Controls.Add(_format);
        _previewButton.Click += async (_, _) => await RunFromUi(false);
        _exportButton.Click += async (_, _) => await RunFromUi(true);
        _previewFormats.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshingOutputs && _previewFormats.SelectedIndex >= 0)
                _previewFormat = _previewChoices[_previewFormats.SelectedIndex];
        };
        _reportActions.Controls.Add(_previewLabel);
        _reportActions.Controls.Add(_previewFormats);
        _reportActions.Controls.Add(_previewButton);
        _exportActions.Controls.Add(_exportButton);
        RefreshOutputOptions();
        ConfigureReportTabs(_sortActions, _exportActions);
        Controls.Add(_reportActions);
    }

    /// <summary>Refresh UI availability after a host policy change. Dispatch does not trust this snapshot.</summary>
    public void RefreshOutputOptions()
    {
        if (IsFormDisposed || _refreshingOutputs) return;
        _refreshingOutputs = true;
        try
        {
            var previousExport = _format.SelectedIndex >= 0 && _format.SelectedIndex < _exportChoices.Count
                ? _exportChoices[_format.SelectedIndex] : null;
            _exportChoices = _report.AvailableFormats(ReportOutputAction.Export);
            _previewChoices = _report.AvailableFormats(PreviewAction);
            _format.Items.Clear();
            foreach (var format in _exportChoices) _format.Items.Add(format.Name);
            var export = previousExport is not null && _exportChoices.Contains(previousExport) ? previousExport
                : _exportChoices.FirstOrDefault(x => x == QbeReportFormat.Pdf) ?? _exportChoices.FirstOrDefault();
            if (export is not null) _format.SelectedIndex = _exportChoices.ToList().IndexOf(export);
            _previewFormats.Items.Clear();
            foreach (var choice in _previewChoices) _previewFormats.Items.Add(choice.Name);
            var preferred = _outputsInitialized && _previewChoices.Contains(_previewFormat) ? _previewFormat
                : ReportOutputSelection.PreferredPreview(_previewChoices, PreviewAction == ReportOutputAction.Preview && !OperatingSystem.IsWindows())
                    ?? _previewChoices.FirstOrDefault();
            if (preferred is not null)
            {
                _previewFormat = preferred;
                _previewFormats.SelectedIndex = _previewChoices.ToList().IndexOf(preferred);
            }
            _previewLabel.Visible = _previewFormats.Visible =
                PreviewAction == ReportOutputAction.Preview && _previewChoices.Count > 1;
            _previewButton.Enabled = _previewChoices.Count != 0;
            _exportButton.Enabled = _format.Enabled = _exportChoices.Count != 0;
            if (LastOutput is { } output && (!_report.CanOutput(output.Request.Format, _lastAction) ||
                _lastAction == ReportOutputAction.Preview && _presenter is IQbeNativeReportPresenter &&
                !_report.CanOutput(output.Request.Format, ReportOutputAction.NativePreview))) LastOutput = null;
            if (LastNativePreview is { } native && !_report.CanOutput(native.Format, ReportOutputAction.NativePreview)) LastNativePreview = null;
            _outputsInitialized = true;
        }
        finally { _refreshingOutputs = false; }
    }

    private void AddButton(string label, Action action)
    {
        var b = new Button { Text = label, AutoSize = true };
        b.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception ex) { LastRenderError = ex; StatusLabel.Text = "Report settings are invalid."; }
        };
        _sortActions.Controls.Add(b);
    }

    public IReadOnlyList<Sort> Sorts => Array.AsReadOnly(_sorts.ToArray());

    public void SetSorts(IEnumerable<Sort> sorts)
    {
        EnsureIdle();
        var list = sorts.ToArray();
        if (list.Select(s => s.Property).Distinct(StringComparer.Ordinal).Count() != list.Length ||
            list.Any(s => !_report.Session.Definition.Fields.Any(f => f.Property == s.Property)))
            throw new ArgumentException("Invalid report sort fields.", nameof(sorts));
        _sorts.Clear();
        _sorts.AddRange(list);
        _selectedSort.Items.Clear();
        foreach (var sort in _sorts)
            _selectedSort.Items.Add(_report.Session.Definition.Fields.Single(f => f.Property == sort.Property).Caption +
                (sort.Descending ? " DESC" : " ASC"));
        if (_sorts.Count > 0) _selectedSort.SelectedIndex = 0;
    }

    private void MoveSort(int delta)
    {
        int i = _selectedSort.SelectedIndex, j = i + delta;
        if (i < 0 || j < 0 || j >= _sorts.Count) return;
        var list = _sorts.ToArray();
        (list[i], list[j]) = (list[j], list[i]);
        SetSorts(list);
        _selectedSort.SelectedIndex = j;
    }

    protected override IReadOnlyList<Sort>? GetSorts() => _sorts.Count == 0 ? null : Sorts;

    public override void ClearFilters()
    {
        base.ClearFilters();
        SetSorts([]);
    }

    public async Task<QbeReportOutput> RenderAsync(QbeReportFormat format, bool export = false, CancellationToken ct = default)
    {
        EnsureIdle();
        var action = export ? ReportOutputAction.Export : ReportOutputAction.Preview;
        var query = BuildQuery();
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _render = operation;
        LastRenderError = null;
        LastOutput = null;
        LastNativePreview = null;
        SetRunning(true);
        try
        {
            if (!export && _presenter is IQbeNativeReportPresenter)
                _report.EnsureOutputAllowed(format, ReportOutputAction.NativePreview);
            var output = await _report.RenderForAsync(query, format, action, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (!IsFormDisposed)
            {
                _report.EnsureOutputAllowed(format, action);
                if (!export && _presenter is IQbeNativeReportPresenter)
                    _report.EnsureOutputAllowed(format, ReportOutputAction.NativePreview);
                await _presenter.PresentAsync(output, export, operation.Token);
                operation.Token.ThrowIfCancellationRequested();
                if (!IsFormDisposed)
                {
                    _lastAction = action;
                    LastOutput = output;
                    StatusLabel.Text = "Report generated";
                }
            }
            return output;
        }
        catch (Exception ex) { LastRenderError = ex; throw; }
        finally
        {
            _render = null;
            if (!IsFormDisposed) SetRunning(false);
        }
    }

    public async Task PreviewAsync(CancellationToken ct = default)
    {
        if (_presenter is not IQbeNativeReportPresenter native)
        {
            await RenderAsync(PreviewFormat, false, ct);
            return;
        }
        EnsureIdle();
        var query = BuildQuery();
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _render = operation;
        LastRenderError = null;
        LastOutput = null;
        LastNativePreview = null;
        SetRunning(true);
        try
        {
            var request = await _report.PresentNativeAsync(query, PreviewFormat,
                async (data, token) =>
                {
                    if (IsFormDisposed) throw new ObjectDisposedException(nameof(QBEReport<T>));
                    await native.PresentNativeAsync(data, token);
                }, operation.Token);
            if (!IsFormDisposed)
            {
                LastNativePreview = request;
                StatusLabel.Text = "Report preview opened";
            }
        }
        catch (Exception ex) { LastRenderError = ex; throw; }
        finally
        {
            _render = null;
            if (!IsFormDisposed) SetRunning(false);
        }
    }

    private async Task RunFromUi(bool export)
    {
        try
        {
            if (export)
            {
                if (_format.SelectedIndex < 0 || _format.SelectedIndex >= _exportChoices.Count)
                    throw new PasseroAuthorizationException();
                await RenderAsync(_exportChoices[_format.SelectedIndex], true);
            }
            else await PreviewAsync();
        }
        catch (OperationCanceledException) { if (!IsFormDisposed) StatusLabel.Text = "Canceled"; }
        catch (Exception ex) { LastRenderError = ex; if (!IsFormDisposed) StatusLabel.Text = "Report failed or unavailable."; }
    }

    // A policy-controlled report must not expose the inherited raw grid-export route.
    protected override void EnsureResultExportAllowed(QbeExportFormat format)
    {
        if (_report.HasOutputPolicy) throw new PasseroAuthorizationException();
    }

    protected override void OnRunningChanged(bool running)
    {
        _reportActions.Enabled = !running;
        if (!running) RefreshOutputOptions();
    }
    protected override void CancelActiveOperation() { _render?.Cancel(); base.CancelActiveOperation(); }
}

/// <summary>Heterogeneous catalog. Each registration owns its own report/session factory and UI presenter.</summary>
public sealed class QBEReportManager : Form
{
    private sealed record Entry(string Name, Func<Form> Factory, Func<bool> CanOpen);
    private readonly List<Entry> _reports = [];
    private readonly List<Entry> _visible = [];
    private readonly ComboBox _list = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _open = new() { Dock = DockStyle.Top, Text = "Open report" };
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 32 };
    [DefaultValue(null)]
    public string? DefaultReport { get; set; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<string> AvailableReports => Array.AsReadOnly(_visible.Select(x => x.Name).ToArray());

    public QBEReportManager()
    {
        Text = "Reports";
        Width = 440;
        Height = 180;
        Controls.Add(_status);
        Controls.Add(_open);
        Controls.Add(_list);
        _open.Enabled = false;
        _open.Click += (_, _) =>
        {
            try { OpenSelected(); _status.Text = ""; }
            catch (Exception) { _status.Text = "Report unavailable."; RefreshReports(); }
        };
    }

    public void Register<T>(string name, Func<QBEReport<T>> factory) where T : class, new()
        => Register(name, factory, () => true);

    /// <summary>Register with a live catalog permission. Factories run only on authorized Open.</summary>
    public void Register<T>(string name, Func<QBEReport<T>> factory, Func<bool> canOpen) where T : class, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(canOpen);
        if (_reports.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Duplicate report name.", nameof(name));
        _reports.Add(new(name, () => factory(), canOpen));
        RefreshReports();
    }

    private static bool Allowed(Entry entry)
    {
        try { return entry.CanOpen(); }
        catch (Exception) { return false; }
    }

    public void RefreshReports()
    {
        var selected = _list.SelectedIndex >= 0 && _list.SelectedIndex < _visible.Count
            ? _visible[_list.SelectedIndex].Name : null;
        _visible.Clear();
        _visible.AddRange(_reports.Where(Allowed));
        _list.Items.Clear();
        foreach (var report in _visible) _list.Items.Add(report.Name);
        if (_visible.Count > 0) _list.SelectedIndex = Math.Max(0, _visible.FindIndex(x => x.Name == selected));
        _open.Enabled = _visible.Count > 0;
    }

    public void OpenSelected()
    {
        if (_list.SelectedIndex >= 0 && _list.SelectedIndex < _visible.Count) Open(_visible[_list.SelectedIndex].Name);
    }

    public void OpenDefault() => Open(DefaultReport ?? throw new InvalidOperationException("No default report."));

    public void Open(string name)
    {
        var entry = _reports.SingleOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (entry is null || !Allowed(entry)) throw new PasseroAuthorizationException();
        var form = entry.Factory() ?? throw new InvalidOperationException("Report factory returned null.");
        try
        {
            if (!Allowed(entry)) throw new PasseroAuthorizationException();
            form.FormClosed += (_, _) => form.Dispose();
            form.Show();
        }
        catch { form.Dispose(); throw; }
    }
}
