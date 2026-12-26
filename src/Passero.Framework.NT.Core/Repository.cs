namespace Passero.Framework.NT;

public enum DatabaseProvider { SqlServer, Oracle, MySql, PostgreSql, Sqlite }
public enum OrmEngine { Dapper, EntityFrameworkCore }
public enum ChangeKind { Insert, Update, Delete }
public sealed record Filter(string Property, object? Value);
public sealed record QuerySpec(int Offset = 0, int Limit = 100, IReadOnlyList<Filter>? Filters = null);
public sealed record Change<T>(ChangeKind Kind, T Item, T? Original = null) where T : class;

/// <summary>Stateless persistence; each ApplyAsync call is an atomic transaction.</summary>
public interface IPasseroRepository<T> where T : class, new()
{
    Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default);
    Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default);
}
public interface IRepositoryFactory
{
    IPasseroRepository<T> Create<T>() where T : class, new();
}
public sealed record DatabaseOptions(DatabaseProvider Provider, string ConnectionString, int CommandTimeout = 30)
{
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ConnectionString);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(CommandTimeout);
        if (!Enum.IsDefined(Provider)) throw new ArgumentOutOfRangeException(nameof(Provider));
    }
}
