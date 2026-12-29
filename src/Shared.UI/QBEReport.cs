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
    private IReadOnlyList<QbeReportFormat> _previewChoices = [];
    private QbeReportFormat _previewFormat = QbeReportFormat.Pdf;
    // Renderer capabilities and platform determine the runtime preview format.
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public QbeReportFormat PreviewFormat
    {
        get => _previewFormat;
        set
        {
            if (!_report.Formats.Contains(value)) throw new ArgumentException("Unsupported preview format.", nameof(value));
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
        foreach (var format in report.Formats) _format.Items.Add(format.Name);
        var pdf = report.Formats.ToList().FindIndex(f => f.Name.Equals("PDF", StringComparison.OrdinalIgnoreCase));
        _format.SelectedIndex = Math.Max(0, pdf);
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
        var preview = new Button { Text = "Preview / Print", AutoSize = true };
        preview.Click += async (_, _) => await RunFromUi(false);
        _previewChoices = report.Formats.Where(f => f.MediaType is "application/pdf" or "text/html").ToArray();
        var html = _previewChoices.FirstOrDefault(f => f.Name == "HTML5")
            ?? _previewChoices.FirstOrDefault(f => f.MediaType == "text/html");
        // On Linux use the web layout explicitly; native PDF remains selectable.
        PreviewFormat = _presenter is not IQbeNativeReportPresenter && !OperatingSystem.IsWindows() && html is not null ? html
            : pdf >= 0 ? report.Formats[pdf] : html ?? report.Formats[0];
        if (_presenter is not IQbeNativeReportPresenter && _previewChoices.Count > 1)
        {
            foreach (var choice in _previewChoices) _previewFormats.Items.Add(choice.Name);
            _previewFormats.SelectedIndex = _previewChoices.ToList().IndexOf(PreviewFormat);
            _previewFormats.SelectedIndexChanged += (_, _) =>
            {
                if (_previewFormats.SelectedIndex >= 0) PreviewFormat = _previewChoices[_previewFormats.SelectedIndex];
            };
            _reportActions.Controls.Add(new Label { Text = "Preview format", AutoSize = true });
            _reportActions.Controls.Add(_previewFormats);
        }
        preview.Enabled = true;
        var export = new Button { Text = "Export", AutoSize = true };
        export.Click += async (_, _) => await RunFromUi(true);
        _reportActions.Controls.Add(preview);
        _exportActions.Controls.Add(export);
        ConfigureReportTabs(_sortActions, _exportActions);
        Controls.Add(_reportActions);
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
        var query = BuildQuery();
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _render = operation;
        LastRenderError = null;
        LastOutput = null;
        LastNativePreview = null;
        SetRunning(true);
        try
        {
            var output = await _report.RenderAsync(query, format, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (!IsFormDisposed)
            {
                await _presenter.PresentAsync(output, export, operation.Token);
                operation.Token.ThrowIfCancellationRequested();
                if (!IsFormDisposed)
                {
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
            if (export) await RenderAsync(_report.Formats[_format.SelectedIndex], true);
            else await PreviewAsync();
        }
        catch (OperationCanceledException) { if (!IsFormDisposed) StatusLabel.Text = "Canceled"; }
        catch (Exception ex) { LastRenderError = ex; if (!IsFormDisposed) StatusLabel.Text = "Report failed or unavailable."; }
    }

    protected override void OnRunningChanged(bool running) => _reportActions.Enabled = !running;
    protected override void CancelActiveOperation() { _render?.Cancel(); base.CancelActiveOperation(); }
}

/// <summary>Heterogeneous catalog. Each registration owns its own report/session factory and UI presenter.</summary>
public sealed class QBEReportManager : Form
{
    private readonly List<(string Name, Func<Form> Factory)> _reports = [];
    private readonly ComboBox _list = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _open = new() { Dock = DockStyle.Top, Text = "Open report" };
    [DefaultValue(null)]
    public string? DefaultReport { get; set; }
    public QBEReportManager()
    {
        Text = "Reports";
        Width = 440;
        Height = 150;
        Controls.Add(_open);
        Controls.Add(_list);
        _open.Click += (_, _) => OpenSelected();
    }

    public void Register<T>(string name, Func<QBEReport<T>> factory) where T : class, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(factory);
        if (_reports.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Duplicate report name.", nameof(name));
        _reports.Add((name, () => factory()));
        _list.Items.Add(name);
        if (_list.SelectedIndex < 0) _list.SelectedIndex = 0;
    }

    public void OpenSelected()
    {
        if (_list.SelectedIndex >= 0) Open(_reports[_list.SelectedIndex].Name);
    }

    public void OpenDefault() => Open(DefaultReport ?? throw new InvalidOperationException("No default report."));

    public void Open(string name)
    {
        var entry = _reports.Single(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        var form = entry.Factory();
        // Modeless on both platforms; disposal follows platform close lifecycle.
        form.FormClosed += (_, _) => form.Dispose();
        try { form.Show(); }
        catch { form.Dispose(); throw; }
    }
}
