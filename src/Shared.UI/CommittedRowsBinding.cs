using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Separate grid/list source containing detached committed rows, not edit buffers.
/// Configure the visual grid as read-only and use the ViewModel for editing and selection.</summary>
public sealed class CommittedRowsBinding<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly BindingSource _source;
    private OwnedBindingList<T>? _list;
    private bool _disposed;
    public long Revision { get; private set; }

    public CommittedRowsBinding(ViewModel<T> vm, BindingSource source)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        Refresh();
        _vm.RowsChanged += RowsChanged;
    }

    /// <summary>Rebind from committed snapshots, including recovery after a failed UI notification.</summary>
    public void Refresh()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_vm.IsDisposed, _vm);
        var snapshots = new List<T>(_vm.CommittedCount);
        for (int i = 0; i < _vm.CommittedCount; i++) snapshots.Add(_vm.GetCommittedModelItem(i));
        var next = new OwnedBindingList<T>(snapshots, editable: false);
        var old = _list;
        _source.DataSource = next;
        _list = next;
        old?.Release();
        _source.ResetBindings(false);
        Revision = _vm.RowsRevision;
    }

    private void RowsChanged(object? sender, RowsChangedEventArgs e)
    {
        if (_disposed) return;
        var list = _list!;
        if (e.Revision != unchecked(Revision + 1) || e.Kind == RowsChangeKind.Reset ||
            e.Positions.Count == 0 || !ReferenceEquals(_source.DataSource, list))
        {
            Refresh();
            return;
        }
        // Only clone affected positions; navigation and local edits emit no row deltas.
        if (e.Kind == RowsChangeKind.Insert && list.Count + 1 == e.Count && e.Positions.Count == 1)
        {
            int index = e.Positions[0];
            list.InsertRow(index, _vm.GetCommittedModelItem(index));
        }
        else if (e.Kind == RowsChangeKind.Remove && list.Count - 1 == e.Count && e.Positions.Count == 1)
            list.RemoveRow(e.Positions[0]);
        else if (e.Kind == RowsChangeKind.Replace && list.Count == e.Count)
        {
            // Batch notifications are published only after the entire persistence operation commits.
            var replacements = new (int Index, T Row)[e.Positions.Count];
            for (int i = 0; i < replacements.Length; i++)
            {
                int position = e.Positions[i];
                replacements[i] = (position, _vm.GetCommittedModelItem(position));
            }
            list.ReplaceRows(replacements);
        }
        else { Refresh(); return; }
        Revision = e.Revision;
    }

    /// <summary>Select a position in the unsorted ViewModel order. Flush editor bindings first.
    /// A stale grid revision is rejected, rather than selecting a different record.</summary>
    public void SelectPosition(int position, long revision)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_vm.IsCollectionEditing) throw new InvalidOperationException("Use the collection rows binding for selection in collection editing mode.");
        if (revision != Revision || Revision != _vm.RowsRevision)
            throw new InvalidOperationException("The committed rows have changed.");
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, _vm.CommittedCount);
        if (position != _vm.Position) _vm.MoveAt(position);
    }

    /// <summary>Resolve the actual bound record, not a visual grid/repeater index.
    /// Reject replaced rows, detached sources and stale revisions, including after a sort/filter.</summary>
    public bool TryResolvePosition(object? displayedRow, long revision, out int position)
    {
        position = -1;
        if (_disposed || _vm.IsDisposed || !(!_vm.IsCollectionEditing) || _list is null ||
            displayedRow is not T || revision != Revision || revision != _vm.RowsRevision ||
            !ReferenceEquals(_source.DataSource, _list)) return false;
        for (int i = 0; i < _list.Count; i++)
            if (ReferenceEquals(_list[i], displayedRow))
            {
                position = i;
                return true;
            }
        return false;
    }

    /// <summary>Dispatch through the active navigator so editor and permission guards remain in force.</summary>
    public Task<NavigatorResult> SelectRowAsync(DataNavigator navigator, DataNavigatorViewModel entry,
        object? displayedRow, long revision, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(entry);
        return ReferenceEquals(entry.ViewModel, _vm) && TryResolvePosition(displayedRow, revision, out int position)
            ? navigator.SelectPositionAsync(entry, position, revision, ct)
            : Task.FromResult(new NavigatorResult(NavigationAction.SelectPosition, NavigatorDisposition.Unavailable, OperationOutcome.None));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vm.RowsChanged -= RowsChanged;
        if (_list is not null)
        {
            if (ReferenceEquals(_source.DataSource, _list)) _source.DataSource = null;
            _list.Release();
            _list = null;
        }
    }
}

