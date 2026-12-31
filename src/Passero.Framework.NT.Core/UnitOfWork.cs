namespace Passero.Framework.NT;

public enum UnitOfWorkState
{
    Pending, Committing, Committed, RolledBack, Failed, CommitOutcomeUnknown
}

public interface IUnitOfWorkFactory : IRepositoryFactory
{
    UnitOfWork CreateUnitOfWork();
}

/// <summary>Map one parent primary-key member to a writable child scalar member (CLR names).</summary>
public sealed record ForeignKeyBinding(string ParentKey, string ChildMember);

/// <summary>Access to detached results only after the entire unit commits.</summary>
public sealed class UnitOfWorkResult<T> where T : class, new()
{
    private readonly UnitOfWork _owner;
    private readonly IEntityRuntime<T> _metadata;
    private T[]? _staged;
    private readonly ChangeKind[] _kinds;

    internal UnitOfWorkResult(UnitOfWork owner, IEntityRuntime<T> metadata, ChangeKind[] kinds)
    {
        _owner = owner;
        _metadata = metadata;
        _kinds = kinds;
    }

    public bool IsCommitted => _owner.State == UnitOfWorkState.Committed;
    public IReadOnlyList<T> Values => IsCommitted && _staged is not null
        ? _staged.Select(_metadata.Clone).ToArray()
        : throw new InvalidOperationException("Results are available only after successful commit.");

    internal void Stage(IReadOnlyList<T> values, int expectedCount)
    {
        if (values.Count != expectedCount)
            throw new InvalidOperationException("The repository returned an unexpected number of rows.");
        _staged = values.Select(_metadata.Clone).ToArray();
    }

    internal IEntityRuntime<T> Metadata => _metadata;

    internal void ValidateParent(UnitOfWork owner, int index)
    {
        if (!ReferenceEquals(owner, _owner))
            throw new ArgumentException("The parent must be queued in the same unit of work.");
        if ((uint)index >= (uint)_kinds.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (_kinds[index] is not (ChangeKind.Insert or ChangeKind.Update))
            throw new ArgumentException("A deleted row cannot be a dependency.");
    }

    internal T ReadDependency(int index) =>
        _owner.State == UnitOfWorkState.Committing && _staged is not null
            ? _metadata.Clone(_staged[index])
            : throw new InvalidOperationException("The parent operation has not completed.");

    internal void Discard() => _staged = null;
}

/// <summary>
/// Single-use, ordered, multi-model persistence. All operations execute within
/// one provider-owned transaction. No implicit retry, no provisional results.
/// </summary>
public abstract class UnitOfWork : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly PersistenceOperation _operation = new(Guid.NewGuid(), true);
    private readonly List<IEntry> _entries = [];
    private volatile UnitOfWorkState _state = UnitOfWorkState.Pending;
    private CancellationToken _sessionToken;
    private TaskCompletionSource? _commitFinished;
    public PasseroSessionContext? SessionContext { get; private set; }

    internal void AttachSession(PasseroSessionContext context, CancellationToken token)
    {
        lock (_gate)
        {
            RequirePending();
            if (SessionContext is not null) throw new InvalidOperationException("Unit of work already belongs to a session.");
            SessionContext = context;
            _sessionToken = token;
        }
    }
    public UnitOfWorkState State => _state;
    public Exception? Failure { get; private set; }
    public ExecutionResult? LastExecutionResult { get; private set; }
    public IPersistenceInterceptor? PersistenceInterceptor { get; init; }
    /// <summary>Rollback/disposal failure, if any; never hides the primary failure or changes a known commit.</summary>
    public Exception? CleanupError { get; private set; }

    protected interface IUnitOfWorkTransaction : IAsyncDisposable
    {
        Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new();
        // Legacy/custom transactions retain the original contract; only providers that
        // override this overload promise a pre-DML validation boundary.
        Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, Func<CancellationToken, ValueTask>? validated, CancellationToken ct)
            where T : class, new() => ApplyAsync(changes, ct);
        void RecheckAuthorization() { }
        Task CommitAsync(CancellationToken ct);
        Task RollbackAsync(CancellationToken ct);
    }

    protected abstract Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);
    protected OrmEngine? TelemetryEngine { get; init; }

    private interface IEntry
    {
        int Count { get; }
        Task ExecuteAsync(IUnitOfWorkTransaction transaction, IPersistenceInterceptor? interceptor, PersistenceOperation operation, CancellationToken ct);
        void Discard();
    }

    private sealed class Entry<T>(Change<T>[] changes, UnitOfWorkResult<T> result,
        Action<Change<T>[], CancellationToken>? bind = null) : IEntry where T : class, new()
    {
        public int Count => changes.Length;
        public async Task ExecuteAsync(IUnitOfWorkTransaction transaction, IPersistenceInterceptor? interceptor, PersistenceOperation operation, CancellationToken ct)
        {
            bind?.Invoke(changes, ct);
            await PersistenceHooks.BeforeWriteAsync(interceptor, operation, changes, ct);
            ct.ThrowIfCancellationRequested();
            result.Stage(await transaction.ApplyAsync(changes, interceptor is null ? null :
                token => interceptor.AfterValidationAsync<T>(operation, changes.Length, token), ct), changes.Length);
        }
        public void Discard() => result.Discard();
    }

    /// <summary>Queue a batch of one model; capture independent input and original snapshots immediately.</summary>
    public UnitOfWorkResult<T> Enqueue<T>(IReadOnlyList<Change<T>> changes) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(changes);
        lock (_gate)
        {
            RequirePending();
            return Queue(changes, EntityRuntime<T>.Resolve());
        }
    }

    /// <summary>
    /// Queue child inserts/updates linked to a previously queued parent row.
    /// Copies the complete persisted parent key into each child before validation/write,
    /// without exposing provisional results or modifying caller objects or original shadows.
    /// </summary>
    public UnitOfWorkResult<TChild> EnqueueDependent<TParent, TChild>(
        UnitOfWorkResult<TParent> parent, int parentIndex, IReadOnlyList<Change<TChild>> changes,
        params ForeignKeyBinding[] bindings)
        where TParent : class, new() where TChild : class, new()
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(bindings);
        lock (_gate)
        {
            RequirePending();
            parent.ValidateParent(this, parentIndex);
            var childMetadata = EntityRuntime<TChild>.Resolve();
            var parentKeys = parent.Metadata.KeyMembers;
            if (parentKeys.Count == 0 || bindings.Length != parentKeys.Count)
                throw new ArgumentException("Map every parent primary-key member exactly once.", nameof(bindings));

            var sources = new HashSet<string>(StringComparer.Ordinal);
            var targets = new HashSet<string>(StringComparer.Ordinal);
            var pairs = bindings.Select(binding =>
            {
                ArgumentNullException.ThrowIfNull(binding);
                var source = parentKeys.SingleOrDefault(m => m.Name == binding.ParentKey);
                var target = childMetadata.Members.SingleOrDefault(m => m.Name == binding.ChildMember);
                if (source is null || target is null || !sources.Add(source.Name) || !targets.Add(target.Name))
                    throw new ArgumentException("Bindings must use unique mapped CLR members and parent primary keys.", nameof(bindings));
                if (target.IsIdentity || target.IsComputed || target.IsConcurrencyToken)
                    throw new ArgumentException("The child member must be writable and not a concurrency token.", nameof(bindings));
                if ((Nullable.GetUnderlyingType(source.ValueType) ?? source.ValueType) !=
                    (Nullable.GetUnderlyingType(target.ValueType) ?? target.ValueType))
                    throw new ArgumentException("Parent and child key types must match.", nameof(bindings));
                return (Source: source, Target: target);
            }).ToArray();

            return Queue(changes, childMetadata, (snapshots, ct) =>
            {
                var persisted = parent.ReadDependency(parentIndex);
                foreach (var change in snapshots)
                {
                    ct.ThrowIfCancellationRequested();
                    foreach (var (source, target) in pairs)
                    {
                        var value = source.GetValue(persisted)
                            ?? throw new InvalidOperationException("A parent key cannot be null.");
                        target.SetValue(change.Item, value is byte[] bytes ? bytes.ToArray() : value);
                    }
                }
            }, dependent: true);
        }
    }

    private UnitOfWorkResult<T> Queue<T>(IReadOnlyList<Change<T>> changes, IEntityRuntime<T> metadata,
        Action<Change<T>[], CancellationToken>? bind = null, bool dependent = false) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Count == 0) throw new ArgumentException("Queue at least one change.", nameof(changes));
        var snapshots = changes.Select(c =>
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(c.Item);
            if (dependent && c.Kind is not (ChangeKind.Insert or ChangeKind.Update))
                throw new ArgumentException("Dependent changes must be inserts or updates; queue deletes explicitly.", nameof(changes));
            return c with { Item = metadata.Clone(c.Item), Original = c.Original is null ? null : metadata.Clone(c.Original) };
        }).ToArray();
        var handle = new UnitOfWorkResult<T>(this, metadata, snapshots.Select(c => c.Kind).ToArray());
        _entries.Add(new Entry<T>(snapshots, handle, bind));
        return handle;
    }

    private void RequirePending()
    {
        if (State != UnitOfWorkState.Pending) throw new InvalidOperationException("This unit of work is single-use.");
    }

    /// <summary>Discard queued changes before any database connection is opened.</summary>
    public void Rollback()
    {
        lock (_gate)
        {
            RequirePending();
            _entries.Clear();
            _state = UnitOfWorkState.RolledBack;
            LastExecutionResult = ExecutionResult.FromOutcome("UnitOfWork.Rollback", OperationOutcome.RolledBack);
        }
        PersistenceHooks.Complete(PersistenceInterceptor, new(_operation, OperationOutcome.RolledBack, null, null));
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        TaskCompletionSource finished;
        lock (_gate)
        {
            RequirePending();
            _state = UnitOfWorkState.Committing;
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _commitFinished = finished;
        }

        var operation = _operation;
        var telemetry = PasseroTelemetry.Start("persistence", "unit-of-work", TelemetryEngine, operation.Id);
        long? rows = telemetry is null ? null : _entries.Sum(e => (long)e.Count);
        IUnitOfWorkTransaction? transaction = null;
        bool commitStarted = false;
        try
        {
            using var linked = _sessionToken.CanBeCanceled ? CancellationTokenSource.CreateLinkedTokenSource(ct, _sessionToken) : null;
            if (linked is not null) ct = linked.Token;
            ct.ThrowIfCancellationRequested();
            if (_entries.Count != 0)
            {
                transaction = await BeginTransactionAsync(ct);
                foreach (var entry in _entries)
                {
                    ct.ThrowIfCancellationRequested();
                    await entry.ExecuteAsync(transaction, PersistenceInterceptor, operation, ct);
                }
                if (PersistenceInterceptor is not null) await PersistenceInterceptor.BeforeCommitAsync(operation, ct);
                transaction.RecheckAuthorization();
                ct.ThrowIfCancellationRequested();
                // Once commit is attempted, cancellation is no longer a safe
                // rollback guarantee. Do not retry an uncertain commit.
                commitStarted = true;
                await transaction.CommitAsync(CancellationToken.None);
            }
            _state = UnitOfWorkState.Committed;
        }
        catch (Exception ex)
        {
            Failure = ex;
            var rolledBack = transaction is null;
            if (transaction is not null)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); rolledBack = true; }
                catch (Exception cleanup) { CleanupError = cleanup; }
            }
            foreach (var entry in _entries) entry.Discard();
            _state = commitStarted ? UnitOfWorkState.CommitOutcomeUnknown :
                rolledBack ? UnitOfWorkState.RolledBack : UnitOfWorkState.Failed;
            throw;
        }
        finally
        {
            _entries.Clear();
            if (transaction is not null)
            {
                try { await transaction.DisposeAsync(); }
                catch (Exception cleanup)
                {
                    CleanupError = CleanupError is null ? cleanup : new AggregateException(CleanupError, cleanup);
                }
            }
            var outcome = State switch
            {
                UnitOfWorkState.Committed => OperationOutcome.Committed,
                UnitOfWorkState.CommitOutcomeUnknown => OperationOutcome.CommitOutcomeUnknown,
                UnitOfWorkState.RolledBack => OperationOutcome.RolledBack,
                _ => OperationOutcome.RollbackFailed
            };
            var kind = outcome == OperationOutcome.RolledBack && Failure is OperationCanceledException &&
                (ct.IsCancellationRequested || _sessionToken.IsCancellationRequested) ? ExecutionErrorKind.Canceled : (ExecutionErrorKind?)null;
            LastExecutionResult = ExecutionResult.FromOutcome("UnitOfWork.Commit", outcome, Failure, CleanupError, kind);
            PersistenceHooks.Complete(PersistenceInterceptor, new(operation, outcome, Failure, CleanupError));
            telemetry?.Complete(outcome, outcome == OperationOutcome.Committed ? rows : null, CleanupError is not null);
            finished.TrySetResult();
        }
    }

    /// <summary>Commit once and return the actual terminal result, without hiding an uncertain commit or cleanup failure.</summary>
    public async Task<ExecutionResult> CommitWithResultAsync(CancellationToken ct = default)
    {
        try
        {
            await CommitAsync(ct);
            return LastExecutionResult!;
        }
        catch (Exception ex)
        {
            // A rejected second/concurrent commit must not reuse an earlier terminal result.
            return ReferenceEquals(LastExecutionResult?.Exception, ex)
                ? LastExecutionResult!
                : ExecutionResult.FromException("UnitOfWork.Commit", ex, ct.IsCancellationRequested);
        }
    }

    // Session teardown may wait for an in-flight commit; direct DisposeAsync keeps its
    // existing fail-fast contract. Pending work is discarded atomically under the same gate.
    internal async ValueTask CloseForSessionAsync()
    {
        Task? pending;
        bool discarded = false;
        lock (_gate)
        {
            pending = _commitFinished?.Task;
            if (State == UnitOfWorkState.Pending)
            {
                _entries.Clear();
                _state = UnitOfWorkState.RolledBack;
                LastExecutionResult = ExecutionResult.FromOutcome("UnitOfWork.Rollback", OperationOutcome.RolledBack);
                discarded = true;
            }
        }
        if (discarded) PersistenceHooks.Complete(PersistenceInterceptor, new(_operation, OperationOutcome.RolledBack, null, null));
        if (pending is not null) await pending;
    }

    public ValueTask DisposeAsync()
    {
        bool discarded = false;
        lock (_gate)
        {
            if (State == UnitOfWorkState.Committing)
                throw new InvalidOperationException("Await commit before disposing the unit of work.");
            if (State == UnitOfWorkState.Pending)
            {
                _entries.Clear();
                _state = UnitOfWorkState.RolledBack;
                LastExecutionResult = ExecutionResult.FromOutcome("UnitOfWork.Rollback", OperationOutcome.RolledBack);
                discarded = true;
            }
        }
        if (discarded) PersistenceHooks.Complete(PersistenceInterceptor, new(_operation, OperationOutcome.RolledBack, null, null));
        return ValueTask.CompletedTask;
    }
}
