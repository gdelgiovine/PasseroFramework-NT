using System.ComponentModel;
using System.Globalization;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Metadata-driven editor bindings. Register existing controls without reflection
/// or platform-specific model access. Edits are staged only on explicit Flush.</summary>
public sealed class RadBinding<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly ValidationAdapter<T> _validation;
    private readonly BindingAdapter<T>? _source;
    private readonly BindingSource? _nativeSource;
    private readonly List<Slot> _slots = [];
    private readonly CultureInfo _culture;
    private readonly IFieldPresentationPolicy? _presentationPolicy;
    private T? _bound;
    private bool _refreshing, _disposed;
    public event EventHandler? EditorPending;
    public bool HasPendingEditor => _slots.Any(s => s.Dirty);
    internal bool HasPresentationPolicy => _presentationPolicy is not null;
    internal bool IsActive => !_disposed && !_vm.IsDisposed;

    public RadBinding(ViewModel<T> vm, ValidationAdapter<T> validation,
        BindingSource? source = null, CultureInfo? culture = null)
        : this(vm, validation, source, culture, null) { }

    /// <summary>Restrictive UI policy is supported only for direct editors, never a native
    /// BindingSource that could independently republish a hidden value.</summary>
    public RadBinding(ViewModel<T> vm, ValidationAdapter<T> validation, BindingSource? source,
        CultureInfo? culture, IFieldPresentationPolicy? presentationPolicy)
    {
        if (presentationPolicy is not null && source is not null)
            throw new ArgumentException("Presentation policies require direct controls without a BindingSource.", nameof(source));
        _presentationPolicy = presentationPolicy;
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _validation = validation ?? throw new ArgumentNullException(nameof(validation));
        validation.CheckOwner(vm);
        _culture = culture ?? CultureInfo.CurrentCulture;
        _nativeSource = source;
        _source = source is null ? null : new BindingAdapter<T>(vm, source);
        _bound = vm.ModelItem;
        vm.PropertyChanged += ModelChanged;
        vm.CommandsChanged += CommandsChanged;
    }

    /// <summary>Text editors support strings, nullable primitive values, dates and enums.
    /// A blank non-string nullable member is null; blank required input is a conversion error.</summary>
    public void BindText(TextBox control, string member, bool allowExistingKeyEdit = false)
        => BindTextCore(control, member, allowExistingKeyEdit, null);

    private void BindTextCore(TextBox control, string member, bool allowExistingKeyEdit, Binding? native)
    {
        ArgumentNullException.ThrowIfNull(control);
        var field = _vm.Metadata.Member(member);
        var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
        if (!IsTextType(type)) throw new ArgumentException("Use BindValue for this member.", nameof(member));
        CheckControl(control, field, native);
        var oldMode = native?.DataSourceUpdateMode;
        if (native is not null) native.DataSourceUpdateMode = DataSourceUpdateMode.Never;
        var oldMax = control.MaxLength;
        var oldReadOnly = control.ReadOnly;
        var oldEnabled = control.Enabled;
        if (type == typeof(string) && field.MaxLength is int max && max > 0)
            control.MaxLength = oldMax > 0 ? Math.Min(oldMax, max) : max;
        Register(control, field, () => ParseText(control.Text, field), value =>
            control.Text = FormatText(value),
            writable => { control.Enabled = oldEnabled; control.ReadOnly = oldReadOnly || !writable; },
            handler => control.TextChanged += handler, handler => control.TextChanged -= handler,
            () => { control.MaxLength = oldMax; control.ReadOnly = oldReadOnly; control.Enabled = oldEnabled;
                if (native is not null) native.DataSourceUpdateMode = oldMode!.Value; },
            oldReadOnly || !oldEnabled || oldMode == DataSourceUpdateMode.Never, allowExistingKeyEdit);
    }

    public void BindCheck(CheckBox control, string member, bool allowExistingKeyEdit = false)
        => BindCheckCore(control, member, allowExistingKeyEdit, null);

    private void BindCheckCore(CheckBox control, string member, bool allowExistingKeyEdit, Binding? native)
    {
        ArgumentNullException.ThrowIfNull(control);
        var field = _vm.Metadata.Member(member);
        if (field.ValueType != typeof(bool)) throw new ArgumentException("CheckBox requires a Boolean member.", nameof(member));
        CheckControl(control, field, native);
        var oldMode = native?.DataSourceUpdateMode;
        if (native is not null) native.DataSourceUpdateMode = DataSourceUpdateMode.Never;
        var enabled = control.Enabled;
        Register(control, field, () => control.Checked, v => control.Checked = v is true,
            writable => control.Enabled = enabled && writable,
            handler => control.CheckedChanged += handler, handler => control.CheckedChanged -= handler,
            () => { control.Enabled = enabled;
                if (native is not null) native.DataSourceUpdateMode = oldMode!.Value; }, !enabled || oldMode == DataSourceUpdateMode.Never, allowExistingKeyEdit);
    }

    /// <summary>Bind any typed editor (for example ComboBox.SelectedValue) using explicit
    /// value and event adapters. Null is valid only for nullable members.</summary>
    public void BindValue<TValue>(Control control, string member, Func<TValue> read, Action<TValue> write,
        Action<EventHandler> subscribe, Action<EventHandler> unsubscribe, Action<bool> setWritable,
        TValue emptyValue = default!, bool allowExistingKeyEdit = false)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        ArgumentNullException.ThrowIfNull(setWritable);
        var field = _vm.Metadata.Member(member);
        if (field.ValueType != typeof(TValue)) throw new ArgumentException("Editor type must match the Model member.", nameof(member));
        CheckControl(control, field);
        var enabled = control.Enabled;
        Register(control, field, () => read(), value => write(value is null ? emptyValue : (TValue)value),
            writable => setWritable(enabled && writable), subscribe, unsubscribe,
            () => setWritable(enabled), !enabled, allowExistingKeyEdit);
    }

    /// <summary>Opt-in discovery: a TextBox or CheckBox with Tag "passero:Member"
    /// is bound; unrelated controls and tags are left alone.</summary>
    public int BindControls(Control root)
    {
        ArgumentNullException.ThrowIfNull(root);
        EnsureActive();
        int count = 0;
        void Walk(Control parent)
        {
            if (parent.Tag is string tag && tag.StartsWith("passero:", StringComparison.Ordinal))
            {
                var member = tag["passero:".Length..];
                if (parent is TextBox text) BindText(text, member);
                else if (parent is CheckBox check) BindCheck(check, member);
                else throw new ArgumentException("Use BindValue for this tagged control.");
                count++;
            }
            foreach (Control child in parent.Controls) Walk(child);
        }
        Walk(root);
        return count;
    }

    /// <summary>Adopt existing designer Text/Checked bindings to this component's dedicated
    /// BindingSource. Native display is retained; immediate write-back is disabled while
    /// attached so all conversion and validation follows the staged editor path.
    /// Other controls and data sources remain untouched.</summary>
    public int BindDesignerControls(Control root)
    {
        ArgumentNullException.ThrowIfNull(root);
        EnsureActive();
        if (_nativeSource is null) throw new InvalidOperationException("A dedicated BindingSource is required.");
        int count = 0;
        void Walk(Control parent)
        {
            foreach (Binding binding in parent.DataBindings)
            {
                if (!ReferenceEquals(binding.DataSource, _nativeSource)) continue;
                var member = binding.BindingMemberInfo.BindingMember;
                if (parent is TextBox text && binding.PropertyName == "Text")
                { BindTextCore(text, member, false, binding); count++; }
                else if (parent is CheckBox check && binding.PropertyName == "Checked")
                { BindCheckCore(check, member, false, binding); count++; }
            }
            foreach (Control child in parent.Controls) Walk(child);
        }
        Walk(root);
        return count;
    }

    private void CheckControl(Control control, IEntityMember<T> field, Binding? native = null)
    {
        EnsureActive();
        if (control.DataBindings.Count != (native is null ? 0 : 1) || _slots.Any(s => ReferenceEquals(s.Control, control) || s.Field.Name == field.Name))
            throw new InvalidOperationException("The control or member already has an editor binding.");
    }

    private void Register(Control control, IEntityMember<T> field, Func<object?> read, Action<object?> write,
        Action<bool> state, Action<EventHandler> subscribe, Action<EventHandler> unsubscribe,
        Action restore, bool readOnly, bool allowKey)
    {
        var slot = new Slot(control, field, read, write, state, unsubscribe, restore, readOnly, allowKey);
        slot.Handler = (_, _) =>
        {
            if (_refreshing || _disposed || !ReferenceEquals(_bound, _vm.ModelItem) || !Writable(slot)) return;
            slot.Dirty = true;
            EditorPending?.Invoke(this, EventArgs.Empty);
        };
        _refreshing = true;
        try
        {
            ApplyPresentation(slot, resetValue: true);
            subscribe(slot.Handler);
            _slots.Add(slot);
        }
        catch { restore(); throw; }
        finally { _refreshing = false; }
    }

    private FieldPresentation Presentation(Slot slot)
    {
        if (_presentationPolicy is null) return FieldPresentation.Editable;
        try
        {
            if (_vm.IsDisposed || !_vm.CanAccess(_vm.IsReadOnlyQuery ? DataOperation.SqlRead : DataOperation.Read))
                return FieldPresentation.Hidden;
            var state = _presentationPolicy.GetPresentation(new(_vm.SessionContext, typeof(T), slot.Field.Name,
                _vm.AddNewState ? DataOperation.Insert : DataOperation.Update));
            return Enum.IsDefined(state) ? state : FieldPresentation.Hidden;
        }
        catch (Exception) { return FieldPresentation.Hidden; }
    }

    private bool Writable(Slot slot) => !slot.ReadOnly && !slot.RevokedPending &&
        Presentation(slot) == FieldPresentation.Editable && _vm.CanEditMember(slot.Field.Name, slot.AllowKey);

    private void ApplyPresentation(Slot slot, bool resetValue)
    {
        var access = Presentation(slot);
        if (_presentationPolicy is not null)
        {
            if (slot.Dirty && access != FieldPresentation.Editable) slot.RevokedPending = true;
            bool hidden = access == FieldPresentation.Hidden;
            if (hidden)
            {
                slot.Write(null);
                slot.Control.Visible = false;
            }
            else
            {
                if (resetValue || slot.Hidden || slot.RevokedPending)
                    slot.Write(_bound is null ? null : slot.Field.GetValue(_bound));
                if (slot.Hidden) slot.Control.Visible = slot.InitiallyVisible;
            }
            slot.Hidden = hidden;
        }
        else if (resetValue) slot.Write(_bound is null ? null : slot.Field.GetValue(_bound));
        slot.State(access == FieldPresentation.Editable && !slot.ReadOnly && !slot.RevokedPending &&
            _vm.CanEditMember(slot.Field.Name, slot.AllowKey));
    }
    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ViewModel<T>.ModelItem) && !ReferenceEquals(_bound, _vm.ModelItem))
            WriteControls();
    }
    private void CommandsChanged(object? sender, EventArgs args) => RefreshState();
    public void RefreshState()
    {
        if (_disposed || _refreshing) return;
        _refreshing = true;
        try { foreach (var slot in _slots) ApplyPresentation(slot, resetValue: false); }
        finally { _refreshing = false; }
    }

    /// <summary>Discard unflushed values and present the current VM buffer.</summary>
    public void WriteControls()
    {
        EnsureActive();
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            _bound = _vm.ModelItem;
            foreach (var slot in _slots)
            {
                slot.Dirty = slot.RevokedPending = false;
                ApplyPresentation(slot, resetValue: true);
            }
        }
        finally { _refreshing = false; }
    }

    /// <summary>Convert every changed editor first; publish one detached candidate only if
    /// all conversions succeed and target identity and field permissions still match.</summary>
    public void Flush()
    {
        EnsureActive();
        if (!HasPendingEditor) return;
        if (_refreshing || _bound is null || !ReferenceEquals(_bound, _vm.ModelItem))
            throw new InvalidOperationException("The edit buffer is stale.");
        var updates = _slots.Where(s => s.Dirty).Select(slot =>
        {
            if (!Writable(slot)) throw new PasseroAuthorizationException();
            var value = _validation.ReadConverted(slot.Field.Name, () =>
            {
                var raw = slot.Read();
                var type = Nullable.GetUnderlyingType(slot.Field.ValueType) ?? slot.Field.ValueType;
                if (raw is null ? slot.Field.ValueType.IsValueType && Nullable.GetUnderlyingType(slot.Field.ValueType) is null
                    : !type.IsInstanceOfType(raw)) throw new FormatException("Invalid value.");
                return raw;
            });
            return (Slot: slot, Value: value is byte[] bytes ? bytes.ToArray() : value);
        }).ToArray();
        _validation.EnsureNoConversionErrors();
        var expected = _bound;
        _vm.EditCurrent(expected, target =>
        {
            foreach (var (slot, value) in updates)
            {
                if (!Writable(slot)) throw new PasseroAuthorizationException();
                slot.Field.SetValue(target, value);
            }
        });
        if (_vm.LastOutcome != OperationOutcome.Succeeded)
            throw new InvalidOperationException("The editor transition was not accepted.");
    }

    private static bool IsTextType(Type type) => type.IsEnum || type == typeof(string) ||
        type == typeof(Guid) || type == typeof(DateOnly) || type == typeof(TimeOnly) ||
        type == typeof(DateTimeOffset) || type == typeof(TimeSpan) ||
        Type.GetTypeCode(type) is TypeCode.Boolean or TypeCode.Char or TypeCode.SByte or TypeCode.Byte or
        TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
        TypeCode.Single or TypeCode.Double or TypeCode.Decimal or TypeCode.DateTime;

    private object? ParseText(string text, IEntityMember<T> field)
    {
        var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
        if (type == typeof(string)) return text;
        if (string.IsNullOrWhiteSpace(text))
        {
            if (Nullable.GetUnderlyingType(field.ValueType) is not null) return null;
            throw new FormatException("A value is required.");
        }
        if (type.IsEnum)
        {
            if (!Enum.TryParse(type, text, true, out var value)) throw new FormatException("Invalid enum value.");
            return value;
        }
        if (type == typeof(Guid)) return Guid.Parse(text);
        if (type == typeof(DateOnly)) return DateOnly.Parse(text, _culture);
        if (type == typeof(TimeOnly)) return TimeOnly.Parse(text, _culture);
        if (type == typeof(DateTimeOffset)) return DateTimeOffset.Parse(text, _culture);
        if (type == typeof(TimeSpan)) return TimeSpan.Parse(text, _culture);
        return Convert.ChangeType(text, type, _culture);
    }

    private string FormatText(object? value) => value is IFormattable formattable
        ? formattable.ToString(null, _culture) : value?.ToString() ?? "";

    private void EnsureActive()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_vm.IsDisposed, _vm);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vm.PropertyChanged -= ModelChanged;
        _vm.CommandsChanged -= CommandsChanged;
        foreach (var slot in _slots) slot.Unsubscribe(slot.Handler);
        _source?.Dispose();
        foreach (var slot in _slots)
        {
            if (_presentationPolicy is not null)
            {
                slot.Write(null);
                if (slot.Hidden) slot.Control.Visible = slot.InitiallyVisible;
            }
            slot.Restore();
        }
        _slots.Clear();
        EditorPending = null;
        _bound = null;
    }

    private sealed class Slot(Control control, IEntityMember<T> field, Func<object?> read,
        Action<object?> write, Action<bool> state, Action<EventHandler> unsubscribe,
        Action restore, bool readOnly, bool allowKey)
    {
        public Control Control { get; } = control;
        public IEntityMember<T> Field { get; } = field;
        public Func<object?> Read { get; } = read;
        public Action<object?> Write { get; } = write;
        public Action<bool> State { get; } = state;
        public Action<EventHandler> Unsubscribe { get; } = unsubscribe;
        public Action Restore { get; } = restore;
        public bool ReadOnly { get; } = readOnly;
        public bool AllowKey { get; } = allowKey;
        public bool Dirty { get; set; }
        public bool RevokedPending { get; set; }
        public bool Hidden { get; set; }
        public bool InitiallyVisible { get; } = control.Visible;
        public EventHandler Handler { get; set; } = null!;
    }
}
