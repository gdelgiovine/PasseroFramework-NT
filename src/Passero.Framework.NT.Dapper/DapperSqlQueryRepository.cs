using global::Dapper;

namespace Passero.Framework.NT.Dapper;

public sealed class DapperSqlQueryRepository<T>(DatabaseOptions options) : ISqlQueryRepository<T> where T : class, new()
{
    public async Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default)
    {
        var telemetry = PasseroTelemetry.Start("repository", "sql-query", OrmEngine.Dapper);
        var outcome = OperationOutcome.Failed;
        long? rowCount = null;
        try
        {
            ArgumentNullException.ThrowIfNull(query);
            options.Authorization?.AuthorizeSql<T>(query);
            options.Validate();
            cancellationToken.ThrowIfCancellationRequested();
            var parameters = new DynamicParameters();
            foreach (var p in query.Parameters)
                parameters.Add(p.Name, p.Value, p.Type, size: p.Size, precision: p.Precision, scale: p.Scale);
            await using var connection = DapperRepository<T>.CreateConnection(options);
            await connection.OpenAsync(cancellationToken);
            var command = new CommandDefinition(query.CommandText, parameters,
                commandTimeout: query.CommandTimeout ?? options.CommandTimeout, cancellationToken: cancellationToken);
            await using var reader = await connection.ExecuteReaderAsync(command);
            var names = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
            if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length ||
                SqlProjection<T>.Properties.Any(p => !names.Contains(p.Name, StringComparer.OrdinalIgnoreCase)))
                throw new InvalidOperationException("SQL result aliases must uniquely include every projected CLR property.");
            var parse = reader.GetRowParser<T>();
            var rows = new List<T>();
            while (await reader.ReadAsync(cancellationToken)) rows.Add(parse(reader));
            var result = rows;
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
}
