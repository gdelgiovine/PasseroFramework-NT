using System.Linq.Expressions;

namespace Passero.Framework.NT;

public enum QbeResultMode
{
    BoundControls = 0, SingleRowSQLQuery = 1, AllRowsSQLQuery = 2,
    MultipleRowsSQLQuery = 3, MultipleRowsItems = 4, SingleRowItem = 5, AllRowsItems = 6
}

public sealed record QbeResult<T>(QbeResultMode Mode, IReadOnlyList<T> Rows, QuerySpec? Query,
    bool TargetApplied, Exception? CallbackError = null) where T : class, new();

public sealed class QbePropertyMapping<TSource, TTarget> where TSource : class, new() where TTarget : class, new()
{
    internal IEntityMember<TTarget> Member { get; }
    internal Func<TSource, object?> Read { get; }

    private QbePropertyMapping(IEntityMember<TTarget> member, Func<TSource, object?> read)
    { Member = member; Read = read; }

    public static QbePropertyMapping<TSource, TTarget> Create<TValue>(Func<TSource, TValue> source,
        Expression<Func<TTarget, TValue>> target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Body is not MemberExpression property || property.Expression != target.Parameters[0])
            throw new ArgumentException("Select a direct mapped target property.", nameof(target));
        var member = EntityRuntime<TTarget>.Resolve().Member(property.Member.Name);
        if (member.ValueType != typeof(TValue)) throw new ArgumentException("Target type mismatch.", nameof(target));
        return new(member, row => source(row));
    }
}

public sealed class QbeTargetMapping<TSource, TTarget> where TSource : class, new() where TTarget : class, new()
{
    private readonly QbePropertyMapping<TSource, TTarget>[] _members;

    public QbeTargetMapping(params QbePropertyMapping<TSource, TTarget>[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        if (members.Length == 0 || members.Any(m => m is null) ||
            members.Select(m => m.Member.Name).Distinct(StringComparer.Ordinal).Count() != members.Length)
            throw new ArgumentException("Specify distinct target properties.", nameof(members));
        _members = members.ToArray();
    }

    public QuerySpec BuildQuery(IReadOnlyList<TSource> rows, QuerySpec? scope = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) throw new ArgumentException("No rows to map.", nameof(rows));
        if (rows.Count > 100 || (long)rows.Count * _members.Length > 399)
            throw new ArgumentException("Mapped selection exceeds the supported query complexity.", nameof(rows));
        scope ??= new QuerySpec(Limit: 1000);
        if (scope.Offset != 0 || scope.Keyset is not null)
            throw new ArgumentException("Target scope must start on the first page.", nameof(scope));
        var selected = _members.Length == 1
            ? Criterion.Any(rows.Select(row => Criterion.Where(_members[0].Member.Name, _members[0].Read(row))).ToArray())
            : Criterion.Any(rows.Select(row => Criterion.All(_members.Select(m =>
                Criterion.Where(m.Member.Name, m.Read(row))).ToArray())).ToArray());
        var query = scope with { Criteria = scope.Criteria is null ? selected : Criterion.All(scope.Criteria, selected) };
        _ = QueryCompiler<TTarget>.ForEntity(query, EntityRuntime<TTarget>.Resolve());
        return query;
    }

    internal void Edit(TSource source, TTarget target)
    {
        if (_members.Any(m => m.Member.IsIdentity || m.Member.IsComputed || m.Member.IsConcurrencyToken))
            throw new InvalidOperationException("Generated and concurrency properties cannot be edited by a lookup.");
        foreach (var m in _members) m.Member.SetValue(target, m.Read(source));
    }
}

/// <summary>Explicit destination for a query reload or a bound-control lookup, independent of UI platform.</summary>
public sealed class QbeResultTarget<T> where T : class, new()
{
    internal bool IsQuery { get; }
    internal Func<IReadOnlyList<T>, CancellationToken, Task<(QuerySpec? Query, ExecutionResult Result)>> Apply { get; }

    private QbeResultTarget(bool isQuery,
        Func<IReadOnlyList<T>, CancellationToken, Task<(QuerySpec? Query, ExecutionResult Result)>> apply)
    { IsQuery = isQuery; Apply = apply; }

    public static QbeResultTarget<T> ForQuery<TTarget>(ViewModel<TTarget> target, QbeTargetMapping<T, TTarget> mapping,
        QuerySpec? scope = null, Action? flushEditors = null, Func<bool>? canApply = null) where TTarget : class, new()
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(mapping);
        void Check()
        {
            ObjectDisposedException.ThrowIf(target.IsDisposed, target);
            if (!target.CanAccess(DataOperation.Read)) throw new PasseroAuthorizationException();
            if (target.IsBusy || target.IsDirty || target.RequiresReconciliation || target.IsReadOnlyQuery || canApply?.Invoke() == false)
                throw new InvalidOperationException("Resolve pending edits or operations before applying a search.");
        }
        return new(true, async (rows, ct) =>
        {
            Check();
            var query = mapping.BuildQuery(rows, scope);
            flushEditors?.Invoke();
            Check();
            ct.ThrowIfCancellationRequested();
            return (query, await target.LoadWithResultAsync(query, ct));
        });
    }

    public static QbeResultTarget<T> ForEdit<TTarget>(ViewModel<TTarget> target, TTarget expectedItem,
        QbeTargetMapping<T, TTarget> mapping, Action? flushEditors = null, Func<bool>? canApply = null) where TTarget : class, new()
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(expectedItem);
        ArgumentNullException.ThrowIfNull(mapping);
        void Check()
        {
            ObjectDisposedException.ThrowIf(target.IsDisposed, target);
            if (!target.CanAccess(target.AddNewState ? DataOperation.Insert : DataOperation.Update))
                throw new PasseroAuthorizationException();
            if (target.IsBusy || target.RequiresReconciliation || target.IsReadOnlyQuery ||
                !ReferenceEquals(target.ModelItem, expectedItem) || canApply?.Invoke() == false)
                throw new InvalidOperationException("The destination editor is unavailable or stale.");
        }
        return new(false, (rows, ct) =>
        {
            Check();
            flushEditors?.Invoke();
            Check();
            ct.ThrowIfCancellationRequested();
            target.EditCurrent(expectedItem, candidate => mapping.Edit(rows.Single(), candidate));
            return Task.FromResult<(QuerySpec?, ExecutionResult)>((null, target.LastExecutionResult!));
        });
    }

    public static QbeResultTarget<T> ForControls(Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        return new(false, (rows, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            apply(rows.Single());
            return Task.FromResult<(QuerySpec?, ExecutionResult)>((null,
                ExecutionResult.FromOutcome("QBE.BoundControls", OperationOutcome.Succeeded)));
        });
    }
}
