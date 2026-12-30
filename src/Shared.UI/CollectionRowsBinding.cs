using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Bind the grid to the live working rows of an explicitly enabled
/// collection editor. Grid edits are staged; use the navigator/VM for
/// structural changes and commit. Source and VM remain caller-owned.</summary>
public sealed class CollectionRowsBinding<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly BindingSource _source;
    private OwnedBindingList<T>? _list;
    private bool _refreshing, _disposed;
    public long Revision { get; private set; }

    public CollectionRowsBinding(ViewModel<T> vm, BindingSource source)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        if (!vm.IsCollectionEditing) throw new InvalidOperationException("Begin collection editing before binding working rows.");
        Refresh();
        _vm.CollectionRowsChanged += Changed;
    }

    private void Changed(object? sender, EventArgs e) => Refresh();

    public void Refresh()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_vm.IsDisposed, _vm);
        _refreshing = true;
        try
        {
            var next = new OwnedBindingList<T>(_vm.IsCollectionEditing ? _vm.ModelItems.ToList() : [],
                editable: _vm.IsCollectionEditing);
            var old = _list;
            _source.DataSource = next;
            _list = next;
            next.ListChanged += ItemChanged;
            if (old is not null) { old.ListChanged -= ItemChanged; old.Release(); }
            _source.ResetBindings(false);
            Revision = _vm.RowsRevision;
        }
        finally { _refreshing = false; }
    }

    private void ItemChanged(object? sender, ListChangedEventArgs e)
    {
        if (!_disposed && !_refreshing && !_vm.IsDisposed && !_vm.IsBusy && _vm.IsCollectionEditing &&
            ReferenceEquals(sender, _list) && e.ListChangedType == ListChangedType.ItemChanged)
            _vm.NotifyCollectionEdited();
    }

    /// <summary>Call after the grid has ended and validated its cell edit. Plain POCOs
    /// need this explicit notification; it never writes to the database.</summary>
    public void EndEdit()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_vm.IsCollectionEditing || _vm.IsBusy || _vm.IsDisposed)
            throw new InvalidOperationException("The collection editor is unavailable.");
        _source.EndEdit();
        _vm.NotifyCollectionEdited();
    }

    /// <summary>Select in working-list order after validating/flushing UI input.</summary>
    public void SelectPosition(int position, long revision)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_vm.IsCollectionEditing || revision != Revision || revision != _vm.RowsRevision)
            throw new InvalidOperationException("The working rows have changed.");
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, _vm.Count);
        if (_vm.Position != position) _vm.MoveAt(position);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vm.CollectionRowsChanged -= Changed;
        if (_list is not null)
        {
            _list.ListChanged -= ItemChanged;
            if (ReferenceEquals(_source.DataSource, _list)) _source.DataSource = null;
            _list.Release();
            _list = null;
        }
    }
}
