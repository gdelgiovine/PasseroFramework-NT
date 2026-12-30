namespace Passero.Framework.NT;

public enum DatabaseProvider { SqlServer, Oracle, MySql, PostgreSql, Sqlite }
public enum OrmEngine { Dapper, EntityFrameworkCore }
public enum ChangeKind { Insert, Update, Delete }
public enum UpdateMode { AllWritable, ChangedColumns }
public enum FilterOperator { Equal, NotEqual, GreaterThan, GreaterOrEqual, LessThan, LessOrEqual, Like, In, Between, IsNull, IsNotNull, Contains, StartsWith, EndsWith }
public enum FilterMatch { All, Any }
public sealed record Filter(string Property, object? Value, FilterOperator Operator = FilterOperator.Equal);
public sealed record Sort(string Property, bool Descending = false);
public sealed record QuerySpec(int Offset = 0, int Limit = 100, IReadOnlyList<Filter>? Filters = null,
    IReadOnlyList<Sort>? Sorts = null, FilterMatch Match = FilterMatch.All)
{
    public Criterion? Criteria { get; init; }
    public KeysetPage? Keyset { get; init; }
    public bool UsesAdvancedCriteria => Criteria is not null || Keyset is not null ||
        (Filters?.Any(f => (int)f.Operator >= (int)FilterOperator.Like) ?? false);
}
public sealed record Change<T>(ChangeKind Kind, T Item, T? Original = null) where T : class
{
    public UpdateMode UpdateMode { get; init; }
}

/// <summary>Detached edit of one loaded row. Original must correspond to the committed ViewModel shadow.</summary>
public sealed record BatchEdit<T>(int Position, T Original, T Item) where T : class;


/// <summary>Stateless persistence; each Apply call is an atomic transaction.</summary>
public interface IPasseroRepository<T> where T : class, new()
{
    Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default);
    Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default);
    /// <summary>Returns committed values in input order, including framework-managed versions and generated keys.</summary>
    async Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default)
    {
        if (changes.Any(c => c.UpdateMode != UpdateMode.AllWritable))
            throw new NotSupportedException("Repository must implement changed-column updates and committed-value propagation.");
        if (EntityMap<T>.Instance.Version is not null || EntityMap<T>.Instance.Identity is not null || EntityMap<T>.Instance.RequiresRefresh)
            throw new NotSupportedException("Repository must implement committed-value propagation.");
        await ApplyAsync(changes, cancellationToken);
        return changes.Select(c => EntityMap<T>.Instance.Clone(c.Item)).ToArray();
    }
}
/// <summary>Atomic changed-column UPDATEs returning full committed rows in input order.</summary>
public interface IPartialUpdateRepository<T> : IPasseroRepository<T> where T : class, new()
{
    Task<IReadOnlyList<T>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<T>> changes,
        CancellationToken cancellationToken = default);
}

/// <summary>Opt-in mixed insert/update/delete transaction returning one value per input,
/// including deletes, with changed-column updates and committed generated values.</summary>
public interface ICollectionChangeRepository<T> : IPartialUpdateRepository<T> where T : class, new() { }

public interface IRepositoryFactory
{
    IPasseroRepository<T> Create<T>() where T : class, new();
}
public sealed record DatabaseOptions(DatabaseProvider Provider, string ConnectionString, int CommandTimeout = 30)
{
    public IPersistenceInterceptor? PersistenceInterceptor { get; init; }
    /// <summary>Trusted host opt-in. Null retains the legacy unprotected mode.</summary>
    public DataAuthorization? Authorization { get; init; }
    public override string ToString() => $"DatabaseOptions {{ Provider = {Provider}, CommandTimeout = {CommandTimeout}, ConnectionString = [redacted] }}";
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ConnectionString);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(CommandTimeout);
        if (!Enum.IsDefined(Provider)) throw new ArgumentOutOfRangeException(nameof(Provider));
    }
}

