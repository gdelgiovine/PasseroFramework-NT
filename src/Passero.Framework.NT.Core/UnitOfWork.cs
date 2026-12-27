namespace Passero.Framework.NT;

public enum UnitOfWorkState
{
    Pending, Committing, Committed, RolledBack, Failed, CommitOutcomeUnknown
}

public interface IUnitOfWorkFactory : IRepositoryFactory
{
    UnitOfWork CreateUnitOfWork();
}

/// <summary>Access to detached results only after the entire unit commits.</summary>
public sealed class UnitOfWorkResult<T> where T : class, new()
{
    private readonly UnitOfWork _owner;
    private readonly IEntityRuntime<T> _metadata;
    private T[]? _staged;

    internal UnitOfWorkResult(UnitOfWork owner, IEntityRuntime<T> metadata)
    {
        _owner = owner;
        _metadata = metadata;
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

    internal void Discard() => _staged = null;
}

/// <summary>
/// Single-use, ordered, multi-model persistence. All operations execute within
/// one provider-owned transaction. No implicit retry, no provisional results.
/// </summary>
public abstract class UnitOfWork : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly List<IEntry> _entries = [];
    private volatile UnitOfWorkState _state = UnitOfWorkState.Pending;
    public UnitOfWorkState State => _state;
    public Exception? Failure { get; private set; }
    /// <summary>Rollback/disposal failure, if any; never hides the primary failure or changes a known commit.</summary>
    public Exception? CleanupError { get; private set; }

    protected interface IUnitOfWorkTransaction : IAsyncDisposable
    {
        Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new();
        Task CommitAsync(CancellationToken ct);
        Task RollbackAsync(CancellationToken ct);
    }

    protected abstract Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);

    private interface IEntry
    {
        Task ExecuteAsync(IUnitOfWorkTransaction transaction, CancellationToken ct);
        void Discard();
    }

    private sealed class Entry<T>(Change<T>[] changes, UnitOfWorkResult<T> result) : IEntry where T : class, new()
    {
        public async Task ExecuteAsync(IUnitOfWorkTransaction transaction, CancellationToken ct) =>
            result.Stage(await transaction.ApplyAsync(changes, ct), changes.Length);
        public void Discard() => result.Discard();
    }

    /// <summary>Queue a batch of one model; capture independent input and original snapshots immediately.</summary>
    public UnitOfWorkResult<T> Enqueue<T>(IReadOnlyList<Change<T>> changes) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(changes);
        lock (_gate)
        {
            RequirePending();
            if (changes.Count == 0) throw new ArgumentException("Queue at least one change.", nameof(changes));
            var metadata = EntityRuntime<T>.Resolve();
            var snapshots = changes.Select(c =>
            {
                ArgumentNullException.ThrowIfNull(c);
                ArgumentNullException.ThrowIfNull(c.Item);
                return c with { Item = metadata.Clone(c.Item), Original = c.Original is null ? null : metadata.Clone(c.Original) };
            }).ToArray();
            var handle = new UnitOfWorkResult<T>(this, metadata);
            _entries.Add(new Entry<T>(snapshots, handle));
            return handle;
        }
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
        }
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            RequirePending();
            _state = UnitOfWorkState.Committing;
        }

        IUnitOfWorkTransaction? transaction = null;
        bool commitStarted = false;
        try
        {
            ct.ThrowIfCancellationRequested();
            if (_entries.Count != 0)
            {
                transaction = await BeginTransactionAsync(ct);
                foreach (var entry in _entries)
                {
                    ct.ThrowIfCancellationRequested();
                    await entry.ExecuteAsync(transaction, ct);
                }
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
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (State == UnitOfWorkState.Committing)
                throw new InvalidOperationException("Await commit before disposing the unit of work.");
            if (State == UnitOfWorkState.Pending)
            {
                _entries.Clear();
                _state = UnitOfWorkState.RolledBack;
            }
        }
        return ValueTask.CompletedTask;
    }
}
