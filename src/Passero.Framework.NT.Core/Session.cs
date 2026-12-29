namespace Passero.Framework.NT;

/// <summary>Immutable host-supplied session identity. These identifiers are correlation context, not authorization.</summary>
public sealed record PasseroSessionContext
{
    public PasseroSessionContext(Guid sessionId, string? subjectId = null, string? tenantId = null)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("Session id is required.", nameof(sessionId));
        SessionId = sessionId;
        SubjectId = subjectId;
        TenantId = tenantId;
    }
    public Guid SessionId { get; }
    public string? SubjectId { get; }
    public string? TenantId { get; }
    public override string ToString() => $"PasseroSessionContext {{ SessionId = {SessionId}, SubjectId = [redacted], TenantId = [redacted] }}";
}

/// <summary>Explicit edit/persistence lifetime. The factory is borrowed; resources it creates through this session
/// are owned by the session. Use one session per edit scope, not as a singleton.
/// ViewModels remain owner-context confined; direct repository consumers must finish their work before closing.</summary>
public sealed class PasseroSession : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly IRepositoryFactory _factory;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly CancellationToken _token;
    private readonly List<ISessionEditLifetime> _editors = [];
    private readonly List<UnitOfWork> _units = [];
    private readonly List<object> _repositories = [];
    private readonly HashSet<object> _owned = new(ReferenceEqualityComparer.Instance);
    private Task? _closeTask;

    public PasseroSession(PasseroSessionContext context, IRepositoryFactory factory)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        if (factory is IAuthorizationBoundFactory { AuthorizationIdentity: { } identity } && identity != context)
            throw new PasseroAuthorizationException();
        _token = _lifetime.Token;
    }
    public PasseroSessionContext Context { get; }
    public CancellationToken LifetimeToken => _token;
    public bool IsClosing { get { lock (_gate) return _closeTask is not null; } }
    public bool SupportsSqlQueries => _factory is ISqlQueryRepositoryFactory;
    public bool SupportsUnitOfWork => _factory is IUnitOfWorkFactory;

    private void CheckOpen() => ObjectDisposedException.ThrowIf(_closeTask is not null, this);
    private T OwnRepository<T>(T repository) where T : class
    {
        ArgumentNullException.ThrowIfNull(repository);
        if (ReferenceEquals(repository, _factory))
            throw new InvalidOperationException("A session factory must return an owned repository, not itself.");
        if (_owned.Add(repository)) _repositories.Add(repository);
        return repository;
    }

    /// <summary>Returns the actual repository, preserving IPartialUpdateRepository/ISqlQueryRepository capabilities.</summary>
    public IPasseroRepository<T> CreateRepository<T>() where T : class, new()
    {
        lock (_gate)
        {
            CheckOpen();
            return OwnRepository(_factory.Create<T>());
        }
    }

    public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new()
    {
        lock (_gate)
        {
            CheckOpen();
            if (_factory is not ISqlQueryRepositoryFactory sql)
                throw new NotSupportedException("The selected factory does not support custom SQL projections.");
            return OwnRepository(sql.CreateSqlQuery<T>());
        }
    }

    public ViewModel<T> CreateViewModel<T>() where T : class, new()
    {
        lock (_gate)
        {
            CheckOpen();
            return CreateViewModel(EntityRuntime<T>.Resolve());
        }
    }

    public ViewModel<T> CreateViewModel<T>(IEntityRuntime<T> metadata) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(metadata);
        lock (_gate)
        {
            CheckOpen();
            var vm = new ViewModel<T>(OwnRepository(_factory.Create<T>()), metadata);
            vm.AttachSession(Context, _token);
            _editors.Add(vm);
            return vm;
        }
    }

    /// <summary>Create a fresh specialized ViewModel with the exact repository owned by this
    /// session. The trusted factory may compose services but must not run or close the session.</summary>
    public TViewModel CreateViewModel<T, TViewModel>(Func<IPasseroRepository<T>, TViewModel> create)
        where T : class, new() where TViewModel : ViewModel<T>
    {
        ArgumentNullException.ThrowIfNull(create);
        lock (_gate)
        {
            CheckOpen();
            var repository = OwnRepository(_factory.Create<T>());
            var vm = create(repository) ?? throw new InvalidOperationException("ViewModel factory returned null.");
            CheckOpen();
            if (!ReferenceEquals(vm.Repository, repository))
                throw new InvalidOperationException("ViewModel must use the supplied session repository.");
            if (vm.IsDisposed || vm.IsBusy || vm.HasCurrent || vm.Count != 0 || vm.RequiresReconciliation || vm.SessionContext is not null)
                throw new InvalidOperationException("ViewModel factory must return a fresh idle editor.");
            vm.AttachSession(Context, _token);
            _editors.Add(vm);
            return vm;
        }
    }

    public UnitOfWork CreateUnitOfWork()
    {
        lock (_gate)
        {
            CheckOpen();
            if (_factory is not IUnitOfWorkFactory units)
                throw new NotSupportedException("The selected factory does not support a unit of work.");
            var unit = units.CreateUnitOfWork() ?? throw new InvalidOperationException("Factory returned no unit of work.");
            // Every unit is single-use; a factory may not share one between sessions.
            unit.AttachSession(Context, _token);
            _units.Add(unit);
            return unit;
        }
    }

    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_closeTask is not null) return new(_closeTask);
            // Do not close from a ViewModel lifecycle callback: it may be waiting on itself.
            if (_editors.Any(editor => editor.IsInLifecycleCallback))
                throw new InvalidOperationException("Close the session outside ViewModel lifecycle notifications.");
            completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _closeTask = completion.Task;
        }
        _ = CloseAsync(completion);
        return new(completion.Task);
    }

    private async Task CloseAsync(TaskCompletionSource completion)
    {
        var errors = new List<Exception>();
        try { _lifetime.Cancel(); } catch (Exception ex) { errors.Add(ex); }
        // No new resources may enter the collections after the close task is published.
        // Await all active edit/commit work before disposing any repository.
        for (int i = _editors.Count - 1; i >= 0; i--)
            try { await _editors[i].DisposeAsync(); } catch (Exception ex) { errors.Add(ex); }
        for (int i = _units.Count - 1; i >= 0; i--)
            try { await _units[i].CloseForSessionAsync(); } catch (Exception ex) { errors.Add(ex); }
        for (int i = _repositories.Count - 1; i >= 0; i--)
        {
            try
            {
                if (_repositories[i] is IAsyncDisposable asyncDisposable) await asyncDisposable.DisposeAsync();
                else if (_repositories[i] is IDisposable disposable) disposable.Dispose();
            }
            catch (Exception ex) { errors.Add(ex); }
        }
        _editors.Clear();
        _units.Clear();
        _repositories.Clear();
        _owned.Clear();
        _lifetime.Dispose();
        if (errors.Count == 0) completion.TrySetResult();
        else completion.TrySetException(new AggregateException("One or more session resources could not close.", errors));
    }
}

internal interface ISessionEditLifetime : IAsyncDisposable
{
    bool IsInLifecycleCallback { get; }
}
