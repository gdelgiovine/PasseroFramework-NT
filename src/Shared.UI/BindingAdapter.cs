using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Connects a dedicated BindingSource to the detached ViewModel edit buffer.
/// Use on the ViewModel's owning UI context; the source and VM remain caller-owned.</summary>
public sealed class BindingAdapter<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly BindingSource _source;
    private OwnedBindingList<T>? _list;
    private T? _bound;
    private bool _refreshing;
    private bool _disposed;

    public BindingAdapter(ViewModel<T> vm, BindingSource source)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        Refresh();
        _vm.PropertyChanged += Changed;
    }

    /// <summary>Flush platform bindings and notify the VM, including plain POCOs.</summary>
    public void EndEdit()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_vm.IsDisposed, _vm);
        if (_vm.IsBusy) throw new InvalidOperationException("The ViewModel is busy.");
        if (_vm.IsReadOnlyQuery || !_vm.HasCurrent) return;
        _source.EndEdit();
        _vm.NotifyEdited();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel<T>.ModelItem)) Refresh();
    }

    private void ItemChanged(object? sender, ListChangedEventArgs e)
    {
        if (!_disposed && !_refreshing && !_vm.IsBusy && !_vm.IsDisposed && !_vm.IsReadOnlyQuery &&
            ReferenceEquals(sender, _list) && e.ListChangedType == ListChangedType.ItemChanged)
            _vm.NotifyEdited();
    }

    private void Refresh()
    {
        if (_disposed || (_list is not null && ReferenceEquals(_bound, _vm.ModelItem))) return;
        _refreshing = true;
        try
        {
            var old = _list;
            var bound = _vm.ModelItem;
            var next = new OwnedBindingList<T>(bound is null ? [] : [bound], editable: !_vm.IsReadOnlyQuery);
            // Replace the currency list; an AddNew must never reuse the previous record.
            _source.DataSource = next;
            _list = next;
            _bound = bound;
            next.ListChanged += ItemChanged;
            if (old is not null)
            {
                old.ListChanged -= ItemChanged;
                old.Release();
            }
            _source.ResetBindings(false);
        }
        finally { _refreshing = false; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vm.PropertyChanged -= Changed;
        if (_list is not null)
        {
            _list.ListChanged -= ItemChanged;
            if (ReferenceEquals(_source.DataSource, _list)) _source.DataSource = null;
            _list.Release();
            _list = null;
        }
        _bound = null;
    }
}

/// <summary>Binding list whose structure belongs to the adapter, never to the editor/grid.</summary>
internal sealed class OwnedBindingList<T> : BindingList<T>
{
    public OwnedBindingList(IList<T> items, bool editable) : base(items)
    {
        AllowNew = false;
        AllowRemove = false;
        AllowEdit = editable;
    }

    protected override void InsertItem(int index, T item) => throw new NotSupportedException("Use the ViewModel.");
    protected override void RemoveItem(int index) => throw new NotSupportedException("Use the ViewModel.");
    protected override void SetItem(int index, T item) => throw new NotSupportedException("Use the ViewModel.");
    protected override void ClearItems() => throw new NotSupportedException("Use the ViewModel.");

    internal void InsertRow(int index, T item) => base.InsertItem(index, item);
    internal void ReplaceRows(IReadOnlyList<(int Index, T Row)> replacements)
    {
        var events = RaiseListChangedEvents;
        RaiseListChangedEvents = false;
        try
        {
            foreach (var (index, row) in replacements) base.SetItem(index, row);
        }
        finally { RaiseListChangedEvents = events; }
        if (events)
            foreach (var (index, _) in replacements) OnListChanged(new(ListChangedType.ItemChanged, index));
    }
    internal void RemoveRow(int index)
    {
        // BindingList checks AllowRemove even for owner-initiated changes.
        var events = RaiseListChangedEvents;
        RaiseListChangedEvents = false;
        try { AllowRemove = true; base.RemoveItem(index); }
        finally { AllowRemove = false; RaiseListChangedEvents = events; }
        if (events) OnListChanged(new(ListChangedType.ItemDeleted, index));
    }
    internal void Release()
    {
        RaiseListChangedEvents = false;
        base.ClearItems(); // Unsubscribe INotifyPropertyChanged on all detached items.
    }
}
