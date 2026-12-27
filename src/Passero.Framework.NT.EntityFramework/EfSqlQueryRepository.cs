using Microsoft.EntityFrameworkCore;

namespace Passero.Framework.NT.EntityFramework;

/// <summary>Keyless EF model for a SQL result, isolated from the editable entity model.</summary>
internal sealed class SqlProjectionContext<T>(DbContextOptions<SqlProjectionContext<T>> options) : DbContext(options)
    where T : class, new()
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        var entity = builder.Entity<T>();
        entity.HasNoKey();
        entity.ToView("PASSERO_SQL_PROJECTION");
        foreach (var p in SqlProjection<T>.Properties)
            entity.Property(p.PropertyType, p.Name).HasColumnName(p.Name).ValueGeneratedNever();
    }
}

public sealed class EfSqlQueryRepository<T>(DatabaseOptions options) : ISqlQueryRepository<T> where T : class, new()
{
    public async Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default)
    {
        var telemetry = PasseroTelemetry.Start("repository", "sql-query", OrmEngine.EntityFrameworkCore);
        var outcome = OperationOutcome.Failed;
        long? rowCount = null;
        try
        {
            ArgumentNullException.ThrowIfNull(query);
            options.Authorization?.AuthorizeSql<T>(query);
            cancellationToken.ThrowIfCancellationRequested();
            var builder = new DbContextOptionsBuilder<SqlProjectionContext<T>>();
            EfRepositoryFactory.Configure(builder, options);
            await using var db = new SqlProjectionContext<T>(builder.Options);
            db.Database.SetCommandTimeout(query.CommandTimeout ?? options.CommandTimeout);
            await using var command = db.Database.GetDbConnection().CreateCommand();
            var parameters = query.Parameters.Select(p =>
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = p.Name;
                parameter.Value = p.Value ?? DBNull.Value;
                if (p.Type is { } type) parameter.DbType = type;
                if (p.Size is { } size) parameter.Size = size;
                if (p.Precision is { } precision) parameter.Precision = precision;
                if (p.Scale is { } scale) parameter.Scale = scale;
                return (object)parameter;
            }).ToArray();
            // FromSqlRaw interprets braces as composite-format placeholders.
            var sql = query.CommandText.Replace("{", "{{").Replace("}", "}}");
            var result = await db.Set<T>().FromSqlRaw(sql, parameters).AsNoTracking().ToListAsync(cancellationToken);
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
