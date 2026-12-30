using Microsoft.Data.Sqlite;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Hybrid;

namespace Passero.Framework.NT.PasseroDemo.Fixtures;

public enum DemoOrmMode { Dapper, EntityFrameworkCore, Hybrid }

/// <summary>Disposable synthetic database, distinct from F19 regression Pubs. Close all
/// sessions before disposing the database. No external credentials or production data.</summary>
public sealed class DemoDatabase : IAsyncDisposable
{
    private readonly string _file;
    public DatabaseOptions Options { get; }

    private DemoDatabase(string file)
    {
        _file = file;
        Options = new(DatabaseProvider.Sqlite, new SqliteConnectionStringBuilder
        { DataSource = file, Pooling = false, ForeignKeys = true }.ToString());
    }

    public static async Task<DemoDatabase> CreateAsync(CancellationToken ct = default)
    {
        var db = new DemoDatabase(Path.Combine(Path.GetTempPath(), $"passero-demo-{Guid.NewGuid():N}.sqlite"));
        try
        {
            await using var connection = new SqliteConnection(db.Options.ConnectionString);
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            using var stream = typeof(DemoDatabase).Assembly.GetManifestResourceStream("PasseroDemo.sqlite.sql")
                ?? throw new InvalidOperationException("Missing demo schema resource.");
            using var reader = new StreamReader(stream);
            command.CommandText = await reader.ReadToEndAsync(ct);
            await command.ExecuteNonQueryAsync(ct);
            return db;
        }
        catch { await db.DisposeAsync(); throw; }
    }

    public PasseroSession OpenSession(OrmEngine engine, bool readOnly = false)
        => OpenSession(Options, engine, readOnly);

    public PasseroSession OpenSession(DemoOrmMode mode, bool readOnly = false)
        => OpenSession(Options, mode, readOnly);

    public static PasseroSession OpenSession(DatabaseOptions database, OrmEngine engine, bool readOnly = false)
        => OpenSession(database, engine switch
        {
            OrmEngine.Dapper => DemoOrmMode.Dapper,
            OrmEngine.EntityFrameworkCore => DemoOrmMode.EntityFrameworkCore,
            _ => throw new ArgumentOutOfRangeException(nameof(engine))
        }, readOnly);

    // Connecting does not create, drop or initialize the external schema. The caller owns its lifecycle.
    public static PasseroSession OpenSession(DatabaseOptions database, DemoOrmMode mode, bool readOnly = false)
    {
        var context = new PasseroSessionContext(Guid.NewGuid(), readOnly ? "reader" : "editor");
        var options = database with { Authorization = new DataAuthorization(context, new FixturePolicy()) };
        IRepositoryFactory factory = mode switch
        {
            DemoOrmMode.Dapper => new DapperRepositoryFactory(options),
            DemoOrmMode.EntityFrameworkCore => new EfRepositoryFactory(options),
            DemoOrmMode.Hybrid => new HybridRepositoryFactory(options, new Dictionary<Type, OrmEngine>
            {
                [typeof(Author)] = OrmEngine.EntityFrameworkCore,
                [typeof(Title)] = OrmEngine.EntityFrameworkCore,
                [typeof(Salesdetail)] = OrmEngine.EntityFrameworkCore
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        return new(context, factory);
    }

    public ValueTask DisposeAsync() { File.Delete(_file); return ValueTask.CompletedTask; }

    private sealed class FixturePolicy : IDataAuthorizationPolicy
    {
        private static readonly HashSet<Type> Models = [typeof(Publisher), typeof(Author), typeof(Title),
            typeof(Titleauthor), typeof(Roysched), typeof(Store), typeof(Salesmaster), typeof(Salesdetail),
            typeof(Pub_Info), typeof(Discount), typeof(Job), typeof(Employee)];
        public DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation)
            => Models.Contains(model) && operation != DataOperation.SqlRead &&
                (identity.SubjectId == "editor" || identity.SubjectId == "reader" && operation == DataOperation.Read)
                ? DataGrant.All() : null;
    }
}
