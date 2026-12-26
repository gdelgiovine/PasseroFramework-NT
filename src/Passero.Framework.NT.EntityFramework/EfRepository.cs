using System.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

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
        entity.HasKey(map.Key.Name);
        foreach (var p in map.Properties)
            entity.Property(p.PropertyType, p.Name).HasColumnName(map.Column(p)).ValueGeneratedNever();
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
        foreach (var filter in query.Filters ?? [])
        {
            var property = Expression.Property(entity, _map.Property(filter.Property));
            Expression value = filter.Value is null ? Expression.Constant(null, property.Type) :
                Expression.Convert(Expression.Constant(filter.Value), property.Type);
            source = source.Where(Expression.Lambda<Func<T, bool>>(Expression.Equal(property, value), entity));
        }
        var key = Expression.Property(entity, _map.Key);
        var selector = Expression.Lambda(key, entity);
        var order = Expression.Call(typeof(Queryable), nameof(Queryable.OrderBy),
            [typeof(T), key.Type], source.Expression, Expression.Quote(selector));
        return await source.Provider.CreateQuery<T>(order).Skip(query.Offset).Take(query.Limit).ToListAsync(cancellationToken);
    }
    public async Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default)
    {
        var batch = changes.Select(c => new Change<T>(c.Kind, _map.Clone(c.Item),
            c.Original is null ? null : _map.Clone(c.Original))).ToArray();
        foreach (var change in batch) _map.ValidateChange(change);
        if (batch.Length == 0) return;
        await using var db = contextFactory();
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var change in batch)
        {
            switch (change.Kind)
            {
                case ChangeKind.Insert: db.Set<T>().Add(change.Item); break;
                case ChangeKind.Update:
                    var entry = db.Attach(change.Item);
                    foreach (var p in _map.Writable) entry.Property(p.Name).IsModified = true;
                    break;
                case ChangeKind.Delete: db.Set<T>().Remove(change.Item); break;
                default: throw new ArgumentOutOfRangeException();
            }
            if (await db.SaveChangesAsync(cancellationToken) != 1)
                throw new DBConcurrencyException("Expected one changed entity.");
            db.ChangeTracker.Clear();
        }
        await tx.CommitAsync(cancellationToken);
    }
}
