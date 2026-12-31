namespace Passero.Framework.NT;

/// <summary>Optional native write-result capability. It preserves the actual transaction and cleanup outcome.</summary>
public interface IExecutionResultRepository<T> : IPasseroRepository<T> where T : class, new()
{
    Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync(IReadOnlyList<Change<T>> changes,
        CancellationToken cancellationToken = default);
}

/// <summary>Opt-in result APIs for native and custom repositories; existing throwing methods are unchanged.</summary>
public static class RepositoryExecutionResults
{
    public static Task<ExecutionResult<IReadOnlyList<T>>> QueryWithResultAsync<T>(this IPasseroRepository<T> repository,
        QuerySpec query, CancellationToken ct = default) where T : class, new() =>
        ExecutionResult.CaptureAsync("Repository.Query", () => repository.QueryAsync(query, ct), ct);

    public static Task<ExecutionResult<IReadOnlyList<T>>> QuerySqlWithResultAsync<T>(this ISqlQueryRepository<T> repository,
        SqlQuerySpec query, CancellationToken ct = default) where T : class, new() =>
        ExecutionResult.CaptureAsync("Repository.QuerySql", () => repository.QuerySqlAsync(query, ct), ct);

    public static async Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync<T>(this IPasseroRepository<T> repository,
        IReadOnlyList<Change<T>> changes, CancellationToken ct = default) where T : class, new()
    {
        try
        {
            if (repository is IExecutionResultRepository<T> native)
                return await native.ApplyAndReturnWithResultAsync(changes, ct);
            return await ExecutionResult.CaptureAsync("Repository.ApplyAndReturn", () => repository.ApplyAndReturnAsync(changes, ct), ct,
                changes.Count == 0 ? OperationOutcome.NoOp : OperationOutcome.Committed);
        }
        catch (Exception ex) { return ExecutionResult<IReadOnlyList<T>>.WithoutValue(ExecutionResult.FromException("Repository.ApplyAndReturn", ex, ct.IsCancellationRequested)); }
    }

    public static async Task<ExecutionResult> ApplyWithResultAsync<T>(this IPasseroRepository<T> repository,
        IReadOnlyList<Change<T>> changes, CancellationToken ct = default) where T : class, new()
    {
        try
        {
            if (repository is IExecutionResultRepository<T> native)
                return await native.ApplyAndReturnWithResultAsync(changes, ct);
            var outcome = changes.Count == 0 ? OperationOutcome.NoOp : OperationOutcome.Committed;
            await repository.ApplyAsync(changes, ct);
            return ExecutionResult.FromOutcome("Repository.Apply", outcome);
        }
        catch (Exception ex) { return ExecutionResult.FromException("Repository.Apply", ex, ct.IsCancellationRequested); }
    }

    public static async Task<ExecutionResult<IReadOnlyList<T>>> ApplyChangedWithResultAsync<T>(this IPartialUpdateRepository<T> repository,
        IReadOnlyList<Change<T>> changes, CancellationToken ct = default) where T : class, new()
    {
        try
        {
            if (repository is IExecutionResultRepository<T> native)
            {
                ArgumentNullException.ThrowIfNull(changes);
                if (changes.Any(c => c.Kind != ChangeKind.Update))
                    throw new ArgumentException("Only UPDATE is supported in a changed-column batch.", nameof(changes));
                return await native.ApplyAndReturnWithResultAsync(changes.Select(c => c with { UpdateMode = UpdateMode.ChangedColumns }).ToArray(), ct);
            }
            return await ExecutionResult.CaptureAsync("Repository.ApplyChanged", () => repository.ApplyChangedAndReturnAsync(changes, ct), ct,
                changes.Count == 0 ? OperationOutcome.NoOp : OperationOutcome.Committed);
        }
        catch (Exception ex) { return ExecutionResult<IReadOnlyList<T>>.WithoutValue(ExecutionResult.FromException("Repository.ApplyChanged", ex, ct.IsCancellationRequested)); }
    }

    internal static async Task<ExecutionResult<IReadOnlyList<T>>> CaptureWriteAsync<T>(IReadOnlyList<Change<T>> changes,
        Func<Action<PersistenceCompletion>, Task<IReadOnlyList<T>>> write, CancellationToken ct) where T : class, new()
    {
        const string context = "Repository.ApplyAndReturn";
        PersistenceCompletion? completion = null;
        try
        {
            var value = await write(c => completion = c);
            return ExecutionResult<IReadOnlyList<T>>.WithValue(context, completion?.Outcome ?? OperationOutcome.NoOp, value, completion?.CleanupError);
        }
        catch (Exception ex)
        {
            var outcome = completion?.Outcome ?? ExecutionResult.OutcomeFor(ex, ct.IsCancellationRequested);
            var kind = outcome == OperationOutcome.RolledBack && ex is OperationCanceledException && ct.IsCancellationRequested
                ? ExecutionErrorKind.Canceled : (ExecutionErrorKind?)null;
            return ExecutionResult<IReadOnlyList<T>>.WithoutValue(ExecutionResult.FromOutcome(context, outcome, ex, completion?.CleanupError, kind));
        }
    }
}
