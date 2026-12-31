namespace Passero.Framework.NT;

public partial class ViewModel<T> where T : class, new()
{
    /// <summary>Result-based counterparts of existing commands. Legacy methods keep throwing.</summary>
    public Task<ExecutionResult> LoadWithResultAsync(QuerySpec? query = null, CancellationToken ct = default) =>
        ExecuteResultAsync("Load", () => LoadAsync(query, ct), ct);

    public Task<ExecutionResult> LoadSqlWithResultAsync(SqlQuerySpec query, CancellationToken ct = default) =>
        ExecuteResultAsync("LoadSql", () => LoadSqlAsync(query, ct), ct);

    public Task<ExecutionResult> ReloadWithResultAsync(CancellationToken ct = default) =>
        ExecuteResultAsync("Reload", () => ReloadAsync(ct), ct);

    public Task<ExecutionResult> ReconcileWithResultAsync(CancellationToken ct = default) =>
        ExecuteResultAsync("Reconcile", () => ReconcileAsync(ct), ct);

    public Task<ExecutionResult> SaveWithResultAsync(CancellationToken ct = default) =>
        ExecuteResultAsync("Save", () => SaveAsync(ct), ct);

    public Task<ExecutionResult> DeleteWithResultAsync(CancellationToken ct = default) =>
        ExecuteResultAsync("Delete", () => DeleteAsync(ct), ct);

    public Task<ExecutionResult<int>> SaveBatchWithResultAsync(IReadOnlyList<BatchEdit<T>> edits, CancellationToken ct = default) =>
        ExecuteCountResultAsync("SaveBatch", () => SaveBatchAsync(edits, ct), ct);

    public Task<ExecutionResult<int>> SaveCollectionWithResultAsync(CancellationToken ct = default) =>
        ExecuteCountResultAsync("SaveCollection", () => SaveCollectionAsync(ct), ct);

    public Task<ExecutionResult> ExecuteWithResultAsync(ViewModelCommand command, CancellationToken ct = default) =>
        ExecuteResultAsync(command.ToString(), () => ExecuteAsync(command, ct), ct, command == ViewModelCommand.CancelOperation);

    private async Task<IReadOnlyList<T>> ApplyWithNativeResultAsync(IReadOnlyList<Change<T>> changes,
        CancellationToken ct, bool changedOnly = false)
    {
        if (Repository is IExecutionResultRepository<T> native)
        {
            var result = changedOnly
                ? await ((IPartialUpdateRepository<T>)Repository).ApplyChangedWithResultAsync(changes, ct)
                : await native.ApplyAndReturnWithResultAsync(changes, ct);
            _persistenceResult = result;
            result.ThrowIfFailed();
            return result.Value!;
        }
        return changedOnly
            ? await ((IPartialUpdateRepository<T>)Repository).ApplyChangedAndReturnAsync(changes, ct)
            : await Repository.ApplyAndReturnAsync(changes, ct);
    }

    private async Task<ExecutionResult> ExecuteResultAsync(string name, Func<Task> action, CancellationToken ct, bool cancellationRequest = false)
    {
        var before = LastExecutionResult;
        var context = "ViewModel." + name;
        try
        {
            await action();
            // CancelOperation requests cancellation; it does not finish the pending operation.
            return cancellationRequest || ReferenceEquals(before, LastExecutionResult)
                ? ExecutionResult.FromOutcome(context, OperationOutcome.NoOp)
                : LastExecutionResult!;
        }
        catch (Exception ex)
        {
            // Preflight rejection must never replace or report the result of a running operation.
            return !ReferenceEquals(before, LastExecutionResult) && ReferenceEquals(LastExecutionResult?.Exception, ex)
                ? LastExecutionResult!
                : ExecutionResult.FromException(context, ex, ct.IsCancellationRequested);
        }
    }

    private async Task<ExecutionResult<int>> ExecuteCountResultAsync(string name, Func<Task<int>> action, CancellationToken ct)
    {
        int count = 0;
        var result = await ExecuteResultAsync(name, async () => { count = await action(); }, ct);
        return result.Success ? ExecutionResult<int>.WithValue(result, count) : ExecutionResult<int>.WithoutValue(result);
    }
}
