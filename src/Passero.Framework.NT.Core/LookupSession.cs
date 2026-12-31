namespace Passero.Framework.NT;

/// <summary>Single-editor asynchronous lookup. Borrowed repositories are serialized;
/// superseded requests are canceled and cannot publish a result.</summary>
public sealed class LookupSession<T> : IDisposable where T : class, new()
{
    private readonly Func<IPasseroRepository<T>> _source;
    private readonly QuerySpec? _scope;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _gate = new(1);
    private CancellationTokenSource? _active;
    private bool _disposed;

    public LookupSession(IPasseroRepository<T> repository, QuerySpec? scope = null)
        : this(() => repository, scope) { ArgumentNullException.ThrowIfNull(repository); }

    /// <summary>Resolve the borrowed source once per operation, on the owning editor context.</summary>
    public LookupSession(Func<IPasseroRepository<T>> source, QuerySpec? scope = null)
    { _source = source ?? throw new ArgumentNullException(nameof(source)); _scope = scope; }

    private IPasseroRepository<T> Source() => _source() ?? throw new InvalidOperationException("No lookup source is available.");

    private Task<LookupResult<T>> FindCoreAsync(IPasseroRepository<T> repository, IReadOnlyList<Filter> key, CancellationToken ct)
    {
        var lookup = new RecordLookup<T>(repository);
        return _scope is null ? lookup.FindAsync(key, ct) : lookup.FindScopedAsync(key, _scope, ct);
    }

    public void Invalidate() { lock (_sync) _active?.Cancel(); }

    public Task<ExecutionResult<LookupResult<T>>> FindAsync(IReadOnlyList<Filter> key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        var snapshot = key.ToArray();
        return RunAsync(token => FindCoreAsync(Source(), snapshot, token), ct);
    }

    /// <summary>A host-owned QBE picker returns a candidate; always re-read its exact,
    /// authorized key before returning it. A canceled picker is a no-op.</summary>
    public Task<ExecutionResult<LookupResult<T>>> SelectAsync(Func<CancellationToken, Task<T?>> pick,
        Func<T, IReadOnlyList<Filter>> key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(pick);
        ArgumentNullException.ThrowIfNull(key);
        return RunAsync(async token =>
        {
            var repository = Source();
            if (repository is IRepositoryAuthorization auth && !auth.CanAccess(DataOperation.Read))
                throw new PasseroAuthorizationException();
            var selected = await pick(token);
            token.ThrowIfCancellationRequested();
            return selected is null ? new(LookupOutcome.EmptyKey, null) : await FindCoreAsync(repository, key(selected), token);
        }, ct);
    }

    private async Task<ExecutionResult<LookupResult<T>>> RunAsync(Func<CancellationToken, Task<LookupResult<T>>> work,
        CancellationToken ct)
    {
        const string context = "Lookup";
        using var request = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var prior = _active;
            _active = request;
            prior?.Cancel();
        }
        var token = request.Token;
        bool entered = false;
        try
        {
            await _gate.WaitAsync(token);
            entered = true;
            token.ThrowIfCancellationRequested();
            var result = await work(token);
            token.ThrowIfCancellationRequested();
            return ExecutionResult<LookupResult<T>>.WithValue(context,
                result.Outcome == LookupOutcome.Found ? OperationOutcome.Succeeded : OperationOutcome.NoOp, result);
        }
        catch (Exception error)
        {
            return ExecutionResult<LookupResult<T>>.Failure(context, error, token.IsCancellationRequested);
        }
        finally
        {
            lock (_sync) if (ReferenceEquals(_active, request)) _active = null;
            if (entered) _gate.Release();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _active?.Cancel();
        }
        // Waiters release the managed semaphore themselves; no wait handle is allocated.
    }
}

/// <summary>Capture the destination buffer before starting a lookup, then stage only
/// explicitly mapped members. Clear is optional and never saves the edit.</summary>
public static class LookupTarget
{
    public static Func<TSource?, ExecutionResult> ForEdit<TSource, TTarget, TDto>(
        ViewModel<TTarget> target, ModelDtoMap<TTarget, TDto> map, Func<TSource, TDto> project,
        Func<TDto>? clear = null, Func<bool>? canApply = null)
        where TSource : class, new() where TTarget : class, new() where TDto : class
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(project);
        var expected = target.ModelItem;
        return selected =>
        {
            const string context = "Lookup.Target";
            if (expected is null || !ReferenceEquals(target.ModelItem, expected) || canApply?.Invoke() == false)
                return ExecutionResult.FromOutcome(context, OperationOutcome.Vetoed);
            if (selected is null && clear is null)
                return ExecutionResult.FromOutcome(context, OperationOutcome.Vetoed);
            try { return map.Apply(target, expected, selected is null ? clear!() : project(selected)); }
            catch (Exception error) { return ExecutionResult.FromException(context, error); }
        };
    }
}
