namespace Passero.Framework.NT;

public enum ViewModelTransition { Load, Reload, Move, AddNew, Edit, Undo, Save, Delete, SaveBatch, Clear, BeginCollection, EndCollection, SaveCollection, RestoreCollectionRow }
public enum OperationOutcome { None, NoOp, Succeeded, Vetoed, Canceled, Failed, Committed, RolledBack, CommitOutcomeUnknown, CommittedNeedsReload, RollbackFailed }

public sealed class TransitionRequestEventArgs(ViewModelTransition transition, int? targetPosition = null) : EventArgs
{
    public ViewModelTransition Transition { get; } = transition;
    public int? TargetPosition { get; } = targetPosition;
    // A later subscriber cannot undo an earlier veto.
    public bool IsVetoed { get; private set; }
    public void Veto() => IsVetoed = true;
}

public sealed class TransitionFinishedEventArgs(ViewModelTransition transition, OperationOutcome outcome, Exception? error) : EventArgs
{
    public ViewModelTransition Transition { get; } = transition;
    public OperationOutcome Outcome { get; } = outcome;
    public Exception? Error { get; } = error;
    public ExecutionResult? ExecutionResult { get; init; }
}

public sealed class CommitOutcomeUnknownException(Exception inner)
    : InvalidOperationException("Commit was attempted but its outcome is unknown. Reconcile persisted state before retrying.", inner) { }
public sealed class RollbackFailedException(Exception inner, Exception cleanup)
    : InvalidOperationException("Rollback failed. Reconcile persisted state before retrying.", inner)
{
    public Exception CleanupError { get; } = cleanup;
}
public sealed class CommittedPublicationException(Exception inner)
    : InvalidOperationException("Persistence committed, but local publication failed. Reload before retrying.", inner) { }

public sealed record PersistenceOperation(Guid Id, bool IsUnitOfWork);
public sealed record PersistenceCompletion(PersistenceOperation Operation, OperationOutcome Outcome, Exception? Error, Exception? CleanupError);

/// <summary>Trusted, per-factory write hooks. BeforeWrite receives detached copies, never the tracked buffers.
/// Throw to reject a write before commit. Completed is observational; exceptions cannot change the transaction outcome.</summary>
public interface IPersistenceInterceptor
{
    ValueTask BeforeWriteAsync<T>(PersistenceOperation operation, IReadOnlyList<Change<T>> changes, CancellationToken ct)
        where T : class, new() => ValueTask.CompletedTask;
    ValueTask AfterValidationAsync<T>(PersistenceOperation operation, int changeCount, CancellationToken ct)
        where T : class, new() => ValueTask.CompletedTask;
    ValueTask BeforeCommitAsync(PersistenceOperation operation, CancellationToken ct) => ValueTask.CompletedTask;
    void Completed(PersistenceCompletion completion) { }
    void ObserverFailed(PersistenceCompletion completion, Exception error) { }
}

internal static class PersistenceHooks
{
    internal static async ValueTask BeforeWriteAsync<T>(IPersistenceInterceptor? interceptor, PersistenceOperation operation,
        IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new()
    {
        if (interceptor is null) return;
        var map = EntityRuntime<T>.Resolve();
        var copies = changes.Select(c => c with { Item = map.Clone(c.Item), Original = c.Original is null ? null : map.Clone(c.Original) }).ToArray();
        await interceptor.BeforeWriteAsync(operation, Array.AsReadOnly(copies), ct);
    }

    internal static void Complete(IPersistenceInterceptor? interceptor, PersistenceCompletion completion)
    {
        try { interceptor?.Completed(completion); }
        catch (Exception ex) { try { interceptor?.ObserverFailed(completion, ex); } catch { } }
    }
}

/// <summary>Shared standalone boundary; provider supplies storage operations and owns acquisition failure cleanup.</summary>
internal sealed record StandaloneTransaction<T>(
    Func<CancellationToken, Task<IReadOnlyList<T>>> Write,
    Func<CancellationToken, Task> Commit,
    Func<CancellationToken, Task> Rollback,
    Func<ValueTask> Dispose, Action? RecheckAuthorization = null) where T : class, new();

internal static class StandalonePersistence
{
    internal static async Task<IReadOnlyList<T>> ExecuteAsync<T>(
        IPersistenceInterceptor? interceptor, IReadOnlyList<Change<T>> changes,
        Func<IReadOnlyList<Change<T>>, Change<T>[]> prepare,
        Func<Change<T>[], CancellationToken, Task<StandaloneTransaction<T>>> begin, CancellationToken ct, OrmEngine? engine = null, Action<PersistenceCompletion>? capture = null) where T : class, new()
    {
        var operation = new PersistenceOperation(Guid.NewGuid(), false);
        var telemetry = PasseroTelemetry.Start("persistence", "write", engine, operation.Id);
        var outcome = OperationOutcome.Failed;
        Exception? error = null, cleanup = null;
        StandaloneTransaction<T>? tx = null;
        bool attempted = false;
        int committedRows = 0;
        try
        {
            ct.ThrowIfCancellationRequested();
            // Capture caller-owned values before awaiting an application interceptor.
            var snapshots = changes;
            if (interceptor is not null)
            {
                var map = EntityRuntime<T>.Resolve();
                snapshots = changes.Select(c => c with { Item = map.Clone(c.Item), Original = c.Original is null ? null : map.Clone(c.Original) }).ToArray();
            }
            await PersistenceHooks.BeforeWriteAsync(interceptor, operation, snapshots, ct);
            ct.ThrowIfCancellationRequested();
            var prepared = prepare(snapshots);
            committedRows = prepared.Length;
            if (interceptor is not null) await interceptor.AfterValidationAsync<T>(operation, prepared.Length, ct);
            ct.ThrowIfCancellationRequested();
            tx = await begin(prepared, ct);
            var results = await tx.Write(ct);
            if (interceptor is not null) await interceptor.BeforeCommitAsync(operation, ct);
            tx.RecheckAuthorization?.Invoke();
            ct.ThrowIfCancellationRequested();
            attempted = true;
            await tx.Commit(CancellationToken.None);
            outcome = OperationOutcome.Committed;
            return results;
        }
        catch (Exception ex)
        {
            error = ex;
            if (tx is not null)
            {
                try { await tx.Rollback(CancellationToken.None); }
                catch (Exception rollback) { cleanup = rollback; }
            }
            if (attempted)
            {
                outcome = OperationOutcome.CommitOutcomeUnknown;
                throw new CommitOutcomeUnknownException(ex);
            }
            if (cleanup is not null)
            {
                outcome = OperationOutcome.RollbackFailed;
                throw new RollbackFailedException(ex, cleanup);
            }
            outcome = tx is not null ? OperationOutcome.RolledBack :
                ex is OperationCanceledException && ct.IsCancellationRequested ? OperationOutcome.Canceled : OperationOutcome.Failed;
            throw;
        }
        finally
        {
            if (tx is not null)
            {
                try { await tx.Dispose(); }
                catch (Exception ex) { cleanup = cleanup is null ? ex : new AggregateException(cleanup, ex); }
            }
            var completion = new PersistenceCompletion(operation, outcome, error, cleanup);
            PersistenceHooks.Complete(interceptor, completion);
            capture?.Invoke(completion);
            telemetry?.Complete(outcome, outcome == OperationOutcome.Committed ? committedRows : null, cleanup is not null);
        }
    }
}

