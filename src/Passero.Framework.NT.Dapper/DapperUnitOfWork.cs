using System.Data.Common;

namespace Passero.Framework.NT.Dapper;

/// <summary>All model repositories share one physical connection and transaction.</summary>
public sealed class DapperUnitOfWork : UnitOfWork
{
    private readonly DatabaseOptions _options;
    public DapperUnitOfWork(DatabaseOptions options)
    {
        options.Validate();
        _options = options;
        TelemetryEngine = OrmEngine.Dapper;
        PersistenceInterceptor = options.PersistenceInterceptor;
    }

    protected override async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
    {
        var connection = DapperConnectionFactory.Create(_options);
        try
        {
            await connection.OpenAsync(ct);
            var transaction = await connection.BeginTransactionAsync(ct);
            return new Transaction(_options, connection, transaction);
        }
        catch
        {
            try { await connection.DisposeAsync(); } catch { }
            throw;
        }
    }

    private sealed class Transaction(DatabaseOptions options, DbConnection connection, DbTransaction transaction)
        : IUnitOfWorkTransaction
    {
        private readonly AuthorizationChecks _checks = new();
        public void RecheckAuthorization() => _checks.Recheck();
        public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new() =>
            new DapperRepository<T>(options).ApplyInTransactionAsync(connection, transaction, changes, ct, checks: _checks);

        public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, Func<CancellationToken, ValueTask>? validated, CancellationToken ct) where T : class, new() =>
            new DapperRepository<T>(options).ApplyInTransactionAsync(connection, transaction, changes, ct, validated, _checks);

        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);
        public Task RollbackAsync(CancellationToken ct) => transaction.RollbackAsync(ct);

        public async ValueTask DisposeAsync()
        {
            try { await transaction.DisposeAsync(); }
            finally { await connection.DisposeAsync(); }
        }
    }
}
