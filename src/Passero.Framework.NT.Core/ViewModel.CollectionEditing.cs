using System.ComponentModel.DataAnnotations;

namespace Passero.Framework.NT;

/// <summary>Validation failures for one changed working row, by working-list position.</summary>
public sealed record CollectionRowError(int Position, IReadOnlyList<ValidationResult> Errors);

public enum CollectionRowState { Unchanged, Modified, Added }

public sealed class CollectionValidationException(IReadOnlyList<CollectionRowError> errors)
    : InvalidOperationException("One or more collection rows are invalid.")
{
    public IReadOnlyList<CollectionRowError> Errors { get; } = errors;
}

public partial class ViewModel<T> where T : class, new()
{
    // Original positions are stable for the lifetime of the working list. Never
    // use a mutable business key or the current grid index as original identity.
    private sealed record WorkingRow(int? OriginalPosition, T Item);
    private List<WorkingRow>? _collection;

    public bool IsCollectionEditing => _collection is not null;
    /// <summary>Working-list structure/buffer replacement, distinct from committed RowsChanged.</summary>
    public event EventHandler? CollectionRowsChanged;
    // Internal scope guards inspect exactly the frozen changes that will be written.
    internal event Action<IReadOnlyList<Change<T>>>? ValidatingCollectionChanges;

    public CollectionRowState GetCollectionRowState(int position)
    {
        RequireCollection(_collection);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, _collection!.Count);
        var row = _collection[position];
        return row.OriginalPosition is not int original ? CollectionRowState.Added :
            _map.Equal(_items[original], row.Item) ? CollectionRowState.Unchanged : CollectionRowState.Modified;
    }

    /// <summary>Original of a working position, even after other positions were removed.</summary>
    public T? GetCollectionRowShadow(int position)
    {
        RequireCollection(_collection);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, _collection!.Count);
        return _collection[position].OriginalPosition is int original ? _map.Clone(_items[original]) : null;
    }

    /// <summary>Positions in ModelItemsShadow that are staged for deletion.</summary>
    public IReadOnlyList<int> GetDeletedCollectionPositions()
    {
        RequireCollection(_collection);
        var retained = _collection!.Where(row => row.OriginalPosition.HasValue)
            .Select(row => row.OriginalPosition!.Value).ToHashSet();
        return Enumerable.Range(0, _items.Count).Where(i => !retained.Contains(i)).ToArray();
    }

    private static void RequireCollection(List<WorkingRow>? rows)
    {
        if (rows is null) throw new InvalidOperationException("Begin collection editing first.");
    }

    private List<WorkingRow> BuildCollection(IReadOnlyList<T> originals)
    {
        var rows = new List<WorkingRow>(originals.Count);
        for (int i = 0; i < originals.Count; i++) rows.Add(new(i, _map.Clone(originals[i])));
        return rows;
    }

    private bool CollectionIsDirty()
    {
        var rows = _collection!;
        if (rows.Count != _items.Count) return true;
        foreach (var row in rows)
            if (row.OriginalPosition is not int original || !_map.Equal(_items[original], row.Item))
                return true;
        return false;
    }

    private bool CollectionWritesAllowed()
    {
        var rows = _collection!;
        int existing = 0;
        foreach (var row in rows)
        {
            if (row.OriginalPosition is not int original)
            {
                if (!CanAccess(DataOperation.Insert)) return false;
            }
            else
            {
                existing++;
                if (!_map.Equal(_items[original], row.Item) && !CanAccess(DataOperation.Update)) return false;
            }
        }
        return existing == _items.Count || CanAccess(DataOperation.Delete);
    }

    private bool CanExecuteCollection(ViewModelCommand command)
    {
        if (RequiresReconciliation) return false;
        return command switch
        {
            ViewModelCommand.First or ViewModelCommand.Previous => Position > 0,
            ViewModelCommand.Last or ViewModelCommand.Next => Position >= 0 && Position < Count - 1,
            ViewModelCommand.AddNew => CanAccess(DataOperation.Insert),
            ViewModelCommand.Edit => HasCurrent && CanAccess(AddNewState ? DataOperation.Insert : DataOperation.Update),
            ViewModelCommand.Save => IsDirty && CollectionWritesAllowed(),
            ViewModelCommand.Delete => HasCurrent && (AddNewState || CanAccess(DataOperation.Delete)),
            ViewModelCommand.Undo => IsDirty || _editing,
            ViewModelCommand.Reload => !IsDirty && CanAccess(DataOperation.Read),
            _ => false
        };
    }

    /// <summary>Opt in on a clean mapped editor. ModelItems then exposes live working
    /// row references; ModelItemsShadow remains detached committed snapshots.</summary>
    public void BeginCollectionEdit()
    {
        CheckClean();
        CheckWritable();
        if (IsCollectionEditing) { NoOp(); return; }
        if (Repository is not ICollectionChangeRepository<T>)
            throw new NotSupportedException("Repository must support atomic mixed collection changes.");
        RunLocal(ViewModelTransition.BeginCollection, () =>
        {
            _collection = BuildCollection(_items);
            SelectCollectionPosition(_index);
            Notify(nameof(IsCollectionEditing));
            PublishRows(RowsChangeKind.Reset);
        });
    }

    /// <summary>Return to single-record mode, only after saving or undoing collection edits.</summary>
    public void EndCollectionEdit()
    {
        CheckClean();
        CheckWritable();
        if (_collection is null) { NoOp(); return; }
        RunLocal(ViewModelTransition.EndCollection, () =>
        {
            var position = _index;
            var shadow = position < 0 ? null : _items[position];
            var current = shadow is null ? null : _map.Clone(shadow);
            NotifyChanging(nameof(ModelItem));
            _collection = null;
            _current = current;
            _shadow = shadow;
            _isNew = _editing = false;
            SetErrors([]);
            StateChanged();
            Notify(nameof(IsCollectionEditing));
            PublishRows(RowsChangeKind.Reset);
            Publish(CollectionRowsChanged, h => h(this, EventArgs.Empty));
        });
    }

    private void SelectCollectionPosition(int position)
    {
        var row = position < 0 ? null : _collection![position];
        NotifyChanging(nameof(ModelItem));
        _index = position;
        _current = row?.Item;
        _shadow = row?.OriginalPosition is int original ? _items[original] : null;
        _isNew = row is not null && row.OriginalPosition is null;
        _editing = false;
        SetErrors([]);
        StateChanged();
    }

    private void PublishCollectionRows()
    {
        RowsRevision = unchecked(RowsRevision + 1);
        Publish(CollectionRowsChanged, h => h(this, EventArgs.Empty));
    }

    private void AddCollectionRow()
    {
        CheckIdle();
        CheckWritable();
        if (!CanAccess(DataOperation.Insert)) throw new PasseroAuthorizationException();
        RunLocal(ViewModelTransition.AddNew, () =>
        {
            var item = new T();
            InitializingNewItem?.Invoke(item);
            _collection!.Add(new(null, item));
            SelectCollectionPosition(_collection.Count - 1);
            PublishCollectionRows();
        });
    }

    private void DeleteCollectionRow()
    {
        CheckIdle();
        CheckWritable();
        if (!HasCurrent) { NoOp(); return; }
        if (!AddNewState && !CanAccess(DataOperation.Delete)) throw new PasseroAuthorizationException();
        RunLocal(ViewModelTransition.Delete, () =>
        {
            _collection!.RemoveAt(_index);
            SelectCollectionPosition(Math.Min(_index, _collection.Count - 1));
            PublishCollectionRows();
        });
    }

    /// <summary>Notify after user edits, including plain POCO or in-place mutable-value edits.
    /// Validation of all changed rows is performed by GetCollectionValidationErrors and Save.</summary>
    public void NotifyCollectionEdited()
    {
        if (_publishing) return;
        CheckIdle();
        RequireCollection(_collection);
        ValidateCurrent(notifyCommands: false);
        EditStateChanged();
    }

    /// <summary>Validate all inserted or changed live rows, without writing or changing selection.</summary>
    public IReadOnlyList<CollectionRowError> GetCollectionValidationErrors()
    {
        RequireCollection(_collection);
        var errors = new List<CollectionRowError>();
        for (int i = 0; i < _collection!.Count; i++)
        {
            var row = _collection[i];
            if (row.OriginalPosition is int original && _map.Equal(_items[original], row.Item)) continue;
            var rowErrors = _map.ValidateModel(row.Item);
            if (rowErrors.Count != 0) errors.Add(new(i, rowErrors));
        }
        return errors.AsReadOnly();
    }

    /// <summary>Restore one working row from its original, or discard a new row.</summary>
    public void UndoCollectionRow(int position)
    {
        CheckIdle();
        CheckWritable();
        RequireCollection(_collection);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, _collection!.Count);
        RunLocal(ViewModelTransition.Undo, () =>
        {
            var row = _collection[position];
            var selected = _index;
            if (row.OriginalPosition is int original)
                _collection[position] = row with { Item = _map.Clone(_items[original]) };
            else
            {
                _collection.RemoveAt(position);
                if (position < selected) selected--;
                else if (position == selected) selected = Math.Min(position, _collection.Count - 1);
            }
            SelectCollectionPosition(selected);
            PublishCollectionRows();
        }, position);
    }

    /// <summary>Restore a staged deletion by its position in ModelItemsShadow (not working position).</summary>
    public void RestoreCollectionRow(int originalPosition)
    {
        CheckIdle();
        CheckWritable();
        RequireCollection(_collection);
        ArgumentOutOfRangeException.ThrowIfNegative(originalPosition);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(originalPosition, _items.Count);
        if (_collection!.Any(row => row.OriginalPosition == originalPosition)) { NoOp(); return; }
        RunLocal(ViewModelTransition.RestoreCollectionRow, () =>
        {
            var collection = _collection ?? throw new InvalidOperationException("Begin collection editing first.");
            var index = collection.FindIndex(row => row.OriginalPosition is not int original || original > originalPosition);
            if (index < 0) index = collection.Count;
            collection.Insert(index, new(originalPosition, _map.Clone(_items[originalPosition])));
            SelectCollectionPosition(index);
            PublishCollectionRows();
        });
    }

    /// <summary>Discard all collection changes, including staged inserts and deletes, without I/O.</summary>
    public void UndoCollectionChanges()
    {
        CheckIdle();
        CheckWritable();
        RequireCollection(_collection);
        RunLocal(ViewModelTransition.Undo, () =>
        {
            var original = _index >= 0 ? _collection![_index].OriginalPosition : null;
            _collection = BuildCollection(_items);
            SelectCollectionPosition(original ?? (_collection.Count == 0 ? -1 : Math.Clamp(_index, 0, _collection.Count - 1)));
            PublishCollectionRows();
        });
    }

    /// <summary>Atomically persist all staged deletes, changed-column updates and inserts.
    /// Results are published only after the single repository transaction commits.</summary>
    public async Task<int> SaveCollectionAsync(CancellationToken ct = default)
    {
        CheckIdle();
        CheckWritable();
        RequireCollection(_collection);
        ct.ThrowIfCancellationRequested();
        var rows = _collection!;
        // Freeze the complete change set before asynchronous callbacks. No
        // working or committed object is handed to the repository.
        var retained = new bool[_items.Count];
        foreach (var row in rows)
            if (row.OriginalPosition is int original) retained[original] = true;
        var changes = new List<Change<T>>();
        for (int i = 0; i < retained.Length; i++)
            if (!retained[i]) changes.Add(new(ChangeKind.Delete, _map.Clone(_items[i]), _map.Clone(_items[i])));
        var resultIndices = new int[rows.Count];
        Array.Fill(resultIndices, -1);
        var errors = new List<CollectionRowError>();
        // Deletes first, then updates, then inserts. DB constraints determine
        // whether key changes (including swaps) are possible in that order.
        foreach (bool inserting in new[] { false, true })
        {
            for (int i = 0; i < rows.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var row = rows[i];
                if (inserting != (row.OriginalPosition is null)) continue;
                var original = row.OriginalPosition is int j ? _items[j] : null;
                if (original is not null && _map.Equal(original, row.Item)) continue;
                var item = _map.Clone(row.Item);
                var validation = _map.ValidateModel(item);
                if (validation.Count > 0) errors.Add(new(i, validation));
                resultIndices[i] = changes.Count;
                changes.Add(new(inserting ? ChangeKind.Insert : ChangeKind.Update, item,
                    original is null ? null : _map.Clone(original))
                    { UpdateMode = inserting ? UpdateMode.AllWritable : UpdateMode.ChangedColumns });
            }
        }
        if (changes.Count == 0) { NoOp(); return 0; }
        var originalPositions = rows.Select(row => row.OriginalPosition).ToArray();
        var selected = _index;
        var succeeded = await RunAsync(ViewModelOperation.SaveCollection, ct, async token =>
        {
            if (errors.Count != 0) throw new CollectionValidationException(errors.AsReadOnly());
            ValidatingCollectionChanges?.Invoke(changes.AsReadOnly());
            foreach (var change in changes)
            {
                var operation = change.Kind switch
                {
                    ChangeKind.Insert => DataOperation.Insert,
                    ChangeKind.Update => DataOperation.Update,
                    _ => DataOperation.Delete
                };
                if (!CanAccess(operation)) throw new PasseroAuthorizationException();
            }
            var persisted = await ApplyWithNativeResultAsync(changes, token);
            PublishCommitted(() =>
            {
                if (persisted.Count != changes.Count)
                    throw new InvalidOperationException("Repository returned an unexpected number of committed rows.");
                var next = new List<T>(resultIndices.Length);
                for (int i = 0; i < resultIndices.Length; i++)
                    next.Add(resultIndices[i] >= 0 ? _map.Clone(persisted[resultIndices[i]]) : _items[originalPositions[i]!.Value]);
                // Stage all clones before changing observable state; late cancellation
                // cannot undo a known commit.
                var working = BuildCollection(next);
                _items = next;
                _collection = working;
                SelectCollectionPosition(selected);
                PublishRows(RowsChangeKind.Reset);
            });
        }, changes.Count);
        return succeeded ? changes.Count : 0;
    }
}
