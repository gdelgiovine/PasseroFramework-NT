using System.ComponentModel;
using System.Globalization;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

public enum LookUpMode { Standard, Enhanced }

public sealed class LookupCompletedEventArgs(ExecutionResult result, LookupOutcome? outcome) : EventArgs
{
    public ExecutionResult Result { get; } = result;
    public LookupOutcome? Outcome { get; } = outcome;
}

/// <summary>Designable value/display lookup editor. Attach a typed repository at runtime.
/// The editor owns requests, not repositories or ViewModels.</summary>
[DefaultEvent(nameof(LookUpCompleted)), DefaultProperty(nameof(ValueMember))]
public class DbLookUpTextBox : UserControl
{
    private readonly TextBox _input = new() { Dock = DockStyle.Fill };
    private readonly Button _search = new() { Text = "…", Width = 32, Dock = DockStyle.Right };
    private readonly Button _clear = new() { Text = "×", Width = 32, Dock = DockStyle.Right, Visible = false };
    private IDisposable? _session;
    private Action? _invalidate;
    private Func<string, bool, bool, CancellationToken, Task<(ExecutionResult Result, LookupOutcome? Outcome, object? Item, object? Value, string Text)>>? _resolve;
    private Func<Func<object?, ExecutionResult>>? _capture;
    private Func<bool>? _canEdit;
    private object? _value;
    private bool _updating, _pending, _disposed, _readOnly, _showSearch = true, _showClear;
    private long _revision;
    private string _valueMember = "", _displayMember = "";

    public DbLookUpTextBox()
    {
        Height = 28;
        Width = 220;
        Controls.Add(_input);
        Controls.Add(_clear);
        Controls.Add(_search);
        _input.TextChanged += InputChanged;
        _input.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; await LookUpAsync(); }
            else if (e.KeyCode == Keys.F4 && ShowSearchTool) { e.Handled = true; await SearchAsync(); }
        };
        _search.Click += async (_, _) => await SearchAsync();
        _clear.Click += (_, _) => ClearLookup();
    }

    [DefaultValue("")]
    public string ValueMember { get => _valueMember; set { if (_valueMember == value) return; Detach(); _valueMember = value ?? ""; } }
    [DefaultValue("")]
    public string DisplayMember { get => _displayMember; set { if (_displayMember == value) return; Detach(); _displayMember = value ?? ""; } }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public LookUpMode Mode => string.IsNullOrEmpty(DisplayMember) || ValueMember == DisplayMember
        ? LookUpMode.Standard : LookUpMode.Enhanced;
    [DefaultValue(true)]
    public bool ShowSearchTool { get => _showSearch; set { _showSearch = value; _search.Visible = value; } }
    [DefaultValue(false)]
    public bool ShowClearTool { get => _showClear; set { _showClear = value; _clear.Visible = value; } }
    [DefaultValue(false)]
    public bool LookUpOnEdit { get; set; }
    [DefaultValue(false)]
    public bool ReadOnly
    {
        get => _readOnly;
        set { _readOnly = value; _input.ReadOnly = value; _search.Enabled = _clear.Enabled = !value; if (value) Invalidate(); }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ValidLookUp { get; private set; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? Model { get; private set; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ExecutionResult? LastResult { get; private set; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DisplayText => _input.Text;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SearchText { get => _input.Text; set => _input.Text = value ?? ""; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool HasPendingInput => _pending;
    [Bindable(true), Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? Value
    {
        get => _value;
        set
        {
            if (value is DBNull) value = null;
            Invalidate();
            var changed = !Equals(_value, value);
            _value = value;
            Model = null; ValidLookUp = false; _pending = false; LastResult = null;
            SetText(Format(value));
            if (changed) ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;
    public event EventHandler<LookupCompletedEventArgs>? LookUpCompleted;

    /// <summary>Use with RadBinding.BindValue; unaccepted input must not flush as a previous key.</summary>
    public TValue ReadValue<TValue>()
    {
        if (_pending) throw new FormatException("Resolve the lookup input before saving.");
        if (_value is null && default(TValue) is not null) throw new FormatException("A lookup value is required.");
        return _value is null ? default! : (TValue)_value;
    }

    public void Attach<T>(IPasseroRepository<T> repository, Func<T, IReadOnlyList<Filter>>? selectedKey = null,
        Func<CancellationToken, Task<T?>>? search = null, Func<Func<T?, ExecutionResult>>? captureTarget = null,
        Func<bool>? canEdit = null, Func<IReadOnlyList<Filter>>? additionalKey = null, QuerySpec? scope = null) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(repository);
        Attach(() => repository, selectedKey, search, captureTarget, canEdit, additionalKey, scope);
    }

    public void Attach<T>(Func<IPasseroRepository<T>> source, Func<T, IReadOnlyList<Filter>>? selectedKey = null,
        Func<CancellationToken, Task<T?>>? search = null, Func<Func<T?, ExecutionResult>>? captureTarget = null,
        Func<bool>? canEdit = null, Func<IReadOnlyList<Filter>>? additionalKey = null, QuerySpec? scope = null) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(source);
        var metadata = EntityRuntime<T>.Resolve();
        var key = metadata.Member(ValueMember);
        var display = metadata.Member(string.IsNullOrEmpty(DisplayMember) ? ValueMember : DisplayMember);
        Detach();
        var session = new LookupSession<T>(source, scope);
        _session = session;
        _invalidate = session.Invalidate;
        _canEdit = canEdit;
        _capture = captureTarget is null ? null : () =>
        {
            var apply = captureTarget();
            return item => apply((T?)item);
        };
        IReadOnlyList<Filter> Filters(string name, object? value) =>
            [new Filter(name, value), .. (additionalKey?.Invoke() ?? Array.Empty<Filter>())];
        _resolve = async (input, picker, byValue, token) =>
        {
            ExecutionResult<LookupResult<T>> result;
            if (picker && search is not null)
                result = await session.SelectAsync(search, row =>
                {
                    var keys = selectedKey?.Invoke(row) ?? metadata.KeyMembers.Select(m => new Filter(m.Name, m.GetValue(row))).ToArray();
                    var combined = keys.Concat(additionalKey?.Invoke() ?? Array.Empty<Filter>()).Distinct().ToArray();
                    return combined;
                }, token);
            else if (byValue)
                result = await session.FindAsync(Filters(key.Name, _value), token);
            else
                result = await session.FindAsync(Filters(display.Name, Parse(input, display.ValueType)), token);
            var row = result.Value?.Item;
            return (result, result.Value?.Outcome, row, row is null ? null : key.GetValue(row),
                row is null ? input : Format(display.GetValue(row)));
        };
    }

    public Task<ExecutionResult> LookUpAsync(CancellationToken ct = default) => ResolveAsync(false, false, ct);
    public Task<ExecutionResult> SearchAsync(CancellationToken ct = default) => ResolveAsync(true, false, ct);
    /// <summary>Resolve an externally bound key to a display value; never edit the target.</summary>
    public Task<ExecutionResult> RefreshValueAsync(CancellationToken ct = default) => ResolveAsync(false, true, ct);
    private bool Editable() => !_disposed && Enabled && !ReadOnly && _canEdit?.Invoke() != false;

    private async Task<ExecutionResult> ResolveAsync(bool picker, bool byValue, CancellationToken ct)
    {
        const string context = "DbLookUpTextBox";
        Invalidate();
        var revision = _revision;
        ExecutionResult result;
        LookupOutcome? outcome = null;
        try
        {
            if (_disposed || (!byValue && !Editable())) throw new PasseroAuthorizationException();
            var resolve = _resolve ?? throw new InvalidOperationException("Attach a lookup repository first.");
            var apply = byValue ? null : _capture?.Invoke();
            var found = await resolve(_input.Text, picker, byValue, ct);
            if (revision != _revision || _disposed || ct.IsCancellationRequested)
                return ExecutionResult.FromOutcome(context, OperationOutcome.Canceled);
            if (!byValue && !Editable()) throw new PasseroAuthorizationException();
            result = found.Result;
            outcome = found.Outcome;
            if (byValue && outcome != LookupOutcome.Found) { Model = null; ValidLookUp = false; }
            if (result.Success && outcome == LookupOutcome.Found)
            {
                result = apply?.Invoke(found.Item) ?? result;
                if (result.Success && result.Outcome != OperationOutcome.Vetoed && revision == _revision)
                {
                    if (byValue) { Model = found.Item; ValidLookUp = true; _pending = false; SetText(found.Text); }
                    else Publish(found.Item, found.Value, found.Text);
                }
            }
        }
        catch (Exception error) { result = ExecutionResult.FromException(context, error, ct.IsCancellationRequested); }
        if (revision == _revision && !_disposed)
        {
            if (result.ErrorKind == ExecutionErrorKind.Authorization) { Model = null; ValidLookUp = false; }
            Complete(result, outcome);
        }
        return result;
    }

    public ExecutionResult ClearLookup()
    {
        const string context = "DbLookUpTextBox.Clear";
        Invalidate();
        var revision = _revision;
        ExecutionResult result;
        try
        {
            if (!Editable()) throw new PasseroAuthorizationException();
            var apply = _capture?.Invoke();
            result = apply?.Invoke(null) ?? ExecutionResult.FromOutcome(context, OperationOutcome.Succeeded);
            if (result.Success && result.Outcome != OperationOutcome.Vetoed && revision == _revision)
                Publish(null, null, "");
        }
        catch (Exception error) { result = ExecutionResult.FromException(context, error); }
        if (revision == _revision && !_disposed) Complete(result, LookupOutcome.EmptyKey);
        return result;
    }

    private void Publish(object? row, object? value, string text)
    {
        Model = row; ValidLookUp = row is not null; _pending = false;
        _value = value; SetText(text); ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Complete(ExecutionResult result, LookupOutcome? outcome)
    {
        LastResult = result;
        LookUpCompleted?.Invoke(this, new(result, outcome));
    }

    private async void InputChanged(object? sender, EventArgs e)
    {
        if (_updating || _disposed) return;
        Invalidate(); Model = null; ValidLookUp = false; _pending = true;
        ValueChanged?.Invoke(this, EventArgs.Empty);
        if (LookUpOnEdit && _resolve is not null && Editable()) await LookUpAsync();
    }

    private static string Format(object? value) => Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
    private static object? Parse(string text, Type type)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string)) return text;
        if (type == typeof(Guid)) return Guid.Parse(text);
        if (type.IsEnum) return Enum.Parse(type, text, true);
        return Convert.ChangeType(text, type, CultureInfo.CurrentCulture);
    }
    private void SetText(string text)
    {
        _updating = true;
        try { _input.Text = text; }
        finally { _updating = false; }
    }
    private void Invalidate() { ++_revision; _invalidate?.Invoke(); }
    public void Detach()
    {
        Invalidate(); _session?.Dispose(); _session = null;
        _invalidate = null; _resolve = null; _capture = null; _canEdit = null;
        Model = null; ValidLookUp = false; LastResult = null;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { _disposed = true; Detach(); }
        base.Dispose(disposing);
    }
}

/// <summary>Enhanced DEV control name; shares the same typed lookup engine.</summary>
public sealed class DbLookUpTextBoxN : DbLookUpTextBox { }
