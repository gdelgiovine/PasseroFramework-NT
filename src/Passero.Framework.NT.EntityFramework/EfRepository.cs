using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Passero.Framework.NT.EntityFramework;

public sealed class EfRepositoryFactory(DatabaseOptions options) : IRepositoryFactory
{
    public IPasseroRepository<T> Create<T>() where T : class, new() =>
        new EfRepository<T>(() => new PasseroDbContext<T>(CreateOptions<T>(options)));
    public static DbContextOptions<PasseroDbContext<T>> CreateOptions<T>(DatabaseOptions options) where T : class, new()
    {
        options.Validate();
        var b = new DbContextOptionsBuilder<PasseroDbContext<T>>();
        switch (options.Provider)
        {
            case DatabaseProvider.SqlServer: b.UseSqlServer(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.Oracle: b.UseOracle(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.MySql: b.UseMySQL(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.PostgreSql: b.UseNpgsql(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            case DatabaseProvider.Sqlite: b.UseSqlite(options.ConnectionString, o => o.CommandTimeout(options.CommandTimeout)); break;
            default: throw new ArgumentOutOfRangeException(nameof(options));
        }
        return b.Options;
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
public sealed class EfRepository<T>(Func<DbContext> contextFactory) : IPasseroRepository<T> where T : class, new()
{
    private readonly EntityMap<T> _map = EntityMap<T>.Instance;
    public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        _map.ValidateQuery(query);
        await using var db = contextFactory();
        IQueryable<T> source = db.Set<T>().AsNoTracking();
        var entity = Expression.Parameter(typeof(T), "e");
        Expression? predicate = null;
        foreach (var filter in query.Filters ?? [])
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
        foreach (var sort in _map.EffectiveSorts(query))
        {
            var key = Expression.Property(entity, _map.Property(sort.Property));
            var selector = Expression.Lambda(key, entity);
            var method = first ? (sort.Descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy))
                : (sort.Descending ? nameof(Queryable.ThenByDescending) : nameof(Queryable.ThenBy));
            order = Expression.Call(typeof(Queryable), method, [typeof(T), key.Type], order, Expression.Quote(selector));
            first = false;
        }
        return await source.Provider.CreateQuery<T>(order).Skip(query.Offset).Take(query.Limit).ToListAsync(cancellationToken);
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
    public async Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default)
        => _ = await ApplyAndReturnAsync(changes, cancellationToken);

    public async Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default)
    {
        var batch = changes.Select(_map.PrepareChange).ToArray();
        if (batch.Length == 0) return [];
        await using var db = contextFactory();
        ValidateGeneratedMapping(db);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var change in batch)
            {
                if (_map.HasKeyChange(change))
                {
                    await UpdateKeyAsync(db, change, cancellationToken);
                    continue;
                }
                switch (change.Kind)
                {
                    case ChangeKind.Insert: db.Set<T>().Add(change.Item); break;
                    case ChangeKind.Update:
                        var entry = db.Attach(change.Item);
                        foreach (var p in _map.Writable) entry.Property(p.Name).IsModified = true;
                        if (_map.ConcurrencyToken is { } version)
                            entry.Property(version.Name).OriginalValue = version.GetValue(change.Original!);
                        break;
                    case ChangeKind.Delete:
                        var deleted = db.Set<T>().Remove(change.Item);
                        if (_map.ConcurrencyToken is { } token)
                            deleted.Property(token.Name).OriginalValue = token.GetValue(change.Original!);
                        break;
                    default: throw new ArgumentOutOfRangeException();
                }
                if (await db.SaveChangesAsync(cancellationToken) != 1)
                    throw new DBConcurrencyException("Expected one changed entity.");
                if (change.Kind != ChangeKind.Delete && _map.RequiresRefresh)
                {
                    var refreshed = db.Entry(change.Item);
                    // Do not trust generated values returned by the DML statement: AFTER triggers
                    // can update the token. Reload inside the same transaction before publishing the result.
                    await refreshed.ReloadAsync(cancellationToken);
                    if (refreshed.State == EntityState.Detached)
                        throw new DBConcurrencyException("The generated row could not be reloaded.");
                    _map.ApplyGeneratedValues(change.Item, change.Item, change);
                }
                db.ChangeTracker.Clear();
            }
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new DBConcurrencyException("The row was modified or deleted by another transaction.", ex);
        }
        return batch.Select(c => c.Item).ToArray();
    }
    // EF tracking intentionally forbids changing primary key values. Use an actual
    // parameterized relational UPDATE, not DELETE+INSERT (which changes FK/trigger semantics).
    // EF supplies the mapped column names, provider quoting and typed parameters,
    // and executes the command in the same DbContext transaction as the rest of the batch.
    private async Task UpdateKeyAsync(DbContext db, Change<T> change, CancellationToken ct)
    {
        var entity = db.Model.FindEntityType(typeof(T)) ??
            throw new InvalidOperationException("The supplied DbContext does not map this entity.");
        var table = entity.GetTableName() ?? throw new InvalidOperationException("The entity has no table mapping.");
        var schema = entity.GetSchema();
        var store = StoreObjectIdentifier.Table(table, schema);
        var sql = db.GetService<ISqlGenerationHelper>();
        await using var parameterFactory = db.Database.GetDbConnection().CreateCommand();
        var parameters = new List<object>();
        string Assignment(PropertyInfo p, object? value)
        {
            var property = entity.FindProperty(p.Name) ??
                throw new InvalidOperationException($"Missing EF mapping for {p.Name}.");
            var column = property.GetColumnName(store) ??
                throw new InvalidOperationException($"Missing column mapping for {p.Name}.");
            var name = $"p{parameters.Count}";
            parameters.Add(property.GetRelationalTypeMapping().CreateParameter(parameterFactory,
                sql.GenerateParameterName(name), value, property.IsNullable));
            return $"{sql.DelimitIdentifier(column)} = {sql.GenerateParameterNamePlaceholder(name)}";
        }
        var sets = _map.UpdateProperties(change).Select(p => Assignment(p, p.GetValue(change.Item))).ToArray();
        var predicates = _map.Keys.Select(p => Assignment(p, p.GetValue(change.Original!))).ToList();
        if (_map.ConcurrencyToken is { } token)
            predicates.Add(Assignment(token, token.GetValue(change.Original!)));
        var statement = $"UPDATE {sql.DelimitIdentifier(table, schema)} SET {string.Join(", ", sets)} WHERE {string.Join(" AND ", predicates)}";
        if (await db.Database.ExecuteSqlRawAsync(statement, parameters, ct) != 1)
            throw new DBConcurrencyException("The original key or concurrency token no longer matches a row.");
        if (_map.RequiresRefresh)
        {
            var keys = _map.Keys.Select(p => p.GetValue(change.Item)).ToArray();
            var persisted = await db.Set<T>().FindAsync(keys, ct) ??
                throw new DBConcurrencyException("The generated row could not be reloaded.");
            _map.ApplyGeneratedValues(change.Item, persisted, change);
            db.ChangeTracker.Clear();
        }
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
