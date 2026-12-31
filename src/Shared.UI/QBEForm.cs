using System.ComponentModel;
using System.Globalization;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Shared runtime QBE editor and read-only result preview for both UI platforms.</summary>
public class QBEForm<T> : Form where T : class, new()
{
    private readonly QbeSession<T> _session;
    private readonly QbeSelectionMode? _selectionMode;
    private readonly QbeResultMode? _resultMode;
    private readonly QbeResultTarget<T>? _resultTarget;
    private readonly Func<QbeResult<T>, CancellationToken, Task>? _resultCallback;
    private readonly List<Editor> _editors = [];
    public DataGridView QueryGrid { get; } = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoGenerateColumns = false, RowHeadersVisible = false
    };
    private readonly TabControl _modes = new() { Dock = DockStyle.Fill };
    private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
    private readonly FlowLayoutPanel _toolbar = new() { Dock = DockStyle.Bottom, Height = 54, WrapContents = false, AutoScroll = true };
    private readonly Label _position = new() { Text = "0 / 0", AutoSize = true };
    private readonly CheckBox _contains = new() { Text = "Use CONTAINS operator", AutoSize = true, Checked = true };
    private readonly Button _first = new() { Text = "First", AutoSize = true };
    private readonly Button _previous = new() { Text = "Previous", AutoSize = true };
    private readonly Button _next = new() { Text = "Next", AutoSize = true };
    private readonly Button _last = new() { Text = "Last", AutoSize = true };
    private readonly Button _close = new() { Text = "Close", AutoSize = true };
    private readonly Button _saveFilters = new() { Text = "Save Filters", AutoSize = true, Visible = false };
    private readonly Button _loadFilters = new() { Text = "Load Filters", AutoSize = true, Visible = false };
    private readonly Label _sortLabel = new() { Text = "Sort", AutoSize = true };
    private readonly TabPage _exportPage = new() { Text = "Export" };
    private readonly FlowLayoutPanel _previewExportActions = new() { Dock = DockStyle.Top, Height = 48 };
    private readonly ComboBox _exportFormat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly Button _export = new() { Text = "Export", AutoSize = true, Enabled = false };
    private readonly TabPage _queryGridPage = new() { Text = "Query Criteria" };
    private readonly TabPage _builderPage = new() { Text = "Query Builder" };
    public QbeQueryBuilder<T> QueryBuilder { get; }
    private bool _builderSelected;
    [DefaultValue(false)]
    public bool UseQueryBuilder
    {
        get => _builderSelected;
        set { EnsureIdle(); _modes.SelectedIndex = value ? 1 : 0; }
    }
    private readonly ComboBox _sort = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly CheckBox _descending = new() { Text = "Descending", AutoSize = true };
    private readonly CheckBox _any = new() { Text = "Match any", AutoSize = true };
    private readonly TextBox _limit = new() { Text = "100", Width = 55 };
    private readonly Button _search = new() { Text = "Refresh", AutoSize = true };
    private readonly Button _apply = new() { Text = "Select", AutoSize = true };
    private readonly Button _clear = new() { Text = "Reset Filters", AutoSize = true };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, Enabled = false };
    protected FlowLayoutPanel Actions { get; } = new() { Dock = DockStyle.Top, Height = 34, WrapContents = false, AutoScroll = true };
    protected Label StatusLabel => _status;
    private readonly Label _status = new() { AutoSize = true };
    private bool _disposed, _running;
    [DefaultValue(true)]
    public bool UseContainsOperator { get => _contains.Checked; set { EnsureIdle(); _contains.Checked = value; } }
    private bool _showFilterPresetButtons;
    [DefaultValue(false)]
    public bool ShowFilterPresetButtons { get => _showFilterPresetButtons; set { _showFilterPresetButtons = value; _saveFilters.Visible = _loadFilters.Visible = value; } }
    public event EventHandler<QbeGridPresetEventArgs>? QueryGridSaving;
    public event EventHandler<QbeGridPresetEventArgs>? QueryGridLoading;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CultureInfo FilterCulture { get; set; } = CultureInfo.CurrentCulture;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<DateOnly>? WorkDateProvider
    {
        get => _session.Definition.WorkDateProvider;
        set { EnsureIdle(); _session.Definition.WorkDateProvider = QueryBuilder.WorkDateProvider = value; }
    }
    public DataGridView ResultGrid { get; } = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true
    };
    public IReadOnlyList<T> Results { get; private set; } = Array.Empty<T>();
    public QuerySpec? LastPreviewQuery { get; private set; }
    public OperationOutcome LastApplyOutcome { get; private set; }
    public Exception? LastError { get; private set; }

    /// <summary>The explicitly accepted rows, or null until selection succeeds. Closing cancels.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<T>? AcceptedSelection { get; private set; }

    public QBEForm(QbeSession<T> session) : this(session, (QbeSelectionMode?)null) { }

    public QBEForm(QbeSession<T> session, QbeSelectionMode selectionMode) : this(session, (QbeSelectionMode?)selectionMode) { }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ExecutionResult<QbeResult<T>>? LastResult { get; private set; }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public QbeResult<T>? AcceptedResult { get; private set; }

    public QBEForm(QbeSession<T> session, QbeResultMode mode, QbeResultTarget<T>? target = null,
        Func<QbeResult<T>, CancellationToken, Task>? callback = null) : this(session, null, mode, target, callback) { }

    private QBEForm(QbeSession<T> session, QbeSelectionMode? selectionMode, QbeResultMode? resultMode = null,
        QbeResultTarget<T>? resultTarget = null, Func<QbeResult<T>, CancellationToken, Task>? resultCallback = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        if (selectionMode.HasValue && !Enum.IsDefined(selectionMode.Value)) throw new ArgumentOutOfRangeException(nameof(selectionMode));
        _selectionMode = selectionMode;
        if (resultMode.HasValue && !Enum.IsDefined(resultMode.Value)) throw new ArgumentOutOfRangeException(nameof(resultMode));
        _resultMode = resultMode;
        _resultTarget = resultTarget;
        _resultCallback = resultCallback;
        bool single = selectionMode == QbeSelectionMode.Single ||
            resultMode is QbeResultMode.BoundControls or QbeResultMode.SingleRowItem or QbeResultMode.SingleRowSQLQuery;
        if (single) ResultGrid.MultiSelect = false;
        Text = "Find";
        Width = 940;
        Height = 680;
        QueryBuilder = new QbeQueryBuilder<T>(session.Definition.Fields) { Dock = DockStyle.Fill, WorkDateProvider = session.Definition.WorkDateProvider };
        _queryGridPage.Controls.Add(QueryGrid);
        _contains.Dock = DockStyle.Top;
        _queryGridPage.Controls.Add(_contains);
        _builderPage.Controls.Add(QueryBuilder);
        _modes.TabPages.Add(_queryGridPage);
        _modes.TabPages.Add(_builderPage);
        _modes.TabPages.Add(_exportPage);
        _modes.SelectedIndex = 0;
        _modes.SelectedIndexChanged += (_, _) =>
        {
            if (_modes.SelectedIndex is 0 or 1) _builderSelected = _modes.SelectedIndex == 1;
            _any.Enabled = !UseQueryBuilder && !_running;
        };

        var actions = Actions;
        actions.Controls.Add(_sortLabel);
        actions.Controls.Add(_sort);
        actions.Controls.Add(_descending);
        actions.Controls.Add(_any);
        actions.Controls.Add(new Label { Text = "Max Rows", AutoSize = true });
        actions.Controls.Add(_limit);
        actions.Controls.Add(_status);
        QueryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Field", HeaderText = "Column", Width = 180, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        QueryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value/Condition", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });

        var resultHeader = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, WrapContents = false };
        resultHeader.Controls.Add(new Label { Text = "Query Results", AutoSize = true });
        var selectAll = new Button { Text = "Select/Unselect all", AutoSize = true };
        selectAll.Click += (_, _) =>
        {
            if (ResultGrid.SelectedRows.Count == ResultGrid.Rows.Count) ResultGrid.ClearSelection();
            else ResultGrid.SelectAll();
        };
        var autoSize = new Button { Text = "Autosize", AutoSize = true };
        autoSize.Click += (_, _) => ResultGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
        if (!single) resultHeader.Controls.Add(selectAll);
        else selectAll.Dispose();
        resultHeader.Controls.Add(autoSize);
        _split.Panel1.Controls.Add(ResultGrid);
        _split.Panel1.Controls.Add(resultHeader);
        _split.Panel2.Controls.Add(_modes);
        _split.Panel2.Controls.Add(actions);
        _split.Panel2.Controls.Add(new Label { Text = "Query Manager", Dock = DockStyle.Top, Height = 24 });

        var exportActions = _previewExportActions;
        foreach (var format in Enum.GetNames<QbeExportFormat>()) _exportFormat.Items.Add(format);
        _exportFormat.SelectedIndex = 0;
        exportActions.Controls.Add(_exportFormat);
        exportActions.Controls.Add(_export);
        _exportPage.Controls.Add(exportActions);
        _export.Click += (_, _) => RunExport();

        foreach (var control in new Control[] { _first, _previous, _position, _next, _last, _search, _clear,
            _apply, _saveFilters, _loadFilters, _cancel, _close }) _toolbar.Controls.Add(control);
#if WISEJ
        _first.ImageSource = "icon-first"; _previous.ImageSource = "icon-left";
        _next.ImageSource = "icon-right"; _last.ImageSource = "icon-last";
        _search.ImageSource = "icon-redo"; _clear.ImageSource = "tab-close";
        _apply.ImageSource = "icon-check"; _saveFilters.ImageSource = "icon-save";
        _loadFilters.ImageSource = "icon-open"; _close.ImageSource = "icon-exit";
#endif
        _first.Click += (_, _) => MoveResult(0);
        _previous.Click += (_, _) => MoveResult(ResultIndex - 1);
        _next.Click += (_, _) => MoveResult(ResultIndex + 1);
        _last.Click += (_, _) => MoveResult(ResultGrid.Rows.Count - 1);
        ResultGrid.RowEnter += (_, e) => UpdatePosition(e.RowIndex);
        _saveFilters.Click += (_, _) => RequestSaveFilters();
        _loadFilters.Click += (_, _) => RequestLoadFilters();
        _close.Click += (_, _) => Close();
        _sort.Items.Add("(default)");
        _sort.SelectedIndex = 0;
        foreach (var field in session.Definition.Fields)
        {
            _sort.Items.Add(field.Caption);
            int index = QueryGrid.Rows.Add();
            var editor = new Editor(field, QueryGrid.Rows[index]);
            _editors.Add(editor);
            ResultGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = field.Property, HeaderText = field.Caption, ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable, Width = 125
            });
        }
        _split.Size = new System.Drawing.Size(900, 585);
        _split.SplitterDistance = 350;
        Controls.Add(_split);
        Controls.Add(_toolbar);
        UpdatePosition();
        _apply.Enabled = session.HasTarget || selectionMode.HasValue || resultMode.HasValue;
        _search.Click += async (_, _) => await RunFromUi(false);
        _apply.Click += async (_, _) =>
        {
            if (_resultMode.HasValue)
            {
                var result = await CompleteResultAsync();
                if (!_disposed && result.Success) Close();
            }
            else if (_selectionMode is null) await RunFromUi(true);
            else
            {
                try { AcceptSelection(); Close(); }
                catch (Exception ex) { LastError = ex; _status.Text = "Select valid preview rows."; }
            }
        };
        _clear.Click += (_, _) => ClearFilters();
        _cancel.Click += (_, _) => CancelActiveOperation();
        FormClosing += (_, e) =>
        {
            if (_running) { e.Cancel = true; CancelActiveOperation(); }
        };
    }

    /// <summary>Set or clear an individual editor by registered property name.</summary>
    public void SetFilter(string property, FilterOperator op, string value = "", string upper = "")
    {
        EnsureIdle();
        var e = _editors.SingleOrDefault(x => x.Field.Property == property)
            ?? throw new ArgumentException("Unknown QBE property.", nameof(property));
        if (!e.Field.Operators.Contains(op)) throw new ArgumentException("Unsupported operator.", nameof(op));
        QueryGrid.EndEdit();
        e.Set(op, value, upper);
    }

    /// <summary>Set the same text that a user enters in the Value/Condition cell.</summary>
    public void SetCondition(string property, string condition)
    {
        EnsureIdle();
        var e = _editors.SingleOrDefault(x => x.Field.Property == property)
            ?? throw new ArgumentException("Unknown QBE property.", nameof(property));
        QueryGrid.EndEdit();
        e.Condition = condition ?? "";
    }

    private int ResultIndex => ResultGrid.CurrentCell?.RowIndex ?? -1;
    private void MoveResult(int index)
    {
        if (_running || ResultGrid.Rows.Count == 0) return;
        index = Math.Clamp(index, 0, ResultGrid.Rows.Count - 1);
        ResultGrid.ClearSelection();
        ResultGrid.CurrentCell = ResultGrid.Rows[index].Cells[0];
        ResultGrid.Rows[index].Selected = true;
        UpdatePosition();
    }

    private void UpdatePosition(int? enteredIndex = null)
    {
        int count = ResultGrid.Rows.Count;
        int index = enteredIndex ?? ResultIndex;
        _position.Text = $"{(index >= 0 ? index + 1 : 0)} / {count}";
        _first.Enabled = !_running && count > 0 && index != 0;
        _previous.Enabled = !_running && index > 0;
        _next.Enabled = _last.Enabled = !_running && count > 0 && index < count - 1;
    }

    protected void RequestSaveFilters()
    {
        try { QueryGridSaving?.Invoke(this, new(SaveGridRules())); }
        catch (Exception ex) { LastError = ex; _status.Text = "Unable to save filters."; }
    }

    protected void RequestLoadFilters()
    {
        try
        {
            var args = new QbeGridPresetEventArgs();
            QueryGridLoading?.Invoke(this, args);
            if (!args.Cancel && args.Json is not null) LoadGridRules(args.Json);
        }
        catch (Exception ex) { LastError = ex; _status.Text = "Unable to load filters."; }
    }

    public virtual void ClearFilters()
    {
        EnsureIdle();
        QueryGrid.EndEdit();
        foreach (var e in _editors) e.Condition = "";
        QueryBuilder.Clear();
        _any.Checked = false;
        _sort.SelectedIndex = 0;
        _descending.Checked = false;
        _status.Text = "";
    }

    protected virtual IReadOnlyList<Sort>? GetSorts() => _sort.SelectedIndex > 0
        ? [new Sort(_editors[_sort.SelectedIndex - 1].Field.Property, _descending.Checked)] : null;

    /// <summary>Report mode keeps typed criteria and builder, with separate report sort and document export.</summary>
    protected void ConfigureReportTabs(Control sortControls, Control exportControls)
    {
        _apply.Visible = false;
        _previewExportActions.Visible = false;
        var sortPage = new TabPage { Text = "Sort" };
        sortPage.Controls.Add(sortControls);
        _modes.TabPages.Remove(_exportPage);
        _modes.TabPages.Add(sortPage);
        _modes.TabPages.Add(_exportPage);
        _exportPage.Controls.Add(exportControls);
    }

    protected void HideSingleSort()
    {
        _sort.Visible = _descending.Visible = false;
        _sortLabel.Visible = false;
    }

    // The limit is supplied at runtime (QBEReport has a different initial limit).
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int PageLimit
    {
        get => int.Parse(_limit.Text, NumberStyles.Integer, CultureInfo.InvariantCulture);
        set { EnsureIdle(); if (value is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(value)); _limit.Text = value.ToString(CultureInfo.InvariantCulture); }
    }

    public string SaveGridRules()
    {
        EnsureIdle();
        QueryGrid.EndEdit();
        return QbeRuleSetJson.Serialize(new(_any.Checked ? FilterMatch.Any : FilterMatch.All,
            _editors.Where(e => e.Enabled).Select(e => e.Input(_contains.Checked)).ToArray(), []));
    }

    public void LoadGridRules(string json)
    {
        EnsureIdle();
        var group = QbeRuleSetJson.Deserialize(json);
        if (group.Groups.Count != 0 || group.Rules.Select(r => r.Property).Distinct().Count() != group.Rules.Count ||
            group.Rules.Any(r => r.Values?.Any(v => v.Contains('\r') || v.Contains('\n')) == true))
            throw new ArgumentException("Preset cannot be represented in QueryGrid.");
        _ = _session.Definition.Build(group.Rules, group.Match, culture: FilterCulture);
        QueryGrid.EndEdit();
        foreach (var e in _editors) e.Condition = "";
        foreach (var rule in group.Rules)
            SetFilter(rule.Property, rule.Operator, rule.Operator == FilterOperator.In
                ? string.Join("\n", rule.Values!) : rule.Value ?? "", rule.Upper ?? "");
        _any.Checked = group.Match == FilterMatch.Any;
    }

    public QuerySpec BuildQuery()
    {
        if (!UseQueryBuilder) QueryGrid.EndEdit();
        int limit = int.Parse(_limit.Text, NumberStyles.Integer, CultureInfo.InvariantCulture);
        IReadOnlyList<Sort>? sorts = GetSorts();
        return UseQueryBuilder
            ? _session.Definition.BuildTree(QueryBuilder.GetTree(), sorts, limit, culture: CultureInfo.InvariantCulture)
            : _session.Definition.Build(_editors.Where(e => e.Enabled).Select(e => e.Input(_contains.Checked)), _any.Checked ? FilterMatch.Any : FilterMatch.All,
                sorts, limit, culture: FilterCulture);
    }

    public async Task SearchAsync(CancellationToken ct = default)
    {
        EnsureIdle();
        var query = BuildQuery();
        AcceptedSelection = null;
        AcceptedResult = null;
        LastResult = null;
        SetRunning(true);
        try
        {
            var rows = await _session.PreviewAsync(query, ct);
            if (_disposed) return;
            // Prepare values before touching the committed preview; no model binding/reflection.
            var cells = rows.Select(r => _session.Definition.Fields.Select(f => f.GetValue(r)).ToArray()).ToArray();
            ResultGrid.Rows.Clear();
            foreach (var values in cells) ResultGrid.Rows.Add(values);
            Results = rows;
            _export.Enabled = rows.Count > 0;
            UpdatePosition();
            LastPreviewQuery = query;
            _status.Text = $"{rows.Count} row(s) — limit {query.Limit}";
        }
        finally { if (!_disposed) SetRunning(false); else _running = false; }
    }

    /// <summary>Accept the displayed selection without applying a query or touching a target editor.</summary>
    public IReadOnlyList<T> AcceptSelection()
    {
        EnsureIdle();
        var mode = _selectionMode ?? throw new InvalidOperationException("This form applies queries, not selected rows.");
        AcceptedSelection = null;
        if (ResultGrid.Rows.Count != Results.Count)
            throw new InvalidOperationException("Result grid no longer matches the preview.");
        var positions = ResultGrid.SelectedRows.Cast<DataGridViewRow>().Select(row => row.Index);
        AcceptedSelection = _session.SelectRows(Results, positions, mode);
        LastError = null;
        return AcceptedSelection;
    }

    public async Task<OperationOutcome> ApplyAsync(CancellationToken ct = default)
    {
        EnsureIdle();
        if (_selectionMode.HasValue || _resultMode.HasValue) throw new InvalidOperationException("Use the configured result completion method.");
        var query = BuildQuery();
        SetRunning(true);
        LastApplyOutcome = OperationOutcome.None;
        try
        {
            var outcome = await _session.ApplyAsync(query, ct);
            LastApplyOutcome = outcome;
            if (!_disposed) _status.Text = outcome == OperationOutcome.Succeeded ? "Applied to ViewModel" : outcome.ToString();
            return outcome;
        }
        finally { if (!_disposed) SetRunning(false); else _running = false; }
    }

    public async Task<ExecutionResult<QbeResult<T>>> CompleteResultAsync(CancellationToken ct = default)
    {
        EnsureIdle();
        var mode = _resultMode ?? throw new InvalidOperationException("No result mode configured.");
        AcceptedResult = null;
        AcceptedSelection = null;
        LastError = null;
        LastApplyOutcome = OperationOutcome.None;
        try
        {
            bool directQuery = mode == QbeResultMode.AllRowsSQLQuery && _resultTarget is null;
            if (!directQuery && ResultGrid.Rows.Count != Results.Count)
                throw new InvalidOperationException("Result grid no longer matches the preview.");
            var query = directQuery ? BuildQuery() : null;
            var positions = ResultGrid.SelectedRows.Cast<DataGridViewRow>().Select(row => row.Index).ToArray();
            SetRunning(true);
            LastResult = await _session.CompleteResultAsync(mode, Results, positions, query, _resultTarget, _resultCallback, ct);
        }
        catch (Exception ex)
        {
            // UI validation errors also use the unified result contract.
            LastResult = ExecutionResult<QbeResult<T>>.Failure("QBE.Complete", ex, ct.IsCancellationRequested);
        }
        finally { if (_running && !_disposed) SetRunning(false); else _running = false; }
        LastApplyOutcome = LastResult.Outcome;
        LastError = LastResult.Exception ?? LastResult.CleanupError;
        AcceptedResult = LastResult.Value;
        if (AcceptedResult is not null && mode is QbeResultMode.SingleRowItem or QbeResultMode.MultipleRowsItems or QbeResultMode.AllRowsItems)
            AcceptedSelection = AcceptedResult.Rows;
        if (!_disposed) _status.Text = LastResult.Warning ? "Completed with warning." : LastResult.ResultMessage;
        return LastResult;
    }

    private async Task RunFromUi(bool apply)
    {
        LastError = null;
        try
        {
            if (apply) await ApplyAsync();
            else await SearchAsync();
        }
        catch (OperationCanceledException) { if (!_disposed) _status.Text = "Canceled"; }
        catch (Exception ex)
        {
            LastError = ex;
            if (!_disposed) _status.Text = ex is QbeValidationException q ? q.Message :
                ex is FormatException or ArgumentException ? "Invalid search criteria." :
                ex is UnauthorizedAccessException ? "Search not authorized." : "Search failed or target unavailable.";
        }
    }

    protected void SetRunning(bool running)
    {
        _running = running;
        _modes.Enabled = _sort.Enabled = _descending.Enabled = _limit.Enabled = !running;
        _saveFilters.Enabled = _loadFilters.Enabled = !running;
        ResultGrid.Enabled = !running;
        _export.Enabled = !running && Results.Count > 0;
        UpdatePosition();
        _any.Enabled = !running && !UseQueryBuilder;
        _search.Enabled = _clear.Enabled = !running;
        _apply.Enabled = !running && (_session.HasTarget || _selectionMode.HasValue || _resultMode.HasValue);
        _cancel.Enabled = running;
        if (running) _status.Text = "Searching…";
        OnRunningChanged(running);
    }

    protected virtual void OnRunningChanged(bool running) { }
    protected virtual void CancelActiveOperation() => _session.Cancel();
    protected bool IsFormDisposed => _disposed;

    protected void EnsureIdle()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_running || _session.IsBusy) throw new InvalidOperationException("Search already running.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            if (_running) CancelActiveOperation();
        }
        base.Dispose(disposing);
    }

    /// <summary>Export only the authorized query preview, not a second query.</summary>
    protected virtual void EnsureResultExportAllowed(QbeExportFormat format) { }

    public byte[] ExportResults(QbeExportFormat format)
    {
        EnsureIdle();
        EnsureResultExportAllowed(format);
        return QbeResultExport.Create(format, _session.Definition.Fields.Select(f => f.Caption).ToArray(),
            Results.Select(item => _session.Definition.Fields.Select(f => f.GetValue(item)).ToArray()).ToArray());
    }

    private void RunExport()
    {
        try
        {
            var format = Enum.Parse<QbeExportFormat>(_exportFormat.SelectedItem?.ToString() ?? "CSV");
            var bytes = ExportResults(format);
            var extension = format == QbeExportFormat.Excel ? "xlsx" : format.ToString().ToLowerInvariant();
#if WISEJ
            using var stream = new MemoryStream(bytes, writable: false);
            Application.Download(stream, "QueryResults." + extension);
#else
            using var dialog = new SaveFileDialog { FileName = "QueryResults." + extension, Filter = $"Export (*.{extension})|*.{extension}" };
            if (dialog.ShowDialog() == DialogResult.OK) File.WriteAllBytes(dialog.FileName, bytes);
#endif
        }
        catch (Exception ex) { LastError = ex; _status.Text = "Export failed."; }
    }

    private sealed class Editor
    {
        internal QbeField<T> Field { get; }
        private readonly DataGridViewRow _row;
        internal string Condition { get => _row.Cells[1].Value?.ToString() ?? ""; set => _row.Cells[1].Value = value; }
        internal bool Enabled => !string.IsNullOrWhiteSpace(Condition);

        internal Editor(QbeField<T> field, DataGridViewRow row)
        {
            Field = field;
            _row = row;
            row.Cells[0].Value = field.Caption;
            row.Cells[1].ToolTipText = "Value, =, <>, >, >=, <, <=, a..b, * / ?, IS NULL, IN [values]";
            Condition = "";
        }

        internal void Set(FilterOperator op, string value, string upper) => Condition = QbeConditionText.Format(op, value, upper);
        internal QbeInput Input(bool contains) => QbeConditionText.Parse(Field, Condition, contains);
    }
}
