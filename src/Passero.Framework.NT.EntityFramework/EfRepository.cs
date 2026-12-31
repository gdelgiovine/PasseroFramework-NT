using System.Data;
using System.Data.Common;
using Oracle.ManagedDataAccess.Types;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Passero.Framework.NT.EntityFramework;

public sealed class EfRepositoryFactory(DatabaseOptions options) : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAuthorizationBoundFactory
{
    public PasseroSessionContext? AuthorizationIdentity => options.Authorization?.Identity;
    public IPasseroRepository<T> Create<T>() where T : class, new() =>
        new EfRepository<T>(() => new PasseroDbContext<T>(CreateOptions<T>(options)), new EfSqlQueryRepository<T>(options)) { PersistenceInterceptor = options.PersistenceInterceptor, Authorization = options.Authorization };
    public UnitOfWork CreateUnitOfWork() => new EfUnitOfWork(options);
    public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new() => new EfSqlQueryRepository<T>(options);
    public static DbContextOptions<PasseroDbContext<T>> CreateOptions<T>(DatabaseOptions options) where T : class, new()
    {
        var b = new DbContextOptionsBuilder<PasseroDbContext<T>>();
        Configure(b, options);
        return b.Options;
    }
    internal static void Configure(DbContextOptionsBuilder b, DatabaseOptions options)
    {
        options.Validate();
        switch (options.Provider)
        {
            case DatabaseProvider.SqlServer: b.UseSqlServer(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.Oracle: b.UseOracle(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.MySql: b.UseMySQL(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.PostgreSql: b.UseNpgsql(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.Sqlite: b.UseSqlite(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            default: throw new ArgumentOutOfRangeException(nameof(options));
        }
    }
}

public sealed class PasseroDbContext<T>(DbContextOptions<PasseroDbContext<T>> options) : DbContext(options) where T : class, new()
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var map = EntityMap<T>.Instance;
        var entity = modelBuilder.Entity<T>();
        entity.ToTable(map.Table, map.Schema);
        // Both dialects have restrictions on RETURNING/OUTPUT for trigger-backed generated columns.
        if (map.RequiresRefresh && Database.IsSqlite()) entity.ToTable(tb => tb.UseSqlReturningClause(false));
        if (map.RequiresRefresh && Database.IsSqlServer()) entity.ToTable(tb => tb.UseSqlOutputClause(false));
        entity.HasKey(map.Keys.Select(p => p.Name).ToArray());
        foreach (var p in map.Properties)
        {
            var field = map.Field(p);
            var property = entity.Property(p.PropertyType, p.Name).HasColumnName(field.Column).IsRequired(field.Required);
            if (field.MaxLength is { } length && (p.PropertyType == typeof(string) || p.PropertyType == typeof(byte[])))
                property.HasMaxLength(length);
            if (field.Precision is { } precision)
            {
                if (field.Scale is { } scale) property.HasPrecision(precision, scale);
                else property.HasPrecision(precision);
            }
            if (field.Unicode is { } unicode) property.IsUnicode(unicode);
            if (p == map.Identity) property.ValueGeneratedOnAdd();
            else if (map.Computed.Contains(p))
            {
                property.ValueGeneratedOnAddOrUpdate();
                property.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
                property.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
            }
            else property.ValueGeneratedNever();
            if (p == map.ConcurrencyToken) property.IsConcurrencyToken();
        }
    }
}

/// <summary>Fresh context per operation, with detached results and atomic batches.</summary>
public sealed class EfRepository<T>(Func<DbContext> contextFactory, ISqlQueryRepository<T>? sqlRepository) : ICollectionChangeRepository<T>, IExecutionResultRepository<T>, ISqlQueryRepository<T>, IRepositoryMemberAuthorization where T : class, new()
{
    public EfRepository(Func<DbContext> contextFactory) : this(contextFactory, null) { }
    public IPersistenceInterceptor? PersistenceInterceptor { get; init; }
    public DataAuthorization? Authorization { get; init; }
    public bool CanAccess(DataOperation operation) => Authorization?.CanAccess<T>(operation) ?? true;
    public bool CanWriteMember(DataOperation operation, string member) => Authorization?.CanWriteMember<T>(operation, member) ?? true;
    private readonly EntityMap<T> _map = EntityMap<T>.Instance;
    public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        var telemetry = PasseroTelemetry.Start("repository", "query", OrmEngine.EntityFrameworkCore);
        var outcome = OperationOutcome.Failed;
        long? rowCount = null;
        try
        {
            ArgumentNullException.ThrowIfNull(query);
            if (Authorization is { } security) query = security.Restrict<T>(query);
            var advanced = query.UsesAdvancedCriteria ? QueryCompiler<T>.ForEntity(query) : null;
            if (advanced is null) _map.ValidateQuery(query);
            await using var db = contextFactory();
            IQueryable<T> source = db.Set<T>().AsNoTracking();
            var entity = Expression.Parameter(typeof(T), "e");
            Expression? predicate = advanced?.Predicate is { } criteria ? BuildPredicate(criteria, entity, db.Database.IsSqlServer()) : null;
            foreach (var filter in advanced is null ? query.Filters ?? [] : Array.Empty<Filter>())
            {
                var property = Expression.Property(entity, _map.Property(filter.Property));
                // Captured values are parameterized by EF instead of generating one query plan per literal.
                Expression value = filter.Value is null ? Expression.Constant(null, property.Type) :
                    Expression.Convert(CapturedValue(filter.Value), property.Type);
                var clause = filter.Operator switch
                {
                    FilterOperator.Equal => Expression.Equal(property, value),
                    FilterOperator.NotEqual => Expression.NotEqual(property, value),
                    FilterOperator.GreaterThan => Expression.GreaterThan(property, value),
                    FilterOperator.GreaterOrEqual => Expression.GreaterThanOrEqual(property, value),
                    FilterOperator.LessThan => Expression.LessThan(property, value),
                    FilterOperator.LessOrEqual => Expression.LessThanOrEqual(property, value),
                    _ => throw new ArgumentOutOfRangeException()
                };
                predicate = predicate is null ? clause : query.Match == FilterMatch.All
                    ? Expression.AndAlso(predicate, clause) : Expression.OrElse(predicate, clause);
            }
            if (predicate is not null) source = source.Where(Expression.Lambda<Func<T, bool>>(predicate, entity));
            Expression order = source.Expression;
            bool first = true;
            foreach (var sort in advanced?.Sorts ?? _map.EffectiveSorts(query))
            {
                var key = Expression.Property(entity, _map.Property(sort.Property));
                var selector = Expression.Lambda(key, entity);
                var method = first ? (sort.Descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy))
                    : (sort.Descending ? nameof(Queryable.ThenByDescending) : nameof(Queryable.ThenBy));
                order = Expression.Call(typeof(Queryable), method, [typeof(T), key.Type], order, Expression.Quote(selector));
                first = false;
            }
            var ordered = source.Provider.CreateQuery<T>(order);
            var result = await (query.Keyset is null ? ordered.Skip(query.Offset) : ordered).Take(query.Limit).ToListAsync(cancellationToken);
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
    private Expression BuildPredicate(Criterion criterion, ParameterExpression entity, bool sqlServer)
    {
        if (criterion is CriterionGroup group)
        {
            var children = group.Children.Select(c => BuildPredicate(c, entity, sqlServer));
            return children.Aggregate((a, b) => group.Match == FilterMatch.All
                ? Expression.AndAlso(a, b) : Expression.OrElse(a, b));
        }
        var filter = ((FilterCriterion)criterion).Filter;
        var property = Expression.Property(entity, _map.Property(filter.Property));
        if (QueryCompiler<T>.IsLiteralSearch(filter.Operator))
            return Expression.Call(typeof(DbFunctionsExtensions), nameof(DbFunctionsExtensions.Like),
                Type.EmptyTypes, Expression.Property(null, typeof(EF), nameof(EF.Functions)), property,
                CapturedValue(QueryCompiler<T>.LiteralPattern(filter, sqlServer)), Expression.Constant("!"));
        Expression value = filter.Value is null ? Expression.Constant(null, property.Type) :
            Expression.Convert(CapturedValue(filter.Value), property.Type);
        return filter.Operator switch
        {
            FilterOperator.Equal => Expression.Equal(property, value),
            FilterOperator.NotEqual => Expression.NotEqual(property, value),
            FilterOperator.GreaterThan => Expression.GreaterThan(property, value),
            FilterOperator.GreaterOrEqual => Expression.GreaterThanOrEqual(property, value),
            FilterOperator.LessThan => Expression.LessThan(property, value),
            FilterOperator.LessOrEqual => Expression.LessThanOrEqual(property, value),
            FilterOperator.Like => Expression.Call(typeof(DbFunctionsExtensions), nameof(DbFunctionsExtensions.Like),
                Type.EmptyTypes, Expression.Property(null, typeof(EF), nameof(EF.Functions)), property, value),
            _ => throw new ArgumentOutOfRangeException()
        };
    }
    private static readonly MethodInfo CaptureMethod = typeof(EfRepository<T>)
        .GetMethod(nameof(Capture), BindingFlags.Static | BindingFlags.NonPublic)!;
    private static Expression CapturedValue(object value) =>
        (Expression)CaptureMethod.MakeGenericMethod(value.GetType()).Invoke(null, [value])!;
    private static Expression Capture<TValue>(TValue value)
    {
        Expression<Func<TValue>> closure = () => value;
        return closure.Body;
    }
    public Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Authorization?.AuthorizeSql<T>(query);
        return (sqlRepository ?? throw new NotSupportedException("Supply an explicit SQL projection repository when using a custom context factory."))
            .QuerySqlAsync(query, cancellationToken);
    }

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
        return await StandalonePersistence.ExecuteAsync<T>(PersistenceInterceptor, changes, input => input.Select(_map.PrepareChange).ToArray(), async (batch, ct) =>
        {
            var db = contextFactory();
            try
            {
                ValidateGeneratedMapping(db);
                bool oracleQuotedAlias = RequiresOracleAliasWrite(db);
                var tx = await db.Database.BeginTransactionAsync(ct);
                var checks = new AuthorizationChecks();
                return new(
                    token => ApplyPreparedAsync(db, batch, oracleQuotedAlias, token, checks),
                    tx.CommitAsync, tx.RollbackAsync, async () =>
                    {
                        try { await tx.DisposeAsync(); }
                        finally { await db.DisposeAsync(); }
                    }, checks.Recheck);
            }
            catch
            {
                try { await db.DisposeAsync(); } catch { }
                throw;
            }
        }, cancellationToken, OrmEngine.EntityFrameworkCore, capture);
    }

    internal async Task<IReadOnlyList<T>> ApplyInTransactionAsync(DbContext db, IReadOnlyList<Change<T>> changes,
        CancellationToken cancellationToken, Func<CancellationToken, ValueTask>? validated = null, AuthorizationChecks? checks = null)
    {
        var batch = changes.Select(_map.PrepareChange).ToArray();
        ValidateGeneratedMapping(db);
        if (validated is not null) await validated(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return await ApplyPreparedAsync(db, batch, RequiresOracleAliasWrite(db), cancellationToken, checks);
    }

    private async Task<IReadOnlyList<T>> ApplyPreparedAsync(DbContext db, Change<T>[] batch,
        bool oracleQuotedAlias, CancellationToken cancellationToken, AuthorizationChecks? checks)
    {
        try
        {
            foreach (var change in batch)
            {
                var authorization = Authorization?.AuthorizeWrite(change);
                if (authorization is not null) (checks ?? throw new InvalidOperationException("Missing authorization boundary.")).Add(authorization.Recheck);
                if (_map.HasKeyChange(change) || oracleQuotedAlias || authorization is not null && change.Kind != ChangeKind.Insert)
                {
                    await ApplyRelationalAsync(db, change, cancellationToken, authorization);
                    continue;
                }
                switch (change.Kind)
                {
                    case ChangeKind.Insert: db.Set<T>().Add(change.Item); break;
                    case ChangeKind.Update:
                        var entry = db.Attach(change.Item);
                        foreach (var p in _map.UpdateProperties(change)) entry.Property(p.Name).IsModified = true;
                        if (_map.ConcurrencyToken is { } version)
                            entry.Property(version.Name).OriginalValue = _map.GetValue(version, change.Original!);
                        break;
                    case ChangeKind.Delete:
                        var deleted = db.Set<T>().Remove(change.Item);
                        if (_map.ConcurrencyToken is { } token)
                            deleted.Property(token.Name).OriginalValue = _map.GetValue(token, change.Original!);
                        break;
                    default: throw new ArgumentOutOfRangeException();
                }
                if (await db.SaveChangesAsync(cancellationToken) != 1)
                    throw new DBConcurrencyException("Expected one changed entity.");
                if (authorization is not null && change.Kind != ChangeKind.Delete)
                    await RefreshAuthorizedAsync(db, change, authorization, cancellationToken);
                else if (change.Kind != ChangeKind.Delete && (_map.RequiresRefresh || change.UpdateMode == UpdateMode.ChangedColumns))
                {
                    var refreshed = db.Entry(change.Item);
                    // Do not trust generated values returned by the DML statement: AFTER triggers
                    // can update the token. Reload inside the same transaction before publishing the result.
                    await refreshed.ReloadAsync(cancellationToken);
                    if (refreshed.State == EntityState.Detached)
                        throw new DBConcurrencyException("The generated row could not be reloaded.");
                    _map.ApplyPersistedValues(change.Item, change.Item, change);
                }
                db.ChangeTracker.Clear();
            }
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new DBConcurrencyException("The row was modified or deleted by another transaction.", ex);
        }
        return batch.Select(c => c.Item).ToArray();
    }
    // Oracle EF's generated PL/SQL can use physical column names as local identifiers.
    // Quoted names containing spaces/punctuation can therefore break RETURNING blocks.
    // Avoid that provider-specific path for non-simple physical identifiers only.
    private bool RequiresOracleAliasWrite(DbContext db)
    {
        if (db.Database.ProviderName != "Oracle.EntityFrameworkCore") return false;
        var entity = db.Model.FindEntityType(typeof(T)) ??
            throw new InvalidOperationException("The supplied DbContext does not map this entity.");
        var table = entity.GetTableName() ?? throw new InvalidOperationException("The entity has no table mapping.");
        var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
        return _map.Properties.Any(p =>
        {
            var name = entity.FindProperty(p.Name)?.GetColumnName(store) ??
                throw new InvalidOperationException($"Missing column mapping for {p.Name}.");
            return name.Length == 0 || !char.IsAsciiLetter(name[0]) ||
                name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_');
        });
    }

    // EF tracking forbids primary-key changes. A real UPDATE preserves FK/trigger
    // semantics; for Oracle quoted aliases the same relational path also avoids
    // invalid provider-generated PL/SQL. Use EF metadata, typed parameters and
    // the existing EF transaction. Never interpolate caller values in SQL.
    private async Task ApplyRelationalAsync(DbContext db, Change<T> change, CancellationToken ct, WriteAuthorization<T>? authorization)
    {
        var entity = db.Model.FindEntityType(typeof(T)) ??
            throw new InvalidOperationException("The supplied DbContext does not map this entity.");
        var table = entity.GetTableName() ?? throw new InvalidOperationException("The entity has no table mapping.");
        var schema = entity.GetSchema();
        var store = StoreObjectIdentifier.Table(table, schema);
        var sql = db.GetService<ISqlGenerationHelper>();
        await using var parameterFactory = db.Database.GetDbConnection().CreateCommand();
        var parameters = new List<object>();

        IProperty Property(PropertyInfo p) => entity.FindProperty(p.Name) ??
            throw new InvalidOperationException($"Missing EF mapping for {p.Name}.");
        string Column(PropertyInfo p) => sql.DelimitIdentifier(Property(p).GetColumnName(store) ??
            throw new InvalidOperationException($"Missing column mapping for {p.Name}."));
        string Parameter(PropertyInfo p, object? value, ParameterDirection direction = ParameterDirection.Input)
        {
            var property = Property(p);
            var name = $"p{parameters.Count}";
            parameters.Add(property.GetRelationalTypeMapping().CreateParameter(parameterFactory,
                sql.GenerateParameterName(name), value, property.IsNullable, direction));
            return sql.GenerateParameterNamePlaceholder(name);
        }
        string Assignment(PropertyInfo p, object? value) => $"{Column(p)} = {Parameter(p, value)}";
        var target = sql.DelimitIdentifier(table, schema);
        string statement;
        DbParameter? identityOutput = null;
        if (change.Kind == ChangeKind.Insert)
        {
            var columns = _map.Insertable.Select(Column).ToArray();
            var values = _map.Insertable.Select(p => Parameter(p, _map.GetValue(p, change.Item))).ToArray();
            statement = $"INSERT INTO {target} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)})";
            if (_map.Identity is { } identity)
            {
                // INSERT reaches this path only for the Oracle quoted-alias workaround.
                var output = Parameter(identity, null, ParameterDirection.Output);
                identityOutput = (DbParameter)parameters[^1];
                statement += $" RETURNING {Column(identity)} INTO {output}";
            }
        }
        else
        {
            var sets = change.Kind == ChangeKind.Update
                ? _map.UpdateProperties(change).Select(p => Assignment(p, _map.GetValue(p, change.Item))).ToArray()
                : [];
            var predicates = _map.Keys.Select(p => Assignment(p, _map.GetValue(p, change.Original ?? change.Item))).ToList();
            if (_map.ConcurrencyToken is { } token)
                predicates.Add(Assignment(token, _map.GetValue(token, change.Original!)));
            if (authorization is not null)
                predicates.AddRange(authorization.Scope.Select(s => Assignment(_map.Property(s.Property), s.Value)));
            var where = string.Join(" AND ", predicates);
            statement = change.Kind == ChangeKind.Delete ? $"DELETE FROM {target} WHERE {where}"
                : $"UPDATE {target} SET {string.Join(", ", sets)} WHERE {where}";
        }
        // EF raw SQL treats braces as format placeholders, even inside identifiers.
        statement = statement.Replace("{", "{{").Replace("}", "}}");
        if (await db.Database.ExecuteSqlRawAsync(statement, parameters, ct) != 1)
            throw new DBConcurrencyException("Expected one affected row; the original key or concurrency token may be stale.");
        if (identityOutput is not null && _map.Identity is { } generatedIdentity)
        {
            var returned = identityOutput.Value;
            if (returned is null or DBNull)
                throw new InvalidOperationException("Oracle did not return the generated identity key.");
            long key = returned is OracleDecimal number ? Convert.ToInt64(number.Value) : Convert.ToInt64(returned);
            _map.SetValue(generatedIdentity, change.Item, generatedIdentity.PropertyType == typeof(int) ? (object)checked((int)key) : key);
        }
        if (authorization is not null && change.Kind != ChangeKind.Delete)
            await RefreshAuthorizedAsync(db, change, authorization, ct);
        else if (change.Kind != ChangeKind.Delete && (_map.RequiresRefresh || change.UpdateMode == UpdateMode.ChangedColumns))
        {
            var keys = _map.Keys.Select(p => _map.GetValue(p, change.Item)).ToArray();
            var persisted = await db.Set<T>().FindAsync(keys, ct) ??
                throw new DBConcurrencyException("The generated row could not be reloaded.");
            _map.ApplyPersistedValues(change.Item, persisted, change);
            db.ChangeTracker.Clear();
        }
    }

    private async Task RefreshAuthorizedAsync(DbContext db, Change<T> change, WriteAuthorization<T> authorization, CancellationToken ct)
    {
        var entity = Expression.Parameter(typeof(T), "e");
        Expression? predicate = null;
        void Add(PropertyInfo p, object? value)
        {
            var property = Expression.Property(entity, p);
            Expression rhs = value is null ? Expression.Constant(null, p.PropertyType) :
                Expression.Convert(CapturedValue(value), p.PropertyType);
            var clause = Expression.Equal(property, rhs);
            predicate = predicate is null ? clause : Expression.AndAlso(predicate, clause);
        }
        foreach (var key in _map.Keys) Add(key, _map.GetValue(key, change.Item));
        foreach (var scope in authorization.Scope) Add(_map.Property(scope.Property), scope.Value);
        var persisted = await db.Set<T>().AsNoTracking()
            .SingleOrDefaultAsync(Expression.Lambda<Func<T, bool>>(predicate!, entity), ct)
            ?? throw new DBConcurrencyException("The persisted row could not be reloaded.");
        authorization.CheckRow(persisted);
        _map.ApplyPersistedValues(change.Item, persisted, change);
        db.ChangeTracker.Clear();
    }

    private void ValidateGeneratedMapping(DbContext db)
    {
        if (!_map.RequiresRefresh) return;
        var entity = db.Model.FindEntityType(typeof(T)) ??
            throw new InvalidOperationException("The supplied DbContext does not map this entity.");
        foreach (var p in _map.Computed)
        {
            var property = entity.FindProperty(p.Name);
            if (property is null || property.ValueGenerated != ValueGenerated.OnAddOrUpdate ||
                property.GetBeforeSaveBehavior() != PropertySaveBehavior.Ignore ||
                property.GetAfterSaveBehavior() != PropertySaveBehavior.Ignore ||
                p == _map.Timestamp && !property.IsConcurrencyToken)
                throw new InvalidOperationException($"DbContext mapping for generated property {p.Name} is incompatible.");
        }
    }

}

