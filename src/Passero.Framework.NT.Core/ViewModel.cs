using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace Passero.Framework.NT;

/// <summary>UI-thread confined edit session, independent of both ORM and UI platform.</summary>
public class ViewModel<T> : INotifyPropertyChanged where T : class, new()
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
    private int _previousIndex = -1;
    public IPasseroRepository<T> Repository { get; }
    public event PropertyChangedEventHandler? PropertyChanged;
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
    protected void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    private void StateChanged()
    {
        foreach (var property in new[] { nameof(ModelItem), nameof(ModelItems), nameof(ModelItemShadow), nameof(ModelItemsShadow), nameof(Position), nameof(Count),
            nameof(AddNewState), nameof(IsDirty), nameof(HasCurrent) }) Notify(property);
    }
    private void CheckIdle()
    {
        if (_busy) throw new InvalidOperationException("An operation is already in progress.");
    }
    private void CheckClean()
    {
        CheckIdle();
        if (IsDirty) throw new InvalidOperationException("Save or undo pending changes first.");
    }
    private void LoadPosition(int index)
    {
        _index = index;
        _isNew = false;
        _current = index >= 0 ? _map.Clone(_items[index]) : null;
        _shadow = _current is null ? null : _map.Clone(_current);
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
        _previousIndex = _index;
        _index = -1;
        _current = new T();
        _shadow = null;
        _isNew = true;
        StateChanged();
    }
    public void Undo()
    {
        CheckIdle();
        LoadPosition(_isNew ? _previousIndex : _index);
    }
    public IReadOnlyList<ValidationResult> ValidateCurrent() => _current is null ? [] : _map.ValidateModel(_current);
    public void NotifyEdited() => Notify(nameof(IsDirty));
    private async Task RunAsync(Func<Task> action)
    {
        CheckIdle();
        _busy = true;
        try { Notify(nameof(IsBusy)); await action(); }
        finally { _busy = false; Notify(nameof(IsBusy)); }
    }
    public Task LoadAsync(QuerySpec? query = null, CancellationToken ct = default)
    {
        CheckClean();
        var requested = query ?? CurrentQuery;
        // Freeze filter collection before the asynchronous call.
        var spec = requested with { Filters = requested.Filters?.ToArray(), Sorts = requested.Sorts?.ToArray() };
        return RunAsync(async () =>
        {
            var result = await Repository.QueryAsync(spec, ct);
            var copies = result.Select(_map.Clone).ToArray();
            _items.Clear();
            _items.AddRange(copies);
            CurrentQuery = spec;
            CurrentSqlQuery = null;
            Notify(nameof(CurrentSqlQuery));
            Notify(nameof(IsReadOnlyQuery));
            Notify(nameof(CurrentQuery));
            LoadPosition(Count == 0 ? -1 : 0);
        });
    }
    /// <summary>Load a full mapped row projection. Arbitrary/projection-only DTOs should use a query repository directly.</summary>
    public Task LoadSqlAsync(SqlQuerySpec query, CancellationToken ct = default)
    {
        CheckClean();
        ArgumentNullException.ThrowIfNull(query);
        if (Repository is not ISqlQueryRepository<T> sql)
            throw new NotSupportedException("The selected repository does not support custom SQL.");
        return RunAsync(async () =>
        {
            var result = await sql.QuerySqlAsync(query, ct);
            var copies = result.Select(_map.Clone).ToArray();
            _items.Clear();
            _items.AddRange(copies);
            CurrentSqlQuery = query;
            Notify(nameof(CurrentSqlQuery));
            Notify(nameof(IsReadOnlyQuery));
            LoadPosition(Count == 0 ? -1 : 0);
        });
    }

    public Task ReloadAsync(CancellationToken ct = default) =>
        CurrentSqlQuery is { } sql ? LoadSqlAsync(sql, ct) : LoadAsync(ct: ct);

    public Task SaveAsync(CancellationToken ct = default)
    {
        CheckIdle();
        CheckWritable();
        if (_current is null || !IsDirty) return Task.CompletedTask;
        var item = _map.Clone(_current);
        var original = _shadow is null ? null : _map.Clone(_shadow);
        var inserting = _isNew;
        return RunAsync(async () =>
        {
            var persisted = await Repository.ApplyAndReturnAsync([new(inserting ? ChangeKind.Insert : ChangeKind.Update, item, original)], ct);
            item = _map.Clone(persisted.Single());
            if (inserting) { _items.Add(item); _index = Count - 1; }
            else _items[_index] = item;
            LoadPosition(_index);
        });
    }
    public Task DeleteAsync(CancellationToken ct = default)
    {
        CheckClean();
        CheckWritable();
        if (_current is null) return Task.CompletedTask;
        var item = _map.Clone(_current);
        return RunAsync(async () =>
        {
            await Repository.ApplyAsync([new(ChangeKind.Delete, item, _shadow)], ct);
            _items.RemoveAt(_index);
            LoadPosition(Math.Min(_index, Count - 1));
        });
    }
}
