using System.ComponentModel;
#if WISEJ
namespace Passero.Framework.NT.Wisej;
#else
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Explicit, typed control bindings for forms that do not use a BindingSource.
/// No reflection or control discovery. All calls belong to the owning UI context.</summary>
public sealed class DirectBindingAdapter<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly List<ISlot> _slots = [];
    private bool _disposed;
    private bool _writing;
    private T? _bound;

    public DirectBindingAdapter(ViewModel<T> vm)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        _bound = vm.ModelItem;
        _vm.PropertyChanged += Changed;
    }

    public void Bind<TValue>(Func<T, TValue> getModel, Action<TValue> setControl,
        Func<TValue>? getControl = null, Action<T, TValue>? setModel = null, TValue emptyValue = default!)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(getModel);
        ArgumentNullException.ThrowIfNull(setControl);
        if ((getControl is null) != (setModel is null))
            throw new ArgumentException("Supply both write-back delegates or neither.");
        var slot = new Slot<TValue>(getModel, setControl, getControl, setModel, emptyValue);
        _writing = true;
        try { slot.Write(_vm.ModelItem); _slots.Add(slot); }
        finally { _writing = false; }
    }

    /// <summary>Bind a writable typed slot with F15 conversion presentation.
    /// The same staged read semantics apply: no assignments occur if any read fails.</summary>
    public void BindValidated<TValue>(ValidationAdapter<T> validation, string member,
        Func<T, TValue> getModel, Action<TValue> setControl, Func<TValue> getControl,
        Action<T, TValue> setModel, TValue emptyValue = default!, string errorMessage = "Invalid value.")
    {
        ArgumentNullException.ThrowIfNull(validation);
        validation.CheckOwner(_vm);
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        ArgumentNullException.ThrowIfNull(getControl);
        ArgumentNullException.ThrowIfNull(setModel);
        Bind(getModel, setControl, () => validation.ReadConverted(member, getControl, errorMessage), setModel, emptyValue);
    }

    /// <summary>Copy the current buffer to controls, clearing them to their configured empty values.</summary>
    public void WriteControls()
    {
        EnsureActive();
        if (_writing) return;
        _writing = true;
        try
        {
            var item = _vm.ModelItem;
            foreach (var slot in _slots) slot.Write(item);
            _bound = item;
        }
        finally { _writing = false; }
    }

    /// <summary>Read all editable controls before assigning any values, then notify the ViewModel.</summary>
    public void ReadControls()
    {
        EnsureActive();
        if (_writing) return;
        if (_vm.IsBusy || _vm.IsReadOnlyQuery || !_vm.HasCurrent || _vm.RequiresReconciliation)
            throw new InvalidOperationException("There is no writable idle edit buffer.");
        var item = _vm.ModelItem!;
        var updates = _slots.Select(slot => slot.Read(item)).ToArray();
        foreach (var update in updates) update?.Invoke();
        _vm.NotifyEdited();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel<T>.ModelItem) && !ReferenceEquals(_bound, _vm.ModelItem)) WriteControls();
    }

    private void EnsureActive()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_vm.IsDisposed, _vm);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vm.PropertyChanged -= Changed;
        _slots.Clear();
        _bound = null;
    }

    private interface ISlot
    {
        void Write(T? item);
        Action? Read(T item);
    }

    private sealed class Slot<TValue>(Func<T, TValue> getModel, Action<TValue> setControl,
        Func<TValue>? getControl, Action<T, TValue>? setModel, TValue emptyValue) : ISlot
    {
        public void Write(T? item) => setControl(item is null ? emptyValue : getModel(item));
        public Action? Read(T item)
        {
            if (getControl is null || setModel is null) return null;
            TValue value = getControl();
            return () => setModel(item, value);
        }
    }
}
