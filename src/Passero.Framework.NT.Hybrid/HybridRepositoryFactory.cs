using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Oracle.ManagedDataAccess.Client;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

namespace Passero.Framework.NT.Hybrid;

/// <summary>One trusted set of database options and an immutable model-to-engine routing table.
/// Standalone operations keep their native provider behavior. The factory can be used by a single
/// PasseroSession or optional DI scope. Neither individual repository performs a hybrid commit.</summary>
public sealed class HybridRepositoryFactory : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAuthorizationBoundFactory
{
    private readonly DatabaseOptions _options;
    private readonly Dictionary<Type, OrmEngine> _routes;
    private readonly OrmEngine _defaultEngine;
    private readonly DapperRepositoryFactory _dapper;
    private readonly EfRepositoryFactory _ef;

    public HybridRepositoryFactory(DatabaseOptions options, IReadOnlyDictionary<Type, OrmEngine> routes,
        OrmEngine defaultEngine = OrmEngine.Dapper)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(routes);
        options.Validate();
        if (!Enum.IsDefined(defaultEngine))
            throw new ArgumentOutOfRangeException(nameof(defaultEngine));
        _routes = new Dictionary<Type, OrmEngine>(routes);
        if (_routes.Values.Any(engine => !Enum.IsDefined(engine)))
            throw new ArgumentException("All model routes must select a supported ORM.", nameof(routes));
        _options = options;
        _defaultEngine = defaultEngine;
        _dapper = new(options);
        _ef = new(options);
    }

    public PasseroSessionContext? AuthorizationIdentity => _options.Authorization?.Identity;
    public OrmEngine GetEngine<T>() where T : class, new() =>
        _routes.GetValueOrDefault(typeof(T), _defaultEngine);

    public IPasseroRepository<T> Create<T>() where T : class, new() =>
        GetEngine<T>() == OrmEngine.Dapper ? _dapper.Create<T>() : _ef.Create<T>();

    public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new() =>
        GetEngine<T>() == OrmEngine.Dapper ? _dapper.CreateSqlQuery<T>() : _ef.CreateSqlQuery<T>();

    public UnitOfWork CreateUnitOfWork() => new HybridUnitOfWork(_options, this);
}

/// <summary>Uses the UnitOfWork publication, dependency, cancellation and commit-outcome rules
/// unchanged. One EF-owned physical connection/transaction is used by both engines sequentially.</summary>
internal sealed class HybridUnitOfWork : UnitOfWork
{
    private readonly DatabaseOptions _options;
    private readonly HybridRepositoryFactory _factory;

    internal HybridUnitOfWork(DatabaseOptions options, HybridRepositoryFactory factory)
    {
        _options = options;
        _factory = factory;
        PersistenceInterceptor = options.PersistenceInterceptor;
    }

    protected override async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
    {
        var builder = new DbContextOptionsBuilder();
        EfRepositoryFactory.Configure(builder, _options);
        var owner = new DbContext(builder.Options);
        try
        {
            // Use the EF provider's connection type, including MySQL (MySql.Data in the
            // EF provider versus MySqlConnector in standalone Dapper). Dapper executes
            // against DbConnection/DbTransaction, not a second connection.
            if (owner.Database.GetDbConnection() is OracleConnection oracle)
                oracle.BindByName = true;
            await owner.Database.OpenConnectionAsync(ct);
            var transaction = await owner.Database.BeginTransactionAsync(ct);
            return new Transaction(_options, _factory, owner, transaction);
        }
        catch
        {
            try { await owner.DisposeAsync(); } catch { }
            throw;
        }
    }

    private sealed class Transaction(DatabaseOptions options, HybridRepositoryFactory factory,
        DbContext owner, IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        private readonly AuthorizationChecks _checks = new();
        public void RecheckAuthorization() => _checks.Recheck();

        public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct)
            where T : class, new() => ApplyAsync(changes, null, ct);

        public async Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes,
            Func<CancellationToken, ValueTask>? validated, CancellationToken ct) where T : class, new()
        {
            var connection = owner.Database.GetDbConnection();
            var dbTransaction = transaction.GetDbTransaction();
            if (factory.GetEngine<T>() == OrmEngine.Dapper)
                return await new DapperRepository<T>(options).ApplyInTransactionAsync(
                    connection, dbTransaction, changes, ct, validated, _checks);

            await using var db = new PasseroDbContext<T>(EfRepositoryFactory.CreateOptions<T>(options));
            db.Database.SetDbConnection(connection, contextOwnsConnection: false);
            await db.Database.UseTransactionAsync(dbTransaction, ct);
            return await new EfRepository<T>(() => db) { Authorization = options.Authorization }
                .ApplyInTransactionAsync(db, changes, ct, validated, _checks);
        }

        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);
        public Task RollbackAsync(CancellationToken ct) => transaction.RollbackAsync(ct);

        public async ValueTask DisposeAsync()
        {
            try { await transaction.DisposeAsync(); }
            finally { await owner.DisposeAsync(); }
        }
    }
}
