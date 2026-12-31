using System.Data;
using System.Data.Common;
using global::Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Passero.Framework.NT.Dapper;

public sealed class DapperRepositoryFactory(DatabaseOptions options) : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAuthorizationBoundFactory
{
    public PasseroSessionContext? AuthorizationIdentity => options.Authorization?.Identity;
    public IPasseroRepository<T> Create<T>() where T : class, new() => new DapperRepository<T>(options);
    public UnitOfWork CreateUnitOfWork() => new DapperUnitOfWork(options);
    public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new() => new DapperSqlQueryRepository<T>(options);
}

public sealed class DapperRepository<T> : ICollectionChangeRepository<T>, IExecutionResultRepository<T>, ISqlQueryRepository<T>, IRepositoryMemberAuthorization where T : class, new()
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
    public bool CanAccess(DataOperation operation) => _options.Authorization?.CanAccess<T>(operation) ?? true;
    public bool CanWriteMember(DataOperation operation, string member) => _options.Authorization?.CanWriteMember<T>(operation, member) ?? true;
    private DbConnection CreateConnection() => CreateConnection(_options);
    internal static DbConnection CreateConnection(DatabaseOptions options) => DapperConnectionFactory.Create(options);
    public (string Sql, DynamicParameters Parameters) BuildQuery(QuerySpec query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (_options.Authorization is { } security) query = security.Restrict<T>(query);
        if (query.UsesAdvancedCriteria) return BuildAdvancedQuery(query);
        _map.ValidateQuery(query);
        var parameters = new DynamicParameters();
        var columns = SelectColumns;
        var predicates = new List<string>();
        foreach (var filter in query.Filters ?? [])
        {
            var column = _dialect.Quote(_map.Column(_map.Property(filter.Property)));
            if (filter.Value is null)
                predicates.Add($"{column} IS {(filter.Operator == FilterOperator.NotEqual ? "NOT " : "")}NULL");
            else
            {
                string name = $"f{predicates.Count}";
                var op = filter.Operator switch
                {
                    FilterOperator.Equal => "=", FilterOperator.NotEqual => "<>",
                    FilterOperator.GreaterThan => ">", FilterOperator.GreaterOrEqual => ">=",
                    FilterOperator.LessThan => "<", FilterOperator.LessOrEqual => "<=",
                    _ => throw new ArgumentOutOfRangeException()
                };
                string predicate = $"{column} {op} {_dialect.Parameter(name)}";
                var type = _map.Property(filter.Property).PropertyType;
                if (filter.Operator == FilterOperator.NotEqual && (!type.IsValueType || Nullable.GetUnderlyingType(type) is not null))
                    predicate = $"({predicate} OR {column} IS NULL)";
                predicates.Add(predicate);
                parameters.Add(name, filter.Value);
            }
        }
        var where = predicates.Count == 0 ? "" : " WHERE " + string.Join(query.Match == FilterMatch.All ? " AND " : " OR ", predicates);
        parameters.Add("offset", query.Offset);
        parameters.Add("limit", query.Limit);
        var order = string.Join(", ", _map.EffectiveSorts(query).Select(sort =>
            $"{_dialect.Quote(_map.Column(_map.Property(sort.Property)))}{(sort.Descending ? " DESC" : "")}"));
        return ($"SELECT {columns} FROM {Table}{where} ORDER BY {order} {_dialect.Paging}", parameters);
    }
    private (string Sql, DynamicParameters Parameters) BuildAdvancedQuery(QuerySpec query)
    {
        var compiled = QueryCompiler<T>.ForEntity(query);
        var parameters = new DynamicParameters();
        int index = 0;
        string Bind(object value)
        {
            string name = $"f{index++}";
            parameters.Add(name, value);
            return _dialect.Parameter(name);
        }
        string Column(string property) => _dialect.Quote(_map.Column(_map.Property(property)));
        string predicate = QueryCompiler<T>.Render(compiled.Predicate, Column, Bind, _map.Property, _options.Provider == DatabaseProvider.SqlServer);
        string order = string.Join(", ", compiled.Sorts.Select(s => Column(s.Property) + (s.Descending ? " DESC" : " ASC")));
        parameters.Add("limit", query.Limit);
        string paging;
        if (query.Keyset is null)
        {
            parameters.Add("offset", query.Offset);
            paging = _dialect.Paging;
        }
        else
            paging = _options.Provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle
                ? $"OFFSET 0 ROWS FETCH NEXT {_dialect.Parameter("limit")} ROWS ONLY"
                : $"LIMIT {_dialect.Parameter("limit")}";
        return ($"SELECT {SelectColumns} FROM {Table}" + (predicate.Length == 0 ? "" : " WHERE " + predicate) +
            $" ORDER BY {order} {paging}", parameters);
    }
    private string SelectColumns => string.Join(", ", _map.Properties.Select(p =>
        $"{_dialect.Quote(_map.Column(p))} AS {_dialect.Quote(p.Name)}"));
    private string Table => _map.Schema is null ? _dialect.Quote(_map.Table) :
        $"{_dialect.Quote(_map.Schema)}.{_dialect.Quote(_map.Table)}";
    public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        var telemetry = PasseroTelemetry.Start("repository", "query", OrmEngine.Dapper);
        var outcome = OperationOutcome.Failed;
        long? rowCount = null;
        try
        {
            var (sql, parameters) = BuildQuery(query);
            await using var connection = CreateConnection();
            await connection.OpenAsync(cancellationToken);
            var result = (await connection.QueryAsync<T>(new CommandDefinition(sql, parameters,
                commandTimeout: _options.CommandTimeout, cancellationToken: cancellationToken))).AsList();
            rowCount = result.Count;
            outcome = OperationOutcome.Succeeded;
            return result;
    
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = OperationOutcome.Canceled;
            throw;
        }
        catch
        {
            outcome = OperationOutcome.Failed;
            throw;
        }
        finally { telemetry?.Complete(outcome, outcome == OperationOutcome.Succeeded ? rowCount : null); }
    }
    public Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default) =>
        new DapperSqlQueryRepository<T>(_options).QuerySqlAsync(query, cancellationToken);

    public async Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default)
        => _ = await ApplyAndReturnAsync(changes, cancellationToken);

    public Task<IReadOnlyList<T>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<T>> changes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Any(c => c.Kind != ChangeKind.Update))
            throw new ArgumentException("Only UPDATE is supported in a changed-column batch.", nameof(changes));
        return ApplyAndReturnAsync(changes.Select(c => c with { UpdateMode = UpdateMode.ChangedColumns }).ToArray(),
            cancellationToken);
    }

    public Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default) =>
        ApplyCoreAsync(changes, cancellationToken);

    public Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync(IReadOnlyList<Change<T>> changes,
        CancellationToken cancellationToken = default) =>
        RepositoryExecutionResults.CaptureWriteAsync<T>(changes, capture => ApplyCoreAsync(changes, cancellationToken, capture), cancellationToken);

    private async Task<IReadOnlyList<T>> ApplyCoreAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken,
        Action<PersistenceCompletion>? capture = null)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Count == 0) return [];
        return await StandalonePersistence.ExecuteAsync<T>(_options.PersistenceInterceptor, changes, input => input.Select(_map.PrepareChange).ToArray(), async (batch, ct) =>
        {
            var connection = CreateConnection();
            try
            {
                await connection.OpenAsync(ct);
                var tx = await connection.BeginTransactionAsync(ct);
                var checks = new AuthorizationChecks();
                return new(
                    token => ApplyPreparedAsync(connection, tx, batch, token, checks),
                    tx.CommitAsync, tx.RollbackAsync, async () =>
                    {
                        try { await tx.DisposeAsync(); }
                        finally { await connection.DisposeAsync(); }
                    }, checks.Recheck);
            }
            catch
            {
                try { await connection.DisposeAsync(); } catch { }
                throw;
            }
        }, cancellationToken, OrmEngine.Dapper, capture);
    }

    internal async Task<IReadOnlyList<T>> ApplyInTransactionAsync(DbConnection connection, DbTransaction tx,
        IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken, Func<CancellationToken, ValueTask>? validated = null, AuthorizationChecks? checks = null)
    {
        var batch = changes.Select(_map.PrepareChange).ToArray();
        if (validated is not null) await validated(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return await ApplyPreparedAsync(connection, tx, batch, cancellationToken, checks);
    }

    private async Task<IReadOnlyList<T>> ApplyPreparedAsync(DbConnection connection, DbTransaction tx,
        Change<T>[] batch, CancellationToken cancellationToken, AuthorizationChecks? checks)
    {
        foreach (var change in batch)
        {
            var authorization = _options.Authorization?.AuthorizeWrite(change);
            if (authorization is not null) (checks ?? throw new InvalidOperationException("Missing authorization boundary.")).Add(authorization.Recheck);
            var (sql, args) = BuildChange(change, authorization);
            var cmd = new CommandDefinition(sql, args, tx, _options.CommandTimeout, cancellationToken: cancellationToken);
            if (change.Kind == ChangeKind.Insert && _map.Identity is { } identity)
            {
                long key;
                if (_options.Provider == DatabaseProvider.Oracle)
                {
                    args.Add("generatedKey", dbType: DbType.Int64, direction: ParameterDirection.Output);
                    var count = await connection.ExecuteAsync(cmd);
                    if (count != 1) throw new DBConcurrencyException($"Expected one inserted row, got {count}.");
                    var result = args.Get<object>("generatedKey");
                    key = result is Oracle.ManagedDataAccess.Types.OracleDecimal number
                        ? Convert.ToInt64(number.Value) : Convert.ToInt64(result);
                }
                else if (_options.Provider == DatabaseProvider.MySql)
                {
                    var count = await connection.ExecuteAsync(cmd);
                    if (count != 1) throw new DBConcurrencyException($"Expected one inserted row, got {count}.");
                    key = await connection.ExecuteScalarAsync<long>(new CommandDefinition("SELECT LAST_INSERT_ID()", transaction: tx,
                        commandTimeout: _options.CommandTimeout, cancellationToken: cancellationToken));
                }
                else key = await connection.QuerySingleAsync<long>(cmd);
                _map.SetValue(identity, change.Item, identity.PropertyType == typeof(int) ? (object)checked((int)key) : key);
            }
            else
            {
                var count = await connection.ExecuteAsync(cmd);
                if (count != 1) throw new DBConcurrencyException($"Expected one affected row, got {count}.");
            }
            if (change.Kind != ChangeKind.Delete && (_map.RequiresRefresh || change.UpdateMode == UpdateMode.ChangedColumns || authorization is not null))
            {
                var predicates = new List<string>();
                var refreshArgs = new DynamicParameters();
                foreach (var key in _map.Keys)
                {
                    var name = $"k{predicates.Count}";
                    predicates.Add($"{_dialect.Quote(_map.Column(key))} = {_dialect.Parameter(name)}");
                    refreshArgs.Add(name, _map.GetValue(key, change.Item));
                }
                AppendScope(authorization, predicates, refreshArgs);
                var refreshed = await connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(
                    $"SELECT {SelectColumns} FROM {Table} WHERE {string.Join(" AND ", predicates)}",
                    refreshArgs, tx, _options.CommandTimeout, cancellationToken: cancellationToken));
                if (refreshed is null) throw new DBConcurrencyException("The persisted row could not be reloaded.");
                authorization?.CheckRow(refreshed);
                _map.ApplyPersistedValues(change.Item, refreshed, change);
            }
        }
        return batch.Select(c => c.Item).ToArray();
    }
    private void AppendScope(WriteAuthorization<T>? authorization, List<string> predicates, DynamicParameters args)
    {
        if (authorization is null) return;
        foreach (var filter in authorization.Scope)
        {
            var name = $"auth{predicates.Count}";
            predicates.Add($"{_dialect.Quote(_map.Column(_map.Property(filter.Property)))} = {_dialect.Parameter(name)}");
            args.Add(name, filter.Value);
        }
    }
    private (string, DynamicParameters) BuildChange(Change<T> change, WriteAuthorization<T>? authorization)
    {
        var args = new DynamicParameters();
        var predicates = new List<string>();
        if (change.Kind != ChangeKind.Insert)
        {
            foreach (var key in _map.Keys)
            {
                var param = $"k{predicates.Count}";
                predicates.Add($"{_dialect.Quote(_map.Column(key))} = {_dialect.Parameter(param)}");
                args.Add(param, _map.GetValue(key, change.Original ?? change.Item));
            }
            if (_map.ConcurrencyToken is { } version)
            {
                predicates.Add($"{_dialect.Quote(_map.Column(version))} = {_dialect.Parameter("originalVersion")}");
                args.Add("originalVersion", _map.GetValue(version, change.Original!),
                    dbType: version == _map.Timestamp ? DbType.Binary : null);
            }
        }
        if (change.Kind != ChangeKind.Insert) AppendScope(authorization, predicates, args);
        var where = string.Join(" AND ", predicates);
        if (change.Kind == ChangeKind.Delete) return ($"DELETE FROM {Table} WHERE {where}", args);
        var properties = change.Kind == ChangeKind.Insert ? _map.Insertable.ToArray() : _map.UpdateProperties(change).ToArray();
        var columns = new List<string>();
        var values = new List<string>();
        for (int i = 0; i < properties.Length; i++)
        {
            var p = properties[i];
            var name = $"v{i}";
            columns.Add(_dialect.Quote(_map.Column(p)));
            values.Add(_dialect.Parameter(name));
            var field = _map.Field(p);
            var value = _map.GetValue(p, change.Item);
            var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            DbType? dbType = type == typeof(string) ? field.Unicode == false ? DbType.AnsiString : DbType.String :
                type == typeof(decimal) ? DbType.Decimal : type == typeof(byte[]) ? DbType.Binary : null;
            args.Add(name, value, dbType: dbType, size: field.MaxLength is > 0 ? field.MaxLength : null,
                precision: type == typeof(decimal) && field.Precision is { } precision ? checked((byte)precision) : null,
                scale: type == typeof(decimal) && field.Scale is { } scale ? checked((byte)scale) : null);
        }
        if (change.Kind == ChangeKind.Insert)
        {
            if (columns.Count == 0) throw new NotSupportedException("Identity-only tables are not supported.");
            var sql = $"INSERT INTO {Table} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)})";
            if (_map.Identity is { } identity)
            {
                var column = _dialect.Quote(_map.Column(identity));
                sql += _options.Provider switch
                {
                    DatabaseProvider.SqlServer => "; SELECT CAST(SCOPE_IDENTITY() AS bigint)",
                    DatabaseProvider.PostgreSql or DatabaseProvider.Sqlite => $" RETURNING {column}",
                    DatabaseProvider.Oracle => $" RETURNING {column} INTO {_dialect.Parameter("generatedKey")}",
                    _ => ""
                };
            }
            return (sql, args);
        }
        var pairs = columns.Zip(values, (column, value) => $"{column} = {value}");
        return ($"UPDATE {Table} SET {string.Join(", ", pairs)} WHERE {where}", args);
    }
}

internal static class DapperConnectionFactory
{
    internal static DbConnection Create(DatabaseOptions options) => options.Provider switch
    {
        DatabaseProvider.SqlServer => new SqlConnection(options.ConnectionString),
        DatabaseProvider.Oracle => new OracleConnection(options.ConnectionString) { BindByName = true },
        DatabaseProvider.MySql => new MySqlConnection(options.ConnectionString),
        DatabaseProvider.PostgreSql => new NpgsqlConnection(options.ConnectionString),
        DatabaseProvider.Sqlite => new SqliteConnection(options.ConnectionString),
        _ => throw new ArgumentOutOfRangeException()
    };
}

