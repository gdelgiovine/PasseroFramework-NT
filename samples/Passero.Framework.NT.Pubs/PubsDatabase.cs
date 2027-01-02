using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

namespace Passero.Framework.NT.Pubs;

[Table("publishers")]
public sealed class Publisher
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(4)]
    public string pub_id { get; set; } = "";
    [Required, StringLength(40)] public string pub_name { get; set; } = "";
    [StringLength(20)] public string city { get; set; } = "";
    [StringLength(2)] public string state { get; set; } = "";
    [StringLength(30)] public string country { get; set; } = "";
}

[Table("titles")]
public sealed class Title
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(6)]
    public string title_id { get; set; } = "";
    [Required, StringLength(80)] public string title { get; set; } = "";
    [Required, StringLength(4)] public string pub_id { get; set; } = "";
    [Required, StringLength(12)] public string type { get; set; } = "business";
    [Range(typeof(decimal), "0", "999999")] public decimal price { get; set; }
    [Range(0, int.MaxValue)] public int ytd_sales { get; set; }
    [NotMapped] public string Description => title;
    [NotMapped] public int Qty => ytd_sales;
    [NotMapped] public decimal Total => price * ytd_sales;
}

[Table("sales"), PrimaryKey(nameof(stor_id), nameof(ord_num), nameof(title_id))]
public sealed class Sale
{
    [Required, StringLength(4)] public string stor_id { get; set; } = "";
    [Required, StringLength(20)] public string ord_num { get; set; } = "";
    [Required, StringLength(6)] public string title_id { get; set; } = "";
    [Range(1, 32767)] public int qty { get; set; } = 1;
    [Required, StringLength(12)] public string payterms { get; set; } = "Net 30";
}

/// <summary>Isolated Pubs-inspired teaching data. No production connection or credentials.</summary>
public sealed class PubsDatabase : IAsyncDisposable
{
    private readonly string _file;
    public DatabaseOptions Options { get; }
    private PubsDatabase(string file)
    {
        _file = file;
        Options = new(DatabaseProvider.Sqlite, new SqliteConnectionStringBuilder
        { DataSource = file, Pooling = false, ForeignKeys = true }.ToString());
    }

    public static async Task<PubsDatabase> CreateAsync(CancellationToken ct = default)
    {
        var db = new PubsDatabase(Path.Combine(Path.GetTempPath(), $"passero-pubs-{Guid.NewGuid():N}.sqlite"));
        try
        {
            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = db._file, Pooling = false, ForeignKeys = true }.ToString());
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE publishers (pub_id TEXT PRIMARY KEY NOT NULL, pub_name TEXT NOT NULL,
                    city TEXT NOT NULL, state TEXT NOT NULL, country TEXT NOT NULL);
                CREATE TABLE titles (title_id TEXT PRIMARY KEY NOT NULL, title TEXT NOT NULL, pub_id TEXT NOT NULL,
                    type TEXT NOT NULL, price TEXT NOT NULL, ytd_sales INTEGER NOT NULL,
                    FOREIGN KEY(pub_id) REFERENCES publishers(pub_id));
                CREATE TABLE sales (stor_id TEXT NOT NULL, ord_num TEXT NOT NULL, title_id TEXT NOT NULL,
                    qty INTEGER NOT NULL CHECK(qty > 0), payterms TEXT NOT NULL,
                    PRIMARY KEY(stor_id, ord_num, title_id), FOREIGN KEY(title_id) REFERENCES titles(title_id));
                INSERT INTO publishers VALUES ('0736','New Moon Books','Boston','MA','USA'),
                    ('0877','Binnet & Hardley','Washington','DC','USA'),
                    ('1389','Algodata Infosystems','Berkeley','CA','USA');
                INSERT INTO titles VALUES ('BU1032','Business data essentials','0736','business','19.99',120),
                    ('BU1111','Practical database design','0736','business','29.95',85),
                    ('PC1035','Modern application architecture','1389','popular_comp','24.50',92),
                    ('PS1372','Understanding organizations','0877','psychology','14.99',42);
                INSERT INTO sales VALUES ('6380','ORD-101','BU1032',12,'Net 30'),
                    ('7066','ORD-102','BU1032',5,'Net 60'),
                    ('6380','ORD-103','BU1111',8,'Net 30'),
                    ('7066','ORD-104','PC1035',10,'Net 30');
                """;
            await command.ExecuteNonQueryAsync(ct);
            return db;
        }
        catch { await db.DisposeAsync(); throw; }
    }

    public IRepositoryFactory Factory(OrmEngine engine, DataAuthorization authorization)
        => engine == OrmEngine.EntityFrameworkCore
            ? new EfRepositoryFactory(Options with { Authorization = authorization })
            : new DapperRepositoryFactory(Options with { Authorization = authorization });
    public ValueTask DisposeAsync() { File.Delete(_file); return ValueTask.CompletedTask; }
}

public sealed class DemoPolicy : IDataAuthorizationPolicy
{
    public DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation)
        => (model == typeof(Publisher) || model == typeof(Title) || model == typeof(Sale)) &&
           operation != DataOperation.SqlRead &&
           (identity.SubjectId == "editor" || (identity.SubjectId == "reader" && operation == DataOperation.Read))
            ? DataGrant.All() : null;

    // Fixture identity only. An actual application must authenticate the principal itself.
    public static ClaimsPrincipal Principal(bool readOnly) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, readOnly ? "reader" : "editor")], "isolated-demo"));
}

public static class PubsQueries
{
    public static QbeField<Publisher>[] Publishers =>
        [QbeField<Publisher>.Create(nameof(Publisher.pub_id), p => p.pub_id, "Publisher ID"),
         QbeField<Publisher>.Create(nameof(Publisher.pub_name), p => p.pub_name, "Publisher"),
         QbeField<Publisher>.Create(nameof(Publisher.city), p => p.city, "City"),
         QbeField<Publisher>.Create(nameof(Publisher.state), p => p.state, "State"),
         QbeField<Publisher>.Create(nameof(Publisher.country), p => p.country, "Country")];
    public static QbeField<Title>[] Titles =>
        [QbeField<Title>.Create(nameof(Title.title_id), p => p.title_id, "Title ID"),
         QbeField<Title>.Create(nameof(Title.title), p => p.title, "Title"),
         QbeField<Title>.Create(nameof(Title.pub_id), p => p.pub_id, "Publisher ID"),
         QbeField<Title>.Create(nameof(Title.type), p => p.type, "Category"),
         QbeField<Title>.Create(nameof(Title.price), p => p.price, "Price"),
         QbeField<Title>.Create(nameof(Title.ytd_sales), p => p.ytd_sales, "YTD sales")];
    public static QbeField<Sale>[] Sales =>
        [QbeField<Sale>.Create(nameof(Sale.stor_id), p => p.stor_id, "Store ID"),
         QbeField<Sale>.Create(nameof(Sale.ord_num), p => p.ord_num, "Order"),
         QbeField<Sale>.Create(nameof(Sale.title_id), p => p.title_id, "Title ID"),
         QbeField<Sale>.Create(nameof(Sale.qty), p => p.qty, "Quantity"),
         QbeField<Sale>.Create(nameof(Sale.payterms), p => p.payterms, "Terms")];

    public static QuerySpec ForPublisher(string id) => new(Filters: [new(nameof(Title.pub_id), id)]);
    public static QuerySpec ForTitle(string id) => new(Filters: [new(nameof(Sale.title_id), id)]);

    public static async Task<string> AddCatalogAsync(PasseroSession session, CancellationToken ct = default)
    {
        // Explicit application keys; dependent references are bound by the shared UoW.
        string suffix = Guid.NewGuid().ToString("N")[..3].ToUpperInvariant();
        string publisherId = "D" + suffix;
        await using var unit = session.CreateUnitOfWork();
        var publisher = unit.Enqueue<Publisher>([new(ChangeKind.Insert, new Publisher
        { pub_id = publisherId, pub_name = "Demo publisher " + suffix, city = "Teramo", state = "TE", country = "Italy" })]);
        var title = unit.EnqueueDependent<Publisher, Title>(publisher, 0,
            [new(ChangeKind.Insert, new Title { title_id = "T-" + suffix, title = "Dependent title " + suffix, price = 12.50m, ytd_sales = 2 })],
            new ForeignKeyBinding(nameof(Publisher.pub_id), nameof(Title.pub_id)));
        var sale = unit.EnqueueDependent<Title, Sale>(title, 0,
            [new(ChangeKind.Insert, new Sale { stor_id = "6380", ord_num = "DEMO-" + suffix, qty = 2 })],
            new ForeignKeyBinding(nameof(Title.title_id), nameof(Sale.title_id)));
        var committed = await unit.CommitWithResultAsync(ct);
        committed.ThrowIfFailed();
        if (!committed.IsCommitted) throw new InvalidOperationException(committed.ResultMessage);
        if (committed.Warning) Console.WriteLine(committed.ResultMessage);
        if (sale.Values.Single().title_id != title.Values.Single().title_id)
            throw new InvalidOperationException("Dependent title key not committed.");
        return publisher.Values.Single().pub_id;
    }
}
