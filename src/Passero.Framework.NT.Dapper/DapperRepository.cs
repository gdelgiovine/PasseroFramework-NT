using System.Data;
using System.Data.Common;
using global::Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Passero.Framework.NT.Dapper;

public sealed class DapperRepositoryFactory(DatabaseOptions options) : IRepositoryFactory
{
    public IPasseroRepository<T> Create<T>() where T : class, new() => new DapperRepository<T>(options);
}

public sealed class DapperRepository<T> : IPasseroRepository<T> where T : class, new()
{
    private readonly DatabaseOptions _options;
    private readonly EntityMap<T> _map = EntityMap<T>.Instance;
    private readonly SqlDialect _dialect;
    public DapperRepository(DatabaseOptions options)
    {
        options.Validate();
        _options = options;
        _dialect = new(options.Provider);
    }
    private DbConnection CreateConnection() => _options.Provider switch
    {
        DatabaseProvider.SqlServer => new SqlConnection(_options.ConnectionString),
        DatabaseProvider.Oracle => new OracleConnection(_options.ConnectionString) { BindByName = true },
        DatabaseProvider.MySql => new MySqlConnection(_options.ConnectionString),
        DatabaseProvider.PostgreSql => new NpgsqlConnection(_options.ConnectionString),
        DatabaseProvider.Sqlite => new SqliteConnection(_options.ConnectionString),
        _ => throw new ArgumentOutOfRangeException()
    };
    public (string Sql, DynamicParameters Parameters) BuildQuery(QuerySpec query)
    {
        _map.ValidateQuery(query);
        var parameters = new DynamicParameters();
        var columns = string.Join(", ", _map.Properties.Select(p =>
            $"{_dialect.Quote(_map.Column(p))} AS {_dialect.Quote(p.Name)}"));
        var predicates = new List<string>();
        foreach (var filter in query.Filters ?? [])
        {
            var column = _dialect.Quote(_map.Column(_map.Property(filter.Property)));
            if (filter.Value is null) predicates.Add($"{column} IS NULL");
            else
            {
                string name = $"f{predicates.Count}";
                predicates.Add($"{column} = {_dialect.Parameter(name)}");
                parameters.Add(name, filter.Value);
            }
        }
        var where = predicates.Count == 0 ? "" : " WHERE " + string.Join(" AND ", predicates);
        parameters.Add("offset", query.Offset);
        parameters.Add("limit", query.Limit);
        return ($"SELECT {columns} FROM {Table}{where} ORDER BY {_dialect.Quote(_map.Column(_map.Key))} {_dialect.Paging}", parameters);
    }
    private string Table => _map.Schema is null ? _dialect.Quote(_map.Table) :
        $"{_dialect.Quote(_map.Schema)}.{_dialect.Quote(_map.Table)}";
    public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        var (sql, parameters) = BuildQuery(query);
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        return (await connection.QueryAsync<T>(new CommandDefinition(sql, parameters,
            commandTimeout: _options.CommandTimeout, cancellationToken: cancellationToken))).AsList();
    }
    public async Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default)
    {
        var batch = changes.Select(c => new Change<T>(c.Kind, _map.Clone(c.Item),
            c.Original is null ? null : _map.Clone(c.Original))).ToArray();
        foreach (var change in batch) _map.ValidateChange(change);
        if (batch.Length == 0) return;
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var change in batch)
        {
            var (sql, args) = BuildChange(change);
            var count = await connection.ExecuteAsync(new CommandDefinition(sql, args, tx,
                _options.CommandTimeout, cancellationToken: cancellationToken));
            if (count != 1) throw new DBConcurrencyException($"Expected one affected row, got {count}.");
        }
        await tx.CommitAsync(cancellationToken);
        // Until commit succeeds, disposing the transaction rolls back any partial batch.
    }
    private (string, DynamicParameters) BuildChange(Change<T> change)
    {
        var args = new DynamicParameters();
        var keyColumn = _dialect.Quote(_map.Column(_map.Key));
        var keyParameter = _dialect.Parameter("keyValue");
        if (change.Kind != ChangeKind.Insert) args.Add("keyValue", _map.Key.GetValue(change.Item));
        if (change.Kind == ChangeKind.Delete) return ($"DELETE FROM {Table} WHERE {keyColumn} = {keyParameter}", args);
        var properties = change.Kind == ChangeKind.Insert ? _map.Properties : _map.Writable;
        var columns = new List<string>();
        var values = new List<string>();
        for (int i = 0; i < properties.Count; i++)
        {
            var p = properties[i];
            var name = $"v{i}";
            columns.Add(_dialect.Quote(_map.Column(p)));
            values.Add(_dialect.Parameter(name));
            args.Add(name, p.GetValue(change.Item));
        }
        if (change.Kind == ChangeKind.Insert)
            return ($"INSERT INTO {Table} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)})", args);
        var pairs = columns.Zip(values, (column, value) => $"{column} = {value}");
        return ($"UPDATE {Table} SET {string.Join(", ", pairs)} WHERE {keyColumn} = {keyParameter}", args);
    }
}
