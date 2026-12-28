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
    private readonly List<Editor> _editors = [];
    public DataGridView QueryGrid { get; } = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoGenerateColumns = false
    };
    private readonly TabControl _modes = new() { Dock = DockStyle.Top, Height = 290 };
    private readonly TabPage _queryGridPage = new() { Text = "QueryGrid" };
    private readonly TabPage _builderPage = new() { Text = "QueryBuilder" };
    public QbeQueryBuilder<T> QueryBuilder { get; }
    public bool UseQueryBuilder
    {
        get => _modes.SelectedIndex == 1;
        set { EnsureIdle(); _modes.SelectedIndex = value ? 1 : 0; }
    }
    private readonly ComboBox _sort = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly CheckBox _descending = new() { Text = "Descending", AutoSize = true };
    private readonly CheckBox _any = new() { Text = "Match any", AutoSize = true };
    private readonly TextBox _limit = new() { Text = "100", Width = 55 };
    private readonly Button _search = new() { Text = "Search", AutoSize = true };
    private readonly Button _apply = new() { Text = "Apply", AutoSize = true };
    private readonly Button _clear = new() { Text = "Clear", AutoSize = true };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, Enabled = false };
    protected FlowLayoutPanel Actions { get; } = new() { Dock = DockStyle.Top, Height = 72, WrapContents = true, AutoScroll = true };
    protected Label StatusLabel => _status;
    private readonly Label _status = new() { AutoSize = true };
    private bool _disposed, _running;

    public CultureInfo FilterCulture { get; set; } = CultureInfo.CurrentCulture;
    public DataGridView ResultGrid { get; } = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AutoGenerateColumns = false
    };
    public IReadOnlyList<T> Results { get; private set; } = Array.Empty<T>();
    public QuerySpec? LastPreviewQuery { get; private set; }
    public OperationOutcome LastApplyOutcome { get; private set; }
    public Exception? LastError { get; private set; }

    public QBEForm(QbeSession<T> session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        Text = "Query by Example";
        Width = 880;
        Height = 620;
        _modes.Height = Math.Min(300, Math.Max(190, session.Definition.Fields.Count * 39 + 50));
        QueryBuilder = new QbeQueryBuilder<T>(session.Definition.Fields) { Dock = DockStyle.Fill };
        _queryGridPage.Controls.Add(QueryGrid);
        _builderPage.Controls.Add(QueryBuilder);
        _modes.TabPages.Add(_queryGridPage);
        _modes.TabPages.Add(_builderPage);
        _modes.SelectedIndex = 0;
        _modes.SelectedIndexChanged += (_, _) => _any.Enabled = !UseQueryBuilder && !_running;
        var actions = Actions;
        actions.Controls.Add(new Label { Text = "Sort", AutoSize = true });
        actions.Controls.Add(_sort);
        actions.Controls.Add(_descending);
        actions.Controls.Add(_any);
        actions.Controls.Add(new Label { Text = "Limit", AutoSize = true });
        actions.Controls.Add(_limit);
        actions.Controls.Add(_search);
        actions.Controls.Add(_apply);
        actions.Controls.Add(_clear);
        actions.Controls.Add(_cancel);
        actions.Controls.Add(_status);
        QueryGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Use", HeaderText = "Use", Width = 48, SortMode = DataGridViewColumnSortMode.NotSortable });
        QueryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Field", HeaderText = "Field", Width = 150, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        QueryGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Operator", HeaderText = "Operator", Width = 145, SortMode = DataGridViewColumnSortMode.NotSortable });
        QueryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value (IN: one per line)", Width = 200, SortMode = DataGridViewColumnSortMode.NotSortable });
        QueryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Upper", HeaderText = "Upper bound", Width = 150, SortMode = DataGridViewColumnSortMode.NotSortable });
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
        Controls.Add(ResultGrid);
        Controls.Add(actions);
        Controls.Add(_modes);
        _apply.Enabled = session.HasTarget;
        _search.Click += async (_, _) => await RunFromUi(false);
        _apply.Click += async (_, _) => await RunFromUi(true);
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
        e.Set(op, value, upper, true);
    }

    public virtual void ClearFilters()
    {
        EnsureIdle();
        QueryGrid.EndEdit();
        foreach (var e in _editors) e.Set(e.Field.Operators[0], "", "", false);
        QueryBuilder.Clear();
        _any.Checked = false;
        _sort.SelectedIndex = 0;
        _descending.Checked = false;
        _status.Text = "";
    }

    protected virtual IReadOnlyList<Sort>? GetSorts() => _sort.SelectedIndex > 0
        ? [new Sort(_editors[_sort.SelectedIndex - 1].Field.Property, _descending.Checked)] : null;

    protected void HideSingleSort()
    {
        _sort.Visible = _descending.Visible = false;
        Actions.Controls[0].Visible = false;
    }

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
            _editors.Where(e => e.Enabled).Select(e => e.Input()).ToArray(), []));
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
        foreach (var e in _editors) e.Set(e.Field.Operators[0], "", "", false);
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
            : _session.Definition.Build(_editors.Where(e => e.Enabled).Select(e => e.Input()), _any.Checked ? FilterMatch.Any : FilterMatch.All,
                sorts, limit, culture: FilterCulture);
    }

    public async Task SearchAsync(CancellationToken ct = default)
    {
        EnsureIdle();
        var query = BuildQuery();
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
            LastPreviewQuery = query;
            _status.Text = $"{rows.Count} row(s) — limit {query.Limit}";
        }
        finally { if (!_disposed) SetRunning(false); else _running = false; }
    }

    public async Task<OperationOutcome> ApplyAsync(CancellationToken ct = default)
    {
        EnsureIdle();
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
        _any.Enabled = !running && !UseQueryBuilder;
        _search.Enabled = _clear.Enabled = !running;
        _apply.Enabled = !running && _session.HasTarget;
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

    private sealed class Editor
    {
        internal QbeField<T> Field { get; }
        private readonly DataGridViewRow _row;
        internal bool Enabled => _row.Cells[0].Value is true;

        internal Editor(QbeField<T> field, DataGridViewRow row)
        {
            Field = field;
            _row = row;
            var cell = (DataGridViewComboBoxCell)row.Cells[2];
            foreach (var op in field.Operators) cell.Items.Add(op.ToString());
            row.Cells[1].Value = field.Caption;
            Set(field.Operators[0], "", "", false);
        }

        internal void Set(FilterOperator op, string value, string upper, bool enabled)
        {
            _row.Cells[0].Value = enabled;
            _row.Cells[2].Value = op.ToString();
            _row.Cells[3].Value = value;
            _row.Cells[4].Value = upper;
        }

        internal QbeInput Input()
        {
            if (!Enum.TryParse<FilterOperator>(_row.Cells[2].Value?.ToString(), out var op) || !Field.Operators.Contains(op))
                throw new QbeValidationException(Field.Property, "Invalid operator.");
            var value = _row.Cells[3].Value?.ToString() ?? "";
            return op switch
            {
                FilterOperator.IsNull or FilterOperator.IsNotNull => new(Field.Property, op),
                FilterOperator.Between => new(Field.Property, op, value, _row.Cells[4].Value?.ToString() ?? ""),
                FilterOperator.In => new(Field.Property, op, Values: value.Split(["\r\n", "\n"], StringSplitOptions.None)),
                _ => new(Field.Property, op, value)
            };
        }
    }
}

