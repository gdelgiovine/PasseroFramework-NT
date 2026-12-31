using System.Data;
using System.Data.Common;

namespace Passero.Framework.NT;

public interface ISchemaAuthorizationPolicy
{
    bool IsAllowed(PasseroSessionContext identity, SchemaRequest request);
}

/// <summary>Explicit privileged administration, independent of sessions, ORM factories and row grants.
/// The trusted host supplies a fresh, closed connection for every authorized operation.</summary>
public sealed class SchemaAdministration
{
    private readonly Func<DbConnection> _connect;
    private readonly ISchemaAuthorizationPolicy _policy;
    private readonly PasseroSessionContext _identity;

    public SchemaAdministration(DatabaseProvider provider, Func<DbConnection> connectionFactory,
        PasseroSessionContext identity, ISchemaAuthorizationPolicy policy, int commandTimeout = 30)
    {
        if (!Enum.IsDefined(provider)) throw new ArgumentOutOfRangeException(nameof(provider));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(commandTimeout);
        Provider = provider;
        _connect = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _identity = identity ?? throw new ArgumentNullException(nameof(identity));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        CommandTimeout = commandTimeout;
    }

    public DatabaseProvider Provider { get; }
    public int CommandTimeout { get; }

    /// <summary>Open a fresh connection and execute a provider-specific read-only health probe.</summary>
    public Task<ExecutionResult> PingAsync(CancellationToken cancellationToken = default) =>
        RunAsync(new(Provider, SchemaOperation.Probe, null, null, null),
            Provider == DatabaseProvider.Oracle ? "SELECT 1 FROM DUAL" : "SELECT 1", cancellationToken);

    /// <summary>Execute exactly one plan. No automatic retries, transactions spanning DDL or destructive commands.</summary>
    public Task<ExecutionResult> ExecuteAsync(SchemaPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Request.Provider != Provider) throw new ArgumentException("Plan provider differs from administration provider.", nameof(plan));
        return RunAsync(plan.Request, plan.Statement, cancellationToken);
    }

    private async Task<ExecutionResult> RunAsync(SchemaRequest request, string sql, CancellationToken ct)
    {
        var context = "Schema." + request.Operation;
        bool ddl = request.Operation != SchemaOperation.Probe;
        bool dispatched = false, succeeded = false;
        DbConnection? connection = null;
        DbCommand? command = null;
        Exception? error = null, cleanup = null;
        try
        {
            ct.ThrowIfCancellationRequested();
            Authorize(request);
            connection = _connect() ?? throw new InvalidOperationException("Connection factory returned null.");
            if (connection.State != ConnectionState.Closed)
                throw new InvalidOperationException("Administration requires a fresh, closed connection.");
            await connection.OpenAsync(ct).ConfigureAwait(false);
            command = connection.CreateCommand();
            command.CommandTimeout = CommandTimeout;
            command.CommandText = sql;
            // Authorization may have changed during connection acquisition.
            Authorize(request);
            ct.ThrowIfCancellationRequested();
            dispatched = true;
            if (ddl) await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            else await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            succeeded = true;
        }
        catch (Exception ex) { error = ex; }
        finally
        {
            if (command is not null)
                try { await command.DisposeAsync().ConfigureAwait(false); }
                catch (Exception ex) { cleanup = ex; }
            if (connection is not null)
                try { await connection.DisposeAsync().ConfigureAwait(false); }
                catch (Exception ex) { cleanup = cleanup is null ? ex : new AggregateException(cleanup, ex); }
        }
        if (succeeded)
            return ExecutionResult.FromOutcome(context, ddl ? OperationOutcome.Committed : OperationOutcome.Succeeded, cleanupError: cleanup);
        // A DDL error after sending the command can mean that the change occurred
        // (e.g. implicit commit followed by a network failure). Never blindly retry.
        if (ddl && dispatched)
            return ExecutionResult.FromOutcome(context, OperationOutcome.CommitOutcomeUnknown, error, cleanup);
        return ExecutionResult.FromOutcome(context, ExecutionResult.OutcomeFor(error!, ct.IsCancellationRequested), error, cleanup);
    }

    private void Authorize(SchemaRequest request)
    {
        if (!_policy.IsAllowed(_identity, request)) throw new PasseroAuthorizationException();
    }
}
