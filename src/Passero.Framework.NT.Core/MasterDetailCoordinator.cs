namespace Passero.Framework.NT;

/// <summary>Portable, explicit master/detail coordination on the owning VM context.
/// The application awaits RefreshAsync after a parent selection. No implicit async event handler,
/// query, save or discard occurs. Borrowed ViewModels must outlive the coordinator.
/// While stale, detail transitions are vetoed; the presentation must hide/disable stale rows.
/// For deferred control edits pass a guard that reports whether the detail editor can be left.</summary>
public sealed class MasterDetailCoordinator<TMaster, TDetail> : IDisposable
    where TMaster : class, new() where TDetail : class, new()
{
    private readonly ViewModel<TMaster> _master;
    private readonly ViewModel<TDetail> _detail;
    private readonly Func<TMaster, QuerySpec> _query;
    private readonly Func<bool>? _canLeaveDetail;
    private readonly (IEntityMember<TMaster> Parent, IEntityMember<TDetail> Child)[] _keys;
    private TMaster? _loadedFor;
    private bool _refreshing, _disposed;

    public MasterDetailCoordinator(ViewModel<TMaster> master, ViewModel<TDetail> detail,
        Func<TMaster, QuerySpec> query, IReadOnlyList<ForeignKeyBinding>? foreignKeys = null, Func<bool>? canLeaveDetail = null)
    {
        _master = master ?? throw new ArgumentNullException(nameof(master));
        _detail = detail ?? throw new ArgumentNullException(nameof(detail));
        _query = query ?? throw new ArgumentNullException(nameof(query));
        if (master.IsCollectionEditing) throw new InvalidOperationException("The master must use single-record editing.");
        if (ReferenceEquals(master, detail)) throw new ArgumentException("Distinct editors are required.");
        ObjectDisposedException.ThrowIf(master.IsDisposed, master);
        ObjectDisposedException.ThrowIf(detail.IsDisposed, detail);
        if (master.SessionContext != detail.SessionContext)
            throw new ArgumentException("Editors must belong to the same session context.");
        _canLeaveDetail = canLeaveDetail;
        var parentMetadata = master.Runtime;
        var childMetadata = detail.Runtime;
        _keys = (foreignKeys ?? []).Select(binding =>
            (Parent: parentMetadata.Member(binding.ParentKey), Child: childMetadata.Member(binding.ChildMember))).ToArray();
        if (_keys.Length != 0 && (_keys.Length != parentMetadata.KeyMembers.Count ||
            _keys.Select(k => k.Parent.Name).Distinct().Count() != _keys.Length ||
            _keys.Select(k => k.Child.Name).Distinct().Count() != _keys.Length ||
            _keys.Any(k => !k.Parent.IsKey || k.Child.IsComputed || k.Child.IsIdentity || k.Child.IsConcurrencyToken ||
                (Nullable.GetUnderlyingType(k.Parent.ValueType) ?? k.Parent.ValueType) !=
                (Nullable.GetUnderlyingType(k.Child.ValueType) ?? k.Child.ValueType))))
            throw new ArgumentException("Supply compatible mappings for every master key.", nameof(foreignKeys));
        _detail.InitializingNewItem += InitializeDetail;
        _master.TransitionRequested += MasterTransition;
        _detail.TransitionRequested += DetailTransition;
        _detail.ValidatingCollectionChanges += ValidateCollectionScope;
    }

    public bool HasWritableKeyMapping => _keys.Length != 0;
    public bool IsRefreshing => _refreshing;
    public bool IsSynchronized => !_disposed && !_refreshing && _loadedFor is not null &&
        !_master.IsDisposed && !_detail.IsDisposed && !_master.IsBusy && !_master.IsDirty && !_master.RequiresReconciliation &&
        ReferenceEquals(_master.ModelItem, _loadedFor);

    public async Task<OperationOutcome> RefreshAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ObjectDisposedException.ThrowIf(_master.IsDisposed, _master);
        ObjectDisposedException.ThrowIf(_detail.IsDisposed, _detail);
        ct.ThrowIfCancellationRequested();
        if (_refreshing || _master.IsBusy || _master.IsDirty || _master.RequiresReconciliation || !CanLeaveDetail())
            throw new InvalidOperationException("Resolve master/detail changes before refreshing.");
        _refreshing = true;
        _loadedFor = null;
        try
        {
            var current = _master.ModelItem;
            if (current is null)
            {
                _detail.ClearLoadedRows();
                return _detail.LastOutcome;
            }
            // Never derive foreign keys from uncommitted edits.
            var committed = _master.ModelItemShadow ?? throw new InvalidOperationException("Master record is not committed.");
            var query = _query(committed) ?? throw new InvalidOperationException("Missing detail query.");
            if (_keys.Length == 0 && query.Criteria is null && (query.Filters is null || query.Filters.Count == 0))
                throw new InvalidOperationException("A scoped detail query is required.");
            // Mapped links impose the exact parent keys in addition to the application query.
            if (_keys.Length > 0)
            {
                var parentFilters = _keys.Select(k => new Filter(k.Child.Name,
                    k.Parent.GetValue(committed) ?? throw new InvalidOperationException("Master key is null."))).ToArray();
                var scope = new CriterionGroup(FilterMatch.All, Array.AsReadOnly(parentFilters.Select(f => (Criterion)new FilterCriterion(f)).ToArray()));
                // The query compiler ANDs Criteria with the original Filters group.
                query = query with { Criteria = query.Criteria is null ? scope : Criterion.All(query.Criteria, scope) };
            }
            await _detail.LoadAsync(query, ct);
            if (_detail.LastOutcome == OperationOutcome.Succeeded &&
                ReferenceEquals(current, _master.ModelItem) && !_master.IsDirty)
                _loadedFor = current;
            return _detail.LastOutcome;
        }
        finally { _refreshing = false; }
    }

    private bool CanLeaveDetail() => !_detail.IsBusy && !_detail.IsDirty &&
        !_detail.RequiresReconciliation && (_canLeaveDetail?.Invoke() ?? true);

    private void MasterTransition(object? sender, TransitionRequestEventArgs e)
    {
        if (_refreshing || !CanLeaveDetail() || e.Transition == ViewModelTransition.BeginCollection) e.Veto();
    }

    private void DetailTransition(object? sender, TransitionRequestEventArgs e)
    {
        if (_refreshing)
        {
            if (e.Transition is not (ViewModelTransition.Load or ViewModelTransition.Clear)) e.Veto();
            return;
        }
        // A new scope must always be derived from the committed master, not loaded directly.
        if (e.Transition is ViewModelTransition.Load or ViewModelTransition.Clear ||
            !IsSynchronized && e.Transition != ViewModelTransition.Undo)
            e.Veto();
        // Batch scope validation is not part of this coordinator; use an explicit unit of work.
        if (e.Transition == ViewModelTransition.SaveBatch ||
            !HasWritableKeyMapping && e.Transition is (ViewModelTransition.AddNew or ViewModelTransition.Edit or ViewModelTransition.Save or ViewModelTransition.Delete or ViewModelTransition.BeginCollection or ViewModelTransition.SaveCollection))
            e.Veto();
        if (e.Transition == ViewModelTransition.Save &&
            (_detail.ModelItem is not { } item || !MatchesMaster(item) ||
             !_detail.AddNewState && (_detail.ModelItemShadow is not { } original || !MatchesMaster(original))))
            e.Veto();
        if (e.Transition == ViewModelTransition.Delete && !(_detail.IsCollectionEditing && _detail.AddNewState) &&
            (_detail.ModelItemShadow is not { } deleted || !MatchesMaster(deleted)))
            e.Veto();
    }

    private void ValidateCollectionScope(IReadOnlyList<Change<TDetail>> changes)
    {
        // Inspect frozen inputs, not the live grid or mutable working buffers.
        // SaveCollection has already made detail busy, but IsSynchronized
        // checks the master's state/identity, so a valid scoped write remains allowed.
        if (!IsSynchronized || !HasWritableKeyMapping ||
            changes.Any(change => !MatchesMaster(change.Item) ||
                change.Kind != ChangeKind.Insert && (change.Original is null || !MatchesMaster(change.Original))))
            throw new InvalidOperationException("A collection change is outside the committed master scope.");
    }

    private void InitializeDetail(TDetail item)
    {
        if (!IsSynchronized || !HasWritableKeyMapping)
            throw new InvalidOperationException("Select a committed master before creating a detail.");
        var committed = _master.ModelItemShadow ?? throw new InvalidOperationException("Missing committed master.");
        foreach (var (parent, child) in _keys)
            child.SetValue(item, parent.GetValue(committed) ?? throw new InvalidOperationException("Master key is null."));
    }

    private bool MatchesMaster(TDetail item)
    {
        var committed = _master.ModelItemShadow;
        return committed is not null && _keys.All(k =>
            System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(k.Parent.GetValue(committed), k.Child.GetValue(item)));
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_refreshing) throw new InvalidOperationException("Await or cancel refresh before disposing the coordinator.");
        _disposed = true;
        _detail.InitializingNewItem -= InitializeDetail;
        _master.TransitionRequested -= MasterTransition;
        _detail.TransitionRequested -= DetailTransition;
        _detail.ValidatingCollectionChanges -= ValidateCollectionScope;
        _loadedFor = null;
    }
}

