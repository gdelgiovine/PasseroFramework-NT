using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace Passero.Framework.NT;

public enum ViewModelState { Empty, Browsing, Editing, Adding, ReadOnly }
public enum ViewModelOperation { None, Load, Reload, Save, Delete, SaveBatch, SaveCollection }
public enum ViewModelCommand { First, Last, Next, Previous, AddNew, Edit, Save, Delete, Undo, Reload, CancelOperation }

/// <summary>UI-thread confined edit session, independent of both ORM and UI platform.</summary>
public partial class ViewModel<T> : INotifyPropertyChanged, INotifyPropertyChanging, INotifyDataErrorInfo, IAsyncDisposable, ISessionEditLifetime, IViewModel where T : class, new()
{
    private readonly IEntityRuntime<T> _map;
    internal IEntityRuntime<T> Runtime => _map;
    public ViewModel(IPasseroRepository<T> repository) : this(repository, EntityRuntime<T>.Resolve()) { }
    public ViewModel(IPasseroRepository<T> repository, IEntityRuntime<T> metadata)
    {
        Repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _map = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }
    private List<T> _items = [];
    private T? _current;
    // Private reference to the current committed row in _items. Never expose it
    // directly or pass it to repository writes; public shadows remain clones.
    private T? _shadow;
    private int _index = -1;
    private bool _isNew;
    private bool _busy;
    private bool _editing;
    private bool _publishing;
    private bool _transitionActive;
    private CancellationTokenSource? _operationCancellation;
    private CancellationToken _sessionToken;
    private TaskCompletionSource? _operationFinished;
    private Task? _closeTask;
    private bool _requesting;
    public PasseroSessionContext? SessionContext { get; private set; }
    public bool IsDisposed => _closeTask is not null;
    bool ISessionEditLifetime.IsInLifecycleCallback => _publishing || _requesting || _transitionActive;

    internal void AttachSession(PasseroSessionContext context, CancellationToken token)
    {
        CheckIdle();
        if (SessionContext is not null) throw new InvalidOperationException("ViewModel already belongs to a session.");
        SessionContext = context;
        _sessionToken = token;
    }
    private Dictionary<string, string[]> _errors = new(StringComparer.Ordinal);
    private int _previousIndex = -1;
    public IPasseroRepository<T> Repository { get; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event PropertyChangingEventHandler? PropertyChanging;
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
    public event EventHandler? CommandsChanged;
    /// <summary>Opt-in committed collection deltas; legacy property notifications remain unchanged.</summary>
    public event EventHandler<RowsChangedEventArgs>? RowsChanged;
    public long RowsRevision { get; private set; }
    /// <summary>Trusted initialization of the staged New buffer before publication. Throwing aborts AddNew.</summary>
    public event Action<T>? InitializingNewItem;
    public event EventHandler<TransitionRequestEventArgs>? TransitionRequested;
    public event EventHandler<TransitionFinishedEventArgs>? TransitionFinished;
    public event EventHandler? ValidationStarted;
    public event EventHandler? ValidationCompleted;
    public OperationOutcome LastOutcome { get; private set; }
    public ExecutionResult? LastExecutionResult { get; private set; }
    private ExecutionResult? _persistenceResult;
    public Exception? LastObserverError { get; private set; }
    public bool RequiresReconciliation { get; private set; }
    public ViewModelOperation Operation { get; private set; }
    public Exception? LastOperationError { get; private set; }
    public bool WasOperationCanceled { get; private set; }
    public bool HasErrors => _errors.Count != 0;
    public ViewModelState State => _current is null ? ViewModelState.Empty :
        IsReadOnlyQuery ? ViewModelState.ReadOnly : _isNew ? ViewModelState.Adding :
        _editing || IsDirty ? ViewModelState.Editing : ViewModelState.Browsing;
    public IReadOnlyList<string> ChangedMembers =>
        _current is not null && _shadow is not null ? _map.ChangedMembers(_shadow, _current) : [];
    public bool CanAccess(DataOperation operation) => Repository is not IRepositoryAuthorization authorization || authorization.CanAccess(operation);
    public bool CanExecute(ViewModelCommand command) => !IsDisposed && (command == ViewModelCommand.CancelOperation
        ? _operationCancellation is { IsCancellationRequested: false }
        : !_busy && (IsCollectionEditing ? CanExecuteCollection(command) : (command switch
        {
            ViewModelCommand.First or ViewModelCommand.Previous => !IsDirty && Position > 0,
            ViewModelCommand.Last or ViewModelCommand.Next => !IsDirty && Position >= 0 && Position < Count - 1,
            ViewModelCommand.AddNew => CanAccess(DataOperation.Insert) && !RequiresReconciliation && !IsReadOnlyQuery && !IsDirty,
            ViewModelCommand.Edit => CanAccess(DataOperation.Update) && !RequiresReconciliation && !IsReadOnlyQuery && HasCurrent && !_isNew && !_editing,
            ViewModelCommand.Save => CanAccess(_isNew ? DataOperation.Insert : DataOperation.Update) && !RequiresReconciliation && !IsReadOnlyQuery && HasCurrent && IsDirty && !HasErrors,
            ViewModelCommand.Delete => CanAccess(DataOperation.Delete) && !RequiresReconciliation && !IsReadOnlyQuery && HasCurrent && !IsDirty,
            ViewModelCommand.Undo => HasCurrent && (_editing || IsDirty),
            ViewModelCommand.Reload => CanAccess(IsReadOnlyQuery ? DataOperation.SqlRead : DataOperation.Read) && !IsDirty,
            _ => false
        })));

    /// <summary>Dispatch a command without async-void or platform-specific dependencies.</summary>
    public Task ExecuteAsync(ViewModelCommand command, CancellationToken ct = default)
    {
        if (!CanExecute(command)) throw new InvalidOperationException($"Command {command} is unavailable.");
        ct.ThrowIfCancellationRequested();
        switch (command)
        {
            case ViewModelCommand.First: MoveFirst(); break;
            case ViewModelCommand.Last: MoveLast(); break;
            case ViewModelCommand.Next: MoveNext(); break;
            case ViewModelCommand.Previous: MovePrevious(); break;
            case ViewModelCommand.AddNew: AddNew(); break;
            case ViewModelCommand.Edit: BeginEdit(); break;
            case ViewModelCommand.Save: return SaveAsync(ct);
            case ViewModelCommand.Delete: return DeleteAsync(ct);
            case ViewModelCommand.Undo: Undo(); break;
            case ViewModelCommand.Reload: return ReloadAsync(ct);
            case ViewModelCommand.CancelOperation: CancelOperation(); break;
            default: throw new ArgumentOutOfRangeException(nameof(command));
        }
        return Task.CompletedTask;
    }

    public void BeginEdit()
    {
        CheckIdle();
        CheckWritable();
        if (!HasCurrent) throw new InvalidOperationException("No current row.");
        if (_isNew || _editing) { NoOp(); return; }
        RunLocal(ViewModelTransition.Edit, () => { _editing = true; EditStateChanged(); });
    }

    /// <summary>Atomically stage a multi-member application edit, for example a lookup result.
    /// The caller supplies the buffer identity captured when the selection opened and resolves
    /// any deferred UI editor values before calling. No repository write occurs.</summary>
    public void EditCurrent(T expectedItem, Action<T> edit)
    {
        ArgumentNullException.ThrowIfNull(expectedItem);
        ArgumentNullException.ThrowIfNull(edit);
        CheckIdle();
        CheckWritable();
        if (!ReferenceEquals(_current, expectedItem))
            throw new InvalidOperationException("The selected edit buffer is stale.");
        if (!CanAccess(_isNew ? DataOperation.Insert : DataOperation.Update))
            throw new PasseroAuthorizationException();
        RunLocal(ViewModelTransition.Edit, () =>
        {
            var candidate = _map.Clone(expectedItem);
            edit(candidate);
            Publish(ValidationStarted, h => h(this, EventArgs.Empty));
            var errors = _map.ValidateModel(candidate);
            NotifyChanging(nameof(ModelItem));
            _current = candidate;
            if (_collection is not null) _collection[_index] = _collection[_index] with { Item = candidate };
            if (!_isNew) _editing = true;
            SetErrors(errors);
            Publish(ValidationCompleted, h => h(this, EventArgs.Empty));
            StateChanged();
            if (_collection is not null) PublishCollectionRows();
        });
    }

    public void CancelEdit() => Undo();
    public void CancelOperation()
    {
        if (_operationCancellation is not { IsCancellationRequested: false } cancellation) return;
        cancellation.Cancel();
        Publish(CommandsChanged, h => h(this, EventArgs.Empty));
    }
    public IReadOnlyList<T> ModelItems => GetModelItems(0, Count);
    /// <summary>In normal mode, detached committed snapshots. In collection editing mode,
    /// a bounded array of live working-row references. Neither exposes committed objects.</summary>
    public IReadOnlyList<T> GetModelItems(int offset, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (offset > Count || count > Count - offset) throw new ArgumentOutOfRangeException(nameof(count));
        if (count == 0) return Array.Empty<T>();
        var result = new T[count];
        for (int i = 0; i < count; i++) result[i] = _collection is null ? _map.Clone(_items[offset + i]) : _collection[offset + i].Item;
        return result;
    }
    /// <summary>One detached committed row in normal mode, or the live working row in collection mode.</summary>
    public T GetModelItem(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, Count);
        return _collection is null ? _map.Clone(_items[position]) : _collection[position].Item;
    }
    public IReadOnlyList<T> GetModelItemsShadow(int offset, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (offset > _items.Count || count > _items.Count - offset) throw new ArgumentOutOfRangeException(nameof(count));
        if (count == 0) return Array.Empty<T>();
        var result = new T[count];
        for (int i = 0; i < count; i++) result[i] = _map.Clone(_items[offset + i]);
        return result;
    }
    /// <summary>Committed row count. In ordinary mode observe Count or RowsChanged;
    /// collection mode also publishes CommittedCount with committed row resets.</summary>
    public int CommittedCount => _items.Count;
    public T GetCommittedModelItem(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, _items.Count);
        return _map.Clone(_items[position]);
    }
    public T? ModelItem => _current;
    /// <summary>Independent copy of the current committed snapshot; null for an unsaved new row.</summary>
    public T? ModelItemShadow => _shadow is null ? null : _map.Clone(_shadow);
    /// <summary>Independent copies of the committed loaded rows, in ViewModel order.</summary>
    public IReadOnlyList<T> ModelItemsShadow => GetModelItemsShadow(0, _items.Count);
    public int Position => _index;
    public int Count => _collection?.Count ?? _items.Count;
    public bool AddNewState => _isNew;
    public bool IsBusy => _busy;
    public bool IsDirty => _collection is not null ? CollectionIsDirty() : _isNew || (_current is not null && _shadow is not null && !_map.Equal(_current, _shadow));
    public bool HasCurrent => _current is not null;
    public QuerySpec CurrentQuery { get; private set; } = new();
    public SqlQuerySpec? CurrentSqlQuery { get; private set; }
    public bool IsReadOnlyQuery => CurrentSqlQuery is not null;
    private void CheckWritable()
    {
        if (RequiresReconciliation) throw new InvalidOperationException("Reconcile persisted state before editing or saving.");
        if (IsReadOnlyQuery) throw new InvalidOperationException("Custom SQL results are read-only in the ViewModel.");
    }
    private void Publish<THandler>(THandler? handlers, Action<THandler> invoke) where THandler : Delegate
    {
        if (handlers is null) return;
        var previous = _publishing;
        _publishing = true;
        try
        {
            foreach (var handler in Delegate.EnumerateInvocationList(handlers))
            {
                try { invoke(handler); }
                catch (Exception ex) { LastObserverError ??= ex; }
            }
        }
        finally { _publishing = previous; }
    }
    protected void Notify([CallerMemberName] string? name = null)
    {
        if (PropertyChanged is not { } handlers) return;
        var args = new PropertyChangedEventArgs(name);
        Publish(handlers, h => h(this, args));
    }
    private void NotifyChanging(string name)
    {
        if (PropertyChanging is not { } handlers) return;
        var args = new PropertyChangingEventArgs(name);
        Publish(handlers, h => h(this, args));
    }

    private bool Request(ViewModelTransition transition, int? target = null)
    {
        if (TransitionRequested is null) return true;
        var args = new TransitionRequestEventArgs(transition, target);
        // Request handlers are intentionally fallible; the transition has not started.
        _requesting = true;
        try { TransitionRequested?.Invoke(this, args); }
        finally { _requesting = false; }
        return !args.IsVetoed;
    }

    private void ResetOutcome()
    {
        _persistenceResult = null;
        LastOperationError = null;
        WasOperationCanceled = false;
        LastObserverError = null;
        LastOutcome = OperationOutcome.None;
    }
    private void NoOp()
    {
        ResetOutcome();
        LastOutcome = OperationOutcome.NoOp;
        LastExecutionResult = ExecutionResult.FromOutcome("ViewModel.NoOp", LastOutcome);
    }
    private void Finish(ViewModelTransition transition, Exception? executionError = null)
    {
        var error = executionError ?? LastOperationError;
        var native = _persistenceResult;
        // Publication failure after a known commit overrides the repository outcome.
        LastExecutionResult = native is not null && LastOutcome != OperationOutcome.CommittedNeedsReload
            ? ExecutionResult.FromOutcome("ViewModel." + transition, native.Outcome, native.Exception, native.CleanupError, native.ErrorKind)
            : ExecutionResult.FromOutcome("ViewModel." + transition, LastOutcome, error,
                native?.CleanupError ?? (error as RollbackFailedException)?.CleanupError);
        _persistenceResult = null;
        // Publish the snapshot before the established lifecycle notifications; do not add a binding event.
        Notify(nameof(LastOutcome));
        Notify(nameof(LastOperationError));
        Notify(nameof(WasOperationCanceled));
        Notify(nameof(RequiresReconciliation));
        Publish(TransitionFinished, h => h(this, new(transition, LastOutcome, LastOperationError) { ExecutionResult = LastExecutionResult }));
        Notify(nameof(LastObserverError));
    }
    private void RunLocal(ViewModelTransition transition, Action action, int? target = null)
    {
        CheckIdle();
        ResetOutcome();
        _transitionActive = true;
        var telemetry = PasseroTelemetry.Start("viewmodel", transition.ToString());
        try
        {
            if (!Request(transition, target)) { LastOutcome = OperationOutcome.Vetoed; return; }
            action();
            LastOutcome = OperationOutcome.Succeeded;
        }
        catch (Exception ex)
        {
            LastOutcome = OperationOutcome.Failed;
            LastOperationError = ex;
            throw;
        }
        finally
        {
            Finish(transition);
            _transitionActive = false;
            telemetry?.Complete(LastOutcome);
        }
    }

    private void PublishCommitted(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            RequiresReconciliation = true;
            throw new CommittedPublicationException(ex);
        }
    }
    private void EditStateChanged()
    {
        Notify(nameof(State));
        Notify(nameof(IsDirty));
        Notify(nameof(ChangedMembers));
        Publish(CommandsChanged, h => h(this, EventArgs.Empty));
    }
    private static readonly string[] StateProperties = [nameof(ModelItem), nameof(ModelItems), nameof(ModelItemShadow), nameof(ModelItemsShadow),
        nameof(Position), nameof(Count), nameof(AddNewState), nameof(HasCurrent)];
    private void StateChanged()
    {
        foreach (var property in StateProperties) Notify(property);
        EditStateChanged();
    }
    private void PublishRows(RowsChangeKind kind, int position = -1, int[]? positions = null)
    {
        RowsRevision = unchecked(RowsRevision + 1);
        if (RowsChanged is { } handlers)
        {
            var args = new RowsChangedEventArgs(kind, RowsRevision, _items.Count, positions ?? (position < 0 ? [] : [position]));
            Publish(handlers, h => h(this, args));
        }
        if (_collection is not null)
        {
            Notify(nameof(CommittedCount));
            Publish(CollectionRowsChanged, h => h(this, EventArgs.Empty));
        }
    }
    private void CheckIdle()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (_busy || _publishing || _transitionActive) throw new InvalidOperationException("An operation is already in progress.");
    }
    private void CheckClean()
    {
        CheckIdle();
        if (IsDirty) throw new InvalidOperationException("Save or undo pending changes first.");
    }
    private void LoadPosition(int index)
    {
        var shadow = index >= 0 ? _items[index] : null;
        var current = shadow is null ? null : _map.Clone(shadow);
        NotifyChanging(nameof(ModelItem));
        _index = index;
        _isNew = false;
        _editing = false;
        _current = current;
        _shadow = shadow;
        SetErrors([]);
        StateChanged();
    }
    public void MoveAt(int index)
    {
        if (_collection is null) CheckClean(); else { CheckIdle(); CheckWritable(); }
        if (index < 0 || index >= Count) { NoOp(); return; }
        RunLocal(ViewModelTransition.Move, () => { if (_collection is null) LoadPosition(index); else SelectCollectionPosition(index); }, index);
    }
    /// <summary>Clear the loaded buffers without issuing a database query or changing the query scope.
    /// Pending edits and uncertain commits must be resolved first.</summary>
    public void ClearLoadedRows()
    {
        CheckClean();
        if (RequiresReconciliation) throw new InvalidOperationException("Reconcile before clearing loaded rows.");
        RunLocal(ViewModelTransition.Clear, () =>
        {
            NotifyChanging(nameof(ModelItem));
            _items = [];
            if (_collection is not null) _collection = [];
            _current = _shadow = null;
            _index = _previousIndex = -1;
            _isNew = _editing = false;
            SetErrors([]);
            StateChanged();
            PublishRows(RowsChangeKind.Reset);
        });
    }

    public void MoveFirst() => MoveAt(0);
    public void MoveLast() => MoveAt(Count - 1);
    public void MoveNext() => MoveAt(Position + 1);
    public void MovePrevious() => MoveAt(Position - 1);
    public virtual void AddNew()
    {
        if (_collection is not null) { AddCollectionRow(); return; }
        CheckClean();
        CheckWritable();
        RunLocal(ViewModelTransition.AddNew, () =>
        {
            var current = new T();
            InitializingNewItem?.Invoke(current);
            NotifyChanging(nameof(ModelItem));
            _previousIndex = _index;
            _index = -1;
            _editing = false;
            _current = current;
            _shadow = null;
            _isNew = true;
            SetErrors([]);
            StateChanged();
        });
    }
    public void Undo()
    {
        if (_collection is not null) { UndoCollectionChanges(); return; }
        CheckIdle();
        if (!HasCurrent) { NoOp(); return; }
        RunLocal(ViewModelTransition.Undo, () => LoadPosition(_isNew ? _previousIndex : _index));
    }
    public IEnumerable GetErrors(string? propertyName) =>
        _errors.Count == 0 ? Array.Empty<string>() : string.IsNullOrEmpty(propertyName)
            ? _errors.Values.SelectMany(x => x).Distinct().ToArray()
            : _errors.TryGetValue(propertyName, out var errors) ? errors.ToArray() : Array.Empty<string>();

    /// <summary>Only object-level errors; GetErrors(null) remains the aggregate of all members.</summary>
    public IReadOnlyList<string> GetModelErrors() => _errors.GetValueOrDefault(string.Empty, []).ToArray();

    private void SetErrors(IReadOnlyList<ValidationResult> results)
    {
        // The common valid navigation/commit path has no error-map work to do.
        if (results.Count == 0 && _errors.Count == 0) return;
        var next = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var result in results)
        {
            foreach (var name in result.MemberNames.DefaultIfEmpty(string.Empty).Distinct())
            {
                if (!next.TryGetValue(name, out var messages)) next[name] = messages = [];
                messages.Add(result.ErrorMessage ?? "Invalid value.");
            }
        }
        var previous = _errors;
        _errors = next.ToDictionary(x => x.Key, x => x.Value.Distinct().ToArray(), StringComparer.Ordinal);
        foreach (var name in previous.Keys.Union(_errors.Keys))
        {
            if (previous.GetValueOrDefault(name, []).SequenceEqual(_errors.GetValueOrDefault(name, []))) continue;
            Publish(ErrorsChanged, h => h(this, new(name)));
        }
        if ((previous.Count != 0) != HasErrors) Notify(nameof(HasErrors));
    }
    public IReadOnlyList<ValidationResult> ValidateCurrent() => ValidateCurrent(notifyCommands: true);
    private IReadOnlyList<ValidationResult> ValidateCurrent(bool notifyCommands)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!_publishing) Publish(ValidationStarted, h => h(this, EventArgs.Empty));
        IReadOnlyList<ValidationResult> errors = _current is null ? [] : _map.ValidateModel(_current);
        if (!_publishing)
        {
            SetErrors(errors);
            Publish(ValidationCompleted, h => h(this, EventArgs.Empty));
            if (notifyCommands) Publish(CommandsChanged, h => h(this, EventArgs.Empty));
        }
        return errors;
    }
    /// <summary>Call after changing a detached POCO, including in-place changes to byte arrays.</summary>
    public void NotifyEdited()
    {
        if (_publishing) return;
        CheckIdle();
        ValidateCurrent(notifyCommands: false);
        EditStateChanged();
    }

    private async Task<bool> RunAsync(ViewModelOperation operation, CancellationToken ct, Func<CancellationToken, Task> action, int? changedRows = null)
    {
        CheckIdle();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct, _sessionToken);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operationFinished = finished;
        _operationCancellation = cancellation;
        _busy = true;
        Operation = operation;
        ResetOutcome();
        var transition = operation switch
        {
            ViewModelOperation.Load => ViewModelTransition.Load,
            ViewModelOperation.Reload => ViewModelTransition.Reload,
            ViewModelOperation.Save => ViewModelTransition.Save,
            ViewModelOperation.Delete => ViewModelTransition.Delete,
            ViewModelOperation.SaveBatch => ViewModelTransition.SaveBatch,
            ViewModelOperation.SaveCollection => ViewModelTransition.SaveCollection,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        var telemetry = PasseroTelemetry.Start("viewmodel", transition.ToString());
        Exception? executionError = null;
        try
        {
            Notify(nameof(IsBusy));
            Notify(nameof(Operation));
            Notify(nameof(LastOperationError));
            Notify(nameof(WasOperationCanceled));
            Publish(CommandsChanged, h => h(this, EventArgs.Empty));
            cancellation.Token.ThrowIfCancellationRequested();
            if (!Request(transition)) { LastOutcome = OperationOutcome.Vetoed; return false; }
            cancellation.Token.ThrowIfCancellationRequested();
            await action(cancellation.Token);
            LastOutcome = operation is ViewModelOperation.Save or ViewModelOperation.Delete or ViewModelOperation.SaveBatch or ViewModelOperation.SaveCollection
                ? OperationOutcome.Committed : OperationOutcome.Succeeded;
            return true;
        }
        catch (OperationCanceledException ex) when (cancellation.IsCancellationRequested)
        {
            executionError = ex;
            WasOperationCanceled = true;
            LastOutcome = OperationOutcome.Canceled;
            throw;
        }
        catch (Exception ex)
        {
            LastOperationError = ex;
            LastOutcome = ex switch
            {
                CommitOutcomeUnknownException => OperationOutcome.CommitOutcomeUnknown,
                CommittedPublicationException => OperationOutcome.CommittedNeedsReload,
                RollbackFailedException => OperationOutcome.RollbackFailed,
                _ => OperationOutcome.Failed
            };
            if (LastOutcome is OperationOutcome.CommitOutcomeUnknown or OperationOutcome.CommittedNeedsReload or OperationOutcome.RollbackFailed)
                RequiresReconciliation = true;
            if (operation is not (ViewModelOperation.SaveBatch or ViewModelOperation.SaveCollection) && ex is ModelValidationException validation) SetErrors(validation.Errors);
            throw;
        }
        finally
        {
            _operationCancellation = null;
            Operation = ViewModelOperation.None;
            _busy = false;
            _transitionActive = true;
            Notify(nameof(IsBusy));
            Notify(nameof(Operation));
            Publish(CommandsChanged, h => h(this, EventArgs.Empty));
            Finish(transition, executionError);
            _transitionActive = false;
            _operationFinished = null;
            telemetry?.Complete(LastOutcome,
                LastOutcome == OperationOutcome.Succeeded ? Count :
                LastOutcome == OperationOutcome.Committed ? changedRows ?? 1 : null);
            finished.TrySetResult();
        }
    }
    public Task LoadAsync(QuerySpec? query = null, CancellationToken ct = default) =>
        LoadCoreAsync(query, ct, ViewModelOperation.Load);

    // Stage a single exactly-sized committed list before changing observable state.
    // Failure or cancellation while cloning cannot replace the previous collection.
    private List<T> CloneRows(IReadOnlyList<T> rows, CancellationToken token)
    {
        var copies = new List<T>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            copies.Add(_map.Clone(rows[i]));
        }
        token.ThrowIfCancellationRequested();
        return copies;
    }

    private Task LoadCoreAsync(QuerySpec? query, CancellationToken ct, ViewModelOperation operation, bool reconcile = false)
    {
        if (reconcile) CheckIdle(); else CheckClean();
        var requested = query ?? CurrentQuery;
        // Freeze filter collection before the asynchronous call.
        var spec = requested with { Filters = requested.Filters?.ToArray(), Sorts = requested.Sorts?.ToArray() };
        return RunAsync(operation, ct, async token =>
        {
            var result = await Repository.QueryAsync(spec, token);
            token.ThrowIfCancellationRequested();
            var copies = CloneRows(result, token);
            var shadow = copies.Count == 0 ? null : copies[0];
            var working = _collection is null ? null : BuildCollection(copies);
            var current = working is not null ? working.FirstOrDefault()?.Item : shadow is null ? null : _map.Clone(shadow);
            token.ThrowIfCancellationRequested();
            NotifyChanging(nameof(ModelItem));
            _items = copies;
            _collection = working;
            CurrentQuery = spec;
            CurrentSqlQuery = null;
            _index = copies.Count == 0 ? -1 : 0;
            _current = current;
            _shadow = shadow;
            _isNew = false;
            _editing = false;
            RequiresReconciliation = false;
            SetErrors([]);
            StateChanged();
            PublishRows(RowsChangeKind.Reset);
            Notify(nameof(CurrentSqlQuery));
            Notify(nameof(IsReadOnlyQuery));
            Notify(nameof(CurrentQuery));
        });
    }
    /// <summary>Load a full mapped row projection. Arbitrary/projection-only DTOs should use a query repository directly.</summary>
    public Task LoadSqlAsync(SqlQuerySpec query, CancellationToken ct = default) =>
        LoadSqlCoreAsync(query, ct, ViewModelOperation.Load);

    private Task LoadSqlCoreAsync(SqlQuerySpec query, CancellationToken ct, ViewModelOperation operation, bool reconcile = false)
    {
        if (reconcile) CheckIdle(); else CheckClean();
        ArgumentNullException.ThrowIfNull(query);
        if (_collection is not null) throw new InvalidOperationException("End collection editing before loading custom SQL.");
        if (Repository is not ISqlQueryRepository<T> sql)
            throw new NotSupportedException("The selected repository does not support custom SQL.");
        return RunAsync(operation, ct, async token =>
        {
            var result = await sql.QuerySqlAsync(query, token);
            token.ThrowIfCancellationRequested();
            var copies = CloneRows(result, token);
            var shadow = copies.Count == 0 ? null : copies[0];
            var current = shadow is null ? null : _map.Clone(shadow);
            token.ThrowIfCancellationRequested();
            NotifyChanging(nameof(ModelItem));
            _items = copies;
            CurrentSqlQuery = query;
            _index = copies.Count == 0 ? -1 : 0;
            _current = current;
            _shadow = shadow;
            _isNew = false;
            _editing = false;
            RequiresReconciliation = false;
            SetErrors([]);
            StateChanged();
            PublishRows(RowsChangeKind.Reset);
            Notify(nameof(CurrentSqlQuery));
            Notify(nameof(IsReadOnlyQuery));
        });
    }

    public Task ReloadAsync(CancellationToken ct = default) =>
        CurrentSqlQuery is { } sql ? LoadSqlCoreAsync(sql, ct, ViewModelOperation.Reload) : LoadCoreAsync(null, ct, ViewModelOperation.Reload);

    /// <summary>Explicitly discard the uncertain local buffer only after a successful reload.</summary>
    public Task ReconcileAsync(CancellationToken ct = default)
    {
        CheckIdle();
        if (!RequiresReconciliation) return ReloadAsync(ct);
        return CurrentSqlQuery is { } sql ? LoadSqlCoreAsync(sql, ct, ViewModelOperation.Reload, true) :
            LoadCoreAsync(null, ct, ViewModelOperation.Reload, true);
    }

    public Task SaveAsync(CancellationToken ct = default)
    {
        if (_collection is not null) return SaveCollectionAsync(ct);
        CheckIdle();
        CheckWritable();
        if (_current is null || !IsDirty) { NoOp(); return Task.CompletedTask; }
        return RunAsync(ViewModelOperation.Save, ct, async token =>
        {
            var item = _map.Clone(_current!);
            var original = _shadow is null ? null : _map.Clone(_shadow);
            var inserting = _isNew;
            var persisted = await ApplyWithNativeResultAsync([new(inserting ? ChangeKind.Insert : ChangeKind.Update, item, original)], token);
            PublishCommitted(() =>
            {
                item = _map.Clone(persisted.Single());
                var current = _map.Clone(item);
                var shadow = item;
                NotifyChanging(nameof(ModelItem));
                if (inserting) { _items.Add(item); _index = Count - 1; }
                else _items[_index] = item;
                _current = current;
                _shadow = shadow;
                _isNew = false;
                _editing = false;
                SetErrors([]);
                StateChanged();
                PublishRows(inserting ? RowsChangeKind.Insert : RowsChangeKind.Replace, _index);
            });
        });
    }
    /// <summary>Create independent original and editable buffers for a loaded position.</summary>
    public BatchEdit<T> CreateBatchEdit(int position)
    {
        if (_collection is not null) throw new InvalidOperationException("Use collection editing instead of detached batch edits.");
        CheckClean();
        CheckWritable();
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, Count);
        return new(position, _map.Clone(_items[position]), _map.Clone(_items[position]));
    }

    /// <summary>Save changed rows in one transaction. Unchanged rows are skipped; no buffers or
    /// shadows are published until the repository returns committed rows.</summary>
    public async Task<int> SaveBatchAsync(IReadOnlyList<BatchEdit<T>> edits, CancellationToken ct = default)
    {
        if (_collection is not null) throw new InvalidOperationException("Use SaveCollectionAsync while collection editing is active.");
        CheckClean();
        CheckWritable();
        ArgumentNullException.ThrowIfNull(edits);
        ct.ThrowIfCancellationRequested();
        if (Repository is not IPartialUpdateRepository<T>)
            throw new NotSupportedException("The selected repository does not support atomic changed-column updates.");
        var positions = new HashSet<int>();
        var pending = new List<(int Position, Change<T> Change)>();
        foreach (var edit in edits)
        {
            ArgumentNullException.ThrowIfNull(edit);
            ArgumentNullException.ThrowIfNull(edit.Item);
            ArgumentNullException.ThrowIfNull(edit.Original);
            if (edit.Position < 0 || edit.Position >= Count || !positions.Add(edit.Position))
                throw new ArgumentException("Each batch position must be loaded and unique.", nameof(edits));
            var original = _items[edit.Position];
            if (!_map.Equal(original, edit.Original))
                throw new InvalidOperationException("The batch edit no longer matches the committed shadow.");
            if (_map.Equal(original, edit.Item)) continue;
            pending.Add((edit.Position, new(ChangeKind.Update, _map.Clone(edit.Item), _map.Clone(original))
                { UpdateMode = UpdateMode.ChangedColumns }));
        }
        if (pending.Count == 0) { NoOp(); return 0; }
        var changes = pending.Select(x => x.Change).ToArray();
        var committed = await RunAsync(ViewModelOperation.SaveBatch, ct, async token =>
        {
            var persisted = await ApplyWithNativeResultAsync(changes, token, changedOnly: true);
            PublishCommitted(() =>
            {
                if (persisted.Count != pending.Count)
                    throw new InvalidOperationException("Repository returned an unexpected number of committed rows; reload before retrying.");
                var copies = persisted.Select(_map.Clone).ToArray();
                // The repository has committed. Do not observe a late cancellation here.
                var currentAt = pending.FindIndex(x => x.Position == _index);
                if (currentAt >= 0)
                {
                    var current = _map.Clone(copies[currentAt]);
                    var shadow = copies[currentAt];
                    NotifyChanging(nameof(ModelItem));
                    for (int i = 0; i < pending.Count; i++) _items[pending[i].Position] = copies[i];
                    _current = current;
                    _shadow = shadow;
                    _editing = false;
                    SetErrors([]);
                }
                else
                    for (int i = 0; i < pending.Count; i++) _items[pending[i].Position] = copies[i];
                StateChanged();
                if (RowsChanged is null) PublishRows(RowsChangeKind.Replace);
                else PublishRows(RowsChangeKind.Replace, positions: pending.Select(x => x.Position).ToArray());
            });
        }, pending.Count);
        return committed ? pending.Count : 0;
    }

    public Task DeleteAsync(CancellationToken ct = default)
    {
        if (_collection is not null) { ct.ThrowIfCancellationRequested(); DeleteCollectionRow(); return Task.CompletedTask; }
        CheckClean();
        CheckWritable();
        if (_current is null) { NoOp(); return Task.CompletedTask; }
        return RunAsync(ViewModelOperation.Delete, ct, async token =>
        {
            var item = _map.Clone(_current!);
            var original = _shadow is null ? null : _map.Clone(_shadow);
            if (Repository is IExecutionResultRepository<T>)
                await ApplyWithNativeResultAsync([new(ChangeKind.Delete, item, original)], token);
            else await Repository.ApplyAsync([new(ChangeKind.Delete, item, original)], token);
            PublishCommitted(() =>
            {
                int next = Math.Min(_index, Count - 2);
                var shadow = next < 0 ? null : _items[next >= _index ? next + 1 : next];
                var current = shadow is null ? null : _map.Clone(shadow);
                NotifyChanging(nameof(ModelItem));
                var removed = _index;
                _items.RemoveAt(_index);
                _index = next;
                _current = current;
                _shadow = shadow;
                _isNew = false;
                _editing = false;
                SetErrors([]);
                StateChanged();
                PublishRows(RowsChangeKind.Remove, removed);
            });
        });
    }

    /// <summary>Close on the owning context, cancel pending work, await its terminal publication,
    /// detach subscribers. The repository is borrowed and never disposed by the ViewModel.</summary>
    public ValueTask DisposeAsync()
    {
        if (_closeTask is not null) return new(_closeTask);
        if (_publishing || _requesting || _transitionActive)
            throw new InvalidOperationException("Close outside lifecycle notifications.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _closeTask = completion.Task;
        _ = CloseAsync(completion);
        return new(completion.Task);
    }

    private async Task CloseAsync(TaskCompletionSource completion)
    {
        Exception? error = null;
        var pending = _operationFinished?.Task;
        // Cancellation is cooperative; a commit already in progress is still awaited.
        try { _operationCancellation?.Cancel(); } catch (Exception ex) { error = ex; }
        if (pending is not null) await pending;
        PropertyChanged = null;
        PropertyChanging = null;
        ErrorsChanged = null;
        CommandsChanged = null;
        RowsChanged = null;
        CollectionRowsChanged = null;
        ValidatingCollectionChanges = null;
        InitializingNewItem = null;
        TransitionRequested = null;
        TransitionFinished = null;
        ValidationStarted = null;
        ValidationCompleted = null;
        if (error is null) completion.TrySetResult();
        else completion.TrySetException(error);
    }

}

