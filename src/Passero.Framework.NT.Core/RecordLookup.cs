namespace Passero.Framework.NT;

public enum LookupOutcome { EmptyKey, NotFound, Found, Ambiguous }
public sealed record LookupResult<T>(LookupOutcome Outcome, T? Item) where T : class;

/// <summary>Portable exact-match lookup. The repository is borrowed and enforces its normal
/// authorization and scope. Empty keys never execute a query; multiple matches never select
/// an arbitrary row. Callers own the input/editor mapping and repository lifetime.</summary>
public sealed class RecordLookup<T> where T : class, new()
{
    private readonly IPasseroRepository<T> _repository;
    private readonly IEntityMetadata<T> _metadata;

    public RecordLookup(IPasseroRepository<T> repository, IEntityMetadata<T>? metadata = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _metadata = metadata ?? EntityRuntime<T>.Resolve();
    }

    public Task<LookupResult<T>> FindAsync(string property, object? value, CancellationToken ct = default)
        => FindAsync([new Filter(property, value)], ct);

    public Task<LookupResult<T>> FindAsync(IReadOnlyList<Filter> key, CancellationToken ct = default)
        => FindCoreAsync(key, null, ct);

    public Task<LookupResult<T>> FindScopedAsync(IReadOnlyList<Filter> key, QuerySpec scope, CancellationToken ct = default)
        => FindCoreAsync(key, scope ?? throw new ArgumentNullException(nameof(scope)), ct);

    private async Task<LookupResult<T>> FindCoreAsync(IReadOnlyList<Filter> key, QuerySpec? scope, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);
        ct.ThrowIfCancellationRequested();
        if (key.Count == 0) throw new ArgumentException("At least one lookup member is required.", nameof(key));
        var filters = key.ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal);
        bool empty = false;
        foreach (var filter in filters)
        {
            ArgumentNullException.ThrowIfNull(filter);
            var member = _metadata.Member(filter.Property);
            if (filter.Operator != FilterOperator.Equal || !names.Add(member.Name))
                throw new ArgumentException("Lookup members must be distinct equality filters.", nameof(key));
            var value = filter.Value;
            if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) { empty = true; continue; }
            var type = Nullable.GetUnderlyingType(member.ValueType) ?? member.ValueType;
            if (!type.IsInstanceOfType(value))
                throw new ArgumentException($"Lookup value does not match member '{member.Name}'.", nameof(key));
        }
        if (empty) return new(LookupOutcome.EmptyKey, null);
        CheckAuthorization();
        if (scope is not null && (scope.Offset != 0 || scope.Keyset is not null))
            throw new ArgumentException("Lookup scope must start on the first page.", nameof(scope));
        Criterion? fixedCriteria = scope?.Criteria;
        if (scope?.Filters is { Count: > 0 } fixedFilters)
        {
            var group = new CriterionGroup(scope.Match, fixedFilters.Select(f => (Criterion)new FilterCriterion(f)).ToArray());
            fixedCriteria = fixedCriteria is null ? group : Criterion.All(group, fixedCriteria);
        }
        var query = (scope ?? new QuerySpec()) with
        {
            Limit = 2, Match = FilterMatch.All, Filters = filters, Criteria = fixedCriteria
        };
        var rows = await _repository.QueryAsync(query, ct);
        ct.ThrowIfCancellationRequested();
        CheckAuthorization();
        return rows.Count switch
        {
            0 => new(LookupOutcome.NotFound, null),
            1 => new(LookupOutcome.Found, rows[0]),
            _ => new(LookupOutcome.Ambiguous, null)
        };
    }

    private void CheckAuthorization()
    {
        if (_repository is IRepositoryAuthorization auth && !auth.CanAccess(DataOperation.Read))
            throw new PasseroAuthorizationException();
    }
}
