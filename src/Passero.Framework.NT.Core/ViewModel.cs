using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace Passero.Framework.NT;

public enum ViewModelState { Empty, Browsing, Editing, Adding, ReadOnly }
public enum ViewModelOperation { None, Load, Reload, Save, Delete, SaveBatch }
public enum ViewModelCommand { First, Last, Next, Previous, AddNew, Edit, Save, Delete, Undo, Reload, CancelOperation }

/// <summary>UI-thread confined edit session, independent of both ORM and UI platform.</summary>
public class ViewModel<T> : INotifyPropertyChanged, INotifyPropertyChanging, INotifyDataErrorInfo where T : class, new()
{
    private readonly IEntityRuntime<T> _map;
    public ViewModel(IPasseroRepository<T> repository) : this(repository, EntityRuntime<T>.Resolve()) { }
    public ViewModel(IPasseroRepository<T> repository, IEntityRuntime<T> metadata)
    {
        Repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _map = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }
    private readonly List<T> _items = [];
    private T? _current;
    private T? _shadow;
    private int _index = -1;
    private bool _isNew;
    private bool _busy;
    private bool _editing;
    private bool _publishing;
    private CancellationTokenSource? _operationCancellation;
    private Dictionary<string, string[]> _errors = new(StringComparer.Ordinal);
    private int _previousIndex = -1;
    public IPasseroRepository<T> Repository { get; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event PropertyChangingEventHandler? PropertyChanging;
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
    public event EventHandler? CommandsChanged;
    public ViewModelOperation Operation { get; private set; }
    public Exception? LastOperationError { get; private set; }
    public bool WasOperationCanceled { get; private set; }
    public bool HasErrors => _errors.Count != 0;
    public ViewModelState State => _current is null ? ViewModelState.Empty :
        IsReadOnlyQuery ? ViewModelState.ReadOnly : _isNew ? ViewModelState.Adding :
        _editing || IsDirty ? ViewModelState.Editing : ViewModelState.Browsing;
    public IReadOnlyList<string> ChangedMembers =>
        _current is not null && _shadow is not null ? _map.ChangedMembers(_shadow, _current) : [];
    public bool CanExecute(ViewModelCommand command) => command == ViewModelCommand.CancelOperation
        ? _operationCancellation is { IsCancellationRequested: false }
        : !_busy && (command switch
        {
            ViewModelCommand.First or ViewModelCommand.Previous => !IsDirty && Position > 0,
            ViewModelCommand.Last or ViewModelCommand.Next => !IsDirty && Position >= 0 && Position < Count - 1,
            ViewModelCommand.AddNew => !IsReadOnlyQuery && !IsDirty,
            ViewModelCommand.Edit => !IsReadOnlyQuery && HasCurrent && !_isNew && !_editing,
            ViewModelCommand.Save => !IsReadOnlyQuery && HasCurrent && IsDirty && !HasErrors,
            ViewModelCommand.Delete => !IsReadOnlyQuery && HasCurrent && !IsDirty,
            ViewModelCommand.Undo => HasCurrent && (_editing || IsDirty),
            ViewModelCommand.Reload => !IsDirty,
            _ => false
        });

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
        if (_isNew || _editing) return;
        _editing = true;
        EditStateChanged();
    }

    public void CancelEdit() => Undo();
    public void CancelOperation()
    {
        if (_operationCancellation is not { IsCancellationRequested: false } cancellation) return;
        cancellation.Cancel();
        Publish(() => CommandsChanged?.Invoke(this, EventArgs.Empty));
    }
    public IReadOnlyList<T> ModelItems => _items.Select(_map.Clone).ToArray();
    public T? ModelItem => _current;
    /// <summary>Independent copy of the current committed snapshot; null for an unsaved new row.</summary>
    public T? ModelItemShadow => _shadow is null ? null : _map.Clone(_shadow);
    /// <summary>Independent copies of the committed loaded rows, in ViewModel order.</summary>
    public IReadOnlyList<T> ModelItemsShadow => _items.Select(_map.Clone).ToArray();
    public int Position => _index;
    public int Count => _items.Count;
    public bool AddNewState => _isNew;
    public bool IsBusy => _busy;
    public bool IsDirty => _isNew || (_current is not null && _shadow is not null && !_map.Equal(_current, _shadow));
    public bool HasCurrent => _current is not null;
    public QuerySpec CurrentQuery { get; private set; } = new();
    public SqlQuerySpec? CurrentSqlQuery { get; private set; }
    public bool IsReadOnlyQuery => CurrentSqlQuery is not null;
    private void CheckWritable()
    {
        if (IsReadOnlyQuery) throw new InvalidOperationException("Custom SQL results are read-only in the ViewModel.");
    }
    private void Publish(Action action)
    {
        var previous = _publishing;
        _publishing = true;
        try { action(); }
        finally { _publishing = previous; }
    }
    protected void Notify([CallerMemberName] string? name = null) =>
        Publish(() => PropertyChanged?.Invoke(this, new(name)));
    private void NotifyChanging(string name) =>
        Publish(() => PropertyChanging?.Invoke(this, new(name)));
    private void EditStateChanged()
    {
        Notify(nameof(State));
        Notify(nameof(IsDirty));
        Notify(nameof(ChangedMembers));
        Publish(() => CommandsChanged?.Invoke(this, EventArgs.Empty));
    }
    private void StateChanged()
    {
        foreach (var property in new[] { nameof(ModelItem), nameof(ModelItems), nameof(ModelItemShadow), nameof(ModelItemsShadow), nameof(Position), nameof(Count),
            nameof(AddNewState), nameof(HasCurrent) }) Notify(property);
        EditStateChanged();
    }
    private void CheckIdle()
    {
        if (_busy || _publishing) throw new InvalidOperationException("An operation is already in progress.");
    }
    private void CheckClean()
    {
        CheckIdle();
        if (IsDirty) throw new InvalidOperationException("Save or undo pending changes first.");
    }
    private void LoadPosition(int index)
    {
        var current = index >= 0 ? _map.Clone(_items[index]) : null;
        var shadow = current is null ? null : _map.Clone(current);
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
        CheckClean();
        if (index < 0 || index >= Count) return;
        LoadPosition(index);
    }
    public void MoveFirst() => MoveAt(0);
    public void MoveLast() => MoveAt(Count - 1);
    public void MoveNext() => MoveAt(Position + 1);
    public void MovePrevious() => MoveAt(Position - 1);
    public virtual void AddNew()
    {
        CheckClean();
        CheckWritable();
        var current = new T();
        NotifyChanging(nameof(ModelItem));
        _previousIndex = _index;
        _index = -1;
        _editing = false;
        _current = current;
        _shadow = null;
        _isNew = true;
        SetErrors([]);
        StateChanged();
    }
    public void Undo()
    {
        CheckIdle();
        LoadPosition(_isNew ? _previousIndex : _index);
    }
    public IEnumerable GetErrors(string? propertyName) =>
        string.IsNullOrEmpty(propertyName)
            ? _errors.Values.SelectMany(x => x).Distinct().ToArray()
            : _errors.TryGetValue(propertyName, out var errors) ? errors.ToArray() : Array.Empty<string>();

    private void SetErrors(IReadOnlyList<ValidationResult> results)
    {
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
            Publish(() => ErrorsChanged?.Invoke(this, new(name)));
        }
        if ((previous.Count != 0) != HasErrors) Notify(nameof(HasErrors));
    }
    public IReadOnlyList<ValidationResult> ValidateCurrent()
    {
        IReadOnlyList<ValidationResult> errors = _current is null ? [] : _map.ValidateModel(_current);
        if (!_publishing)
        {
            SetErrors(errors);
            Publish(() => CommandsChanged?.Invoke(this, EventArgs.Empty));
        }
        return errors;
    }
    /// <summary>Call after changing a detached POCO, including in-place changes to byte arrays.</summary>
    public void NotifyEdited()
    {
        if (_publishing) return;
        CheckIdle();
        ValidateCurrent();
        EditStateChanged();
    }

    private async Task RunAsync(ViewModelOperation operation, CancellationToken ct, Func<CancellationToken, Task> action)
    {
        CheckIdle();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _operationCancellation = cancellation;
        _busy = true;
        Operation = operation;
        LastOperationError = null;
        WasOperationCanceled = false;
        try
        {
            Notify(nameof(IsBusy));
            Notify(nameof(Operation));
            Notify(nameof(LastOperationError));
            Notify(nameof(WasOperationCanceled));
            Publish(() => CommandsChanged?.Invoke(this, EventArgs.Empty));
            cancellation.Token.ThrowIfCancellationRequested();
            await action(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            WasOperationCanceled = true;
            Notify(nameof(WasOperationCanceled));
            throw;
        }
        catch (Exception ex)
        {
            LastOperationError = ex;
            if (operation != ViewModelOperation.SaveBatch && ex is ModelValidationException validation) SetErrors(validation.Errors);
            Notify(nameof(LastOperationError));
            throw;
        }
        finally
        {
            _operationCancellation = null;
            Operation = ViewModelOperation.None;
            _busy = false;
            Notify(nameof(IsBusy));
            Notify(nameof(Operation));
            Publish(() => CommandsChanged?.Invoke(this, EventArgs.Empty));
        }
    }
    public Task LoadAsync(QuerySpec? query = null, CancellationToken ct = default) =>
        LoadCoreAsync(query, ct, ViewModelOperation.Load);

    private Task LoadCoreAsync(QuerySpec? query, CancellationToken ct, ViewModelOperation operation)
    {
        CheckClean();
        var requested = query ?? CurrentQuery;
        // Freeze filter collection before the asynchronous call.
        var spec = requested with { Filters = requested.Filters?.ToArray(), Sorts = requested.Sorts?.ToArray() };
        return RunAsync(operation, ct, async token =>
        {
            var result = await Repository.QueryAsync(spec, token);
            token.ThrowIfCancellationRequested();
            var copies = result.Select(_map.Clone).ToArray();
            _items.Clear();
            _items.AddRange(copies);
            CurrentQuery = spec;
            CurrentSqlQuery = null;
            LoadPosition(Count == 0 ? -1 : 0);
            Notify(nameof(CurrentSqlQuery));
            Notify(nameof(IsReadOnlyQuery));
            Notify(nameof(CurrentQuery));
        });
    }
    /// <summary>Load a full mapped row projection. Arbitrary/projection-only DTOs should use a query repository directly.</summary>
    public Task LoadSqlAsync(SqlQuerySpec query, CancellationToken ct = default) =>
        LoadSqlCoreAsync(query, ct, ViewModelOperation.Load);

    private Task LoadSqlCoreAsync(SqlQuerySpec query, CancellationToken ct, ViewModelOperation operation)
    {
        CheckClean();
        ArgumentNullException.ThrowIfNull(query);
        if (Repository is not ISqlQueryRepository<T> sql)
            throw new NotSupportedException("The selected repository does not support custom SQL.");
        return RunAsync(operation, ct, async token =>
        {
            var result = await sql.QuerySqlAsync(query, token);
            token.ThrowIfCancellationRequested();
            var copies = result.Select(_map.Clone).ToArray();
            _items.Clear();
            _items.AddRange(copies);
            CurrentSqlQuery = query;
            LoadPosition(Count == 0 ? -1 : 0);
            Notify(nameof(CurrentSqlQuery));
            Notify(nameof(IsReadOnlyQuery));
        });
    }

    public Task ReloadAsync(CancellationToken ct = default) =>
        CurrentSqlQuery is { } sql ? LoadSqlCoreAsync(sql, ct, ViewModelOperation.Reload) : LoadCoreAsync(null, ct, ViewModelOperation.Reload);

    public Task SaveAsync(CancellationToken ct = default)
    {
        CheckIdle();
        CheckWritable();
        if (_current is null || !IsDirty) return Task.CompletedTask;
        var item = _map.Clone(_current);
        var original = _shadow is null ? null : _map.Clone(_shadow);
        var inserting = _isNew;
        return RunAsync(ViewModelOperation.Save, ct, async token =>
        {
            var persisted = await Repository.ApplyAndReturnAsync([new(inserting ? ChangeKind.Insert : ChangeKind.Update, item, original)], token);
            item = _map.Clone(persisted.Single());
            if (inserting) { _items.Add(item); _index = Count - 1; }
            else _items[_index] = item;
            LoadPosition(_index);
        });
    }
    /// <summary>Create independent original and editable buffers for a loaded position.</summary>
    public BatchEdit<T> CreateBatchEdit(int position)
    {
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
        CheckClean();
        CheckWritable();
        ArgumentNullException.ThrowIfNull(edits);
        ct.ThrowIfCancellationRequested();
        if (Repository is not IPartialUpdateRepository<T> repository)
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
        if (pending.Count == 0) return 0;
        var changes = pending.Select(x => x.Change).ToArray();
        await RunAsync(ViewModelOperation.SaveBatch, ct, async token =>
        {
            var persisted = await repository.ApplyChangedAndReturnAsync(changes, token);
            if (persisted.Count != pending.Count)
                throw new InvalidOperationException("Repository returned an unexpected number of committed rows; reload before retrying.");
            var copies = persisted.Select(_map.Clone).ToArray();
            // The repository has committed. Do not observe a late cancellation here.
            var currentAt = pending.FindIndex(x => x.Position == _index);
            if (currentAt >= 0)
            {
                var current = _map.Clone(copies[currentAt]);
                var shadow = _map.Clone(current);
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
        });
        return pending.Count;
    }

    public Task DeleteAsync(CancellationToken ct = default)
    {
        CheckClean();
        CheckWritable();
        if (_current is null) return Task.CompletedTask;
        var item = _map.Clone(_current);
        var original = _shadow is null ? null : _map.Clone(_shadow);
        return RunAsync(ViewModelOperation.Delete, ct, async token =>
        {
            await Repository.ApplyAsync([new(ChangeKind.Delete, item, original)], token);
            _items.RemoveAt(_index);
            LoadPosition(Math.Min(_index, Count - 1));
        });
    }
}
