using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Passero.Framework.NT.EntityFramework;

/// <summary>Fresh typed contexts enlisted in one EF-owned relational transaction.</summary>
public sealed class EfUnitOfWork : UnitOfWork
{
    private readonly DatabaseOptions _options;
    public EfUnitOfWork(DatabaseOptions options)
    {
        options.Validate();
        _options = options;
        TelemetryEngine = OrmEngine.EntityFrameworkCore;
        PersistenceInterceptor = options.PersistenceInterceptor;
    }

    protected override async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
    {
        var builder = new DbContextOptionsBuilder();
        EfRepositoryFactory.Configure(builder, _options);
        var owner = new DbContext(builder.Options);
        try
        {
            await owner.Database.OpenConnectionAsync(ct);
            var transaction = await owner.Database.BeginTransactionAsync(ct);
            return new Transaction(_options, owner, transaction);
        }
        catch
        {
            try { await owner.DisposeAsync(); } catch { }
            throw;
        }
    }

    private sealed class Transaction(DatabaseOptions options, DbContext owner, IDbContextTransaction transaction)
        : IUnitOfWorkTransaction
    {
        private readonly AuthorizationChecks _checks = new();
        public void RecheckAuthorization() => _checks.Recheck();
        public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct)
            where T : class, new() => ApplyAsync(changes, null, ct);

        public async Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, Func<CancellationToken, ValueTask>? validated, CancellationToken ct)
            where T : class, new()
        {
            await using var db = new PasseroDbContext<T>(EfRepositoryFactory.CreateOptions<T>(options));
            db.Database.SetDbConnection(owner.Database.GetDbConnection(), contextOwnsConnection: false);
            await db.Database.UseTransactionAsync(transaction.GetDbTransaction(), ct);
            // The context does not own the connection/transaction. The coordinator
            // alone commits or rolls back. No retrying execution strategy is enabled.
            return await new EfRepository<T>(() => db) { Authorization = options.Authorization }.ApplyInTransactionAsync(db, changes, ct, validated, _checks);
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
