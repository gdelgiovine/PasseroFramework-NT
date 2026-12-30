using Microsoft.Data.Sqlite;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

namespace Passero.Framework.NT.PasseroDemo.Fixtures;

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

    // Connecting does not create, drop or initialize the external schema. The caller owns its lifecycle.
    public static PasseroSession OpenSession(DatabaseOptions database, OrmEngine engine, bool readOnly = false)
    {
        var context = new PasseroSessionContext(Guid.NewGuid(), readOnly ? "reader" : "editor");
        var options = database with { Authorization = new DataAuthorization(context, new FixturePolicy()) };
        IRepositoryFactory factory = engine switch
        {
            OrmEngine.Dapper => new DapperRepositoryFactory(options),
            OrmEngine.EntityFrameworkCore => new EfRepositoryFactory(options),
            _ => throw new ArgumentOutOfRangeException(nameof(engine))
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
