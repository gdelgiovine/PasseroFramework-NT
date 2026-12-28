using System.ComponentModel;

#if WISEJ
namespace Passero.Framework.NT.Wisej;
#else
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Presentation bridge for current-buffer validation and unassigned editor conversion
/// errors. The host supplies error display callbacks (for example an ErrorProvider or label).
/// All operations belong to the VM's owning UI context. No validation rules are duplicated.</summary>
public sealed class ValidationAdapter<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly Dictionary<string, string> _conversion = new(StringComparer.Ordinal);
    private readonly List<(string? Member, bool ModelOnly, Action<string> Display)> _displays = [];
    private T? _bound;
    private bool _disposed, _publishing;
    public event EventHandler? Changed;
    public Exception? LastObserverError { get; private set; }
    public bool HasConversionErrors => _conversion.Count != 0;
    public bool HasErrors => _vm.HasErrors || HasConversionErrors;

    public ValidationAdapter(ViewModel<T> vm)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        _bound = vm.ModelItem;
        vm.ErrorsChanged += ErrorsChanged;
        vm.PropertyChanged += ModelChanged;
    }

    internal void CheckOwner(ViewModel<T> vm)
    {
        EnsureActive();
        if (!ReferenceEquals(_vm, vm)) throw new ArgumentException("Validation belongs to a different ViewModel.", nameof(vm));
    }

    public IReadOnlyList<string> GetMemberErrors(string member)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        var errors = _vm.GetErrors(member).Cast<string>();
        return (_conversion.TryGetValue(member, out var error) ? errors.Append(error) : errors).Distinct().ToArray();
    }

    public IReadOnlyList<string> GetModelErrors() => _vm.GetModelErrors();
    public IReadOnlyList<string> GetAllErrors() => _vm.GetErrors(null).Cast<string>()
        .Concat(_conversion.Values).Distinct().ToArray();

    /// <summary>Register one display slot per control; multiple controls may share a CLR member.</summary>
    public void BindMember(string member, Action<string> display)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        Register(member, false, display);
    }

    public void BindModel(Action<string> display) => Register(null, true, display);
    public void BindSummary(Action<string> display) => Register(null, false, display);

    private void Register(string? member, bool modelOnly, Action<string> display)
    {
        EnsureMutable();
        ArgumentNullException.ThrowIfNull(display);
        _displays.Add((member, modelOnly, display));
        Refresh();
    }

    /// <summary>Report an editor error without modifying the model. Pass null to clear that member.
    /// Use a safe, localized message, not raw input or an exception dump.</summary>
    public void SetConversionError(string member, string? message)
    {
        EnsureMutable();
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        SyncBuffer();
        if (string.IsNullOrWhiteSpace(message))
        {
            if (_conversion.Remove(member)) Refresh();
            return;
        }
        if (!_vm.HasCurrent || _vm.IsReadOnlyQuery || _vm.IsBusy || _vm.RequiresReconciliation)
            throw new InvalidOperationException("There is no writable idle edit buffer.");
        if (_conversion.TryGetValue(member, out var old) && old == message) return;
        _conversion[member] = message;
        Refresh();
    }

    /// <summary>Use inside F09 typed read delegates: failed conversions are not assigned;
    /// successful retries clear only the corresponding conversion error.</summary>
    public TValue ReadConverted<TValue>(string member, Func<TValue> read, string message = "Invalid value.")
    {
        EnsureMutable();
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(read);
        TValue value;
        try { value = read(); }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            SetConversionError(member, message);
            throw new FormatException(message);
        }
        SetConversionError(member, null);
        return value;
    }

    public void EnsureNoConversionErrors()
    {
        EnsureActive();
        if (HasConversionErrors) throw new FormatException("Correct the invalid editor values before continuing.");
    }

    public void ClearConversionErrors()
    {
        EnsureMutable();
        if (_conversion.Count == 0) return;
        _conversion.Clear();
        Refresh();
    }

    private void SyncBuffer()
    {
        if (ReferenceEquals(_bound, _vm.ModelItem)) return;
        _bound = _vm.ModelItem;
        _conversion.Clear();
    }

    private void ErrorsChanged(object? sender, DataErrorsChangedEventArgs args) => Refresh();
    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ViewModel<T>.ModelItem) && !ReferenceEquals(_bound, _vm.ModelItem))
            Refresh();
    }

    public void Refresh()
    {
        if (_disposed || _publishing) return;
        SyncBuffer();
        _publishing = true;
        try
        {
            foreach (var (member, modelOnly, display) in _displays)
            {
                var errors = member is not null ? GetMemberErrors(member) : modelOnly ? GetModelErrors() : GetAllErrors();
                Observe(() => display(string.Join(Environment.NewLine, errors)));
            }
            if (Changed is { } handlers)
                foreach (EventHandler handler in handlers.GetInvocationList()) Observe(() => handler(this, EventArgs.Empty));
        }
        finally { _publishing = false; }
    }

    private void Observe(Action action)
    {
        try { action(); }
        catch (Exception ex) { LastObserverError = ex; }
    }

    private void EnsureActive()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_vm.IsDisposed, _vm);
    }

    private void EnsureMutable()
    {
        EnsureActive();
        if (_publishing) throw new InvalidOperationException("Do not change validation during presentation callbacks.");
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_publishing) throw new InvalidOperationException("Do not dispose during presentation callbacks.");
        _disposed = true;
        _vm.ErrorsChanged -= ErrorsChanged;
        _vm.PropertyChanged -= ModelChanged;
        Changed = null;
        _bound = null;
        _conversion.Clear();
        foreach (var (_, _, display) in _displays) Observe(() => display(""));
        _displays.Clear();
    }
}
