using System.Data;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class CustomSqlTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    public static async Task RunSqliteAsync()
    {
        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            var path = Path.Combine(Path.GetTempPath(), $"passero-custom-sql-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
                await using (var ctx = new PasseroDbContext<Customer>(EfRepositoryFactory.CreateOptions<Customer>(options)))
                    await ctx.Database.EnsureCreatedAsync();
                IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                await RunAsync(factory, options.Provider);
                Console.WriteLine($"PASS custom SQL/CTE/JOIN/parameters/VM: {engine}");
            }
            finally { File.Delete(path); }
        }
        await Expect<ArgumentException>(() => Task.FromResult(new SqlQuerySpec("SELECT 1; DELETE FROM X")));
        await Expect<ArgumentException>(() => Task.FromResult(new SqlQuerySpec("WITH x AS (DELETE FROM X RETURNING ID) SELECT ID FROM x")));
        await Expect<ArgumentException>(() => Task.FromResult(new SqlQuerySpec("SELECT 1 INTO X")));
        await Expect<ArgumentException>(() => Task.FromResult(new SqlQuerySpec("SELECT @x", [new("x", null)])));
        await Expect<ArgumentException>(() => Task.FromResult(new SqlQuerySpec("SELECT @x", [new("x", 1), new("X", 2)])));
        var literal = new SqlQuerySpec("SELECT 'text; DELETE literal' AS Label;");
        Check(!literal.CommandText.EndsWith(';'), "Only trailing statement terminator is stripped");
        var data = new byte[] { 1, 2 };
        var snapshot = new SqlQuerySpec("SELECT @x", [new("x", data, DbType.Binary)]);
        data[0] = 9;
        ((byte[])snapshot.Parameters[0].Value!)[0] = 8;
        Check(((byte[])snapshot.Parameters[0].Value!)[0] == 1, "Binary parameters are independently snapshotted");
        Check(!snapshot.ToString().Contains("SELECT") && !new SqlQueryParameter("secret", "private").ToString().Contains("private"), "SQL and values are redacted");
    }

    public static async Task RunAsync(IRepositoryFactory factory, DatabaseProvider provider)
    {
        const string input = "O'Reilly; -- literal";
        var repo = factory.Create<Customer>();
        await repo.ApplyAsync([new(ChangeKind.Insert, new() { Id = 901, Name = input, City = "Rome" }),
            new(ChangeKind.Insert, new() { Id = 902, Name = "Partner", City = null })]);
        var dialect = new SqlDialect(provider);
        string Q(string name) => dialect.Quote(name);
        string P(string name) => dialect.Parameter(name);

        // Keyless DTO with computed projection and a real join.
        var projections = ((ISqlQueryRepositoryFactory)factory).CreateSqlQuery<CustomerJoinResult>();
        var join = new SqlQuerySpec($"""
            SELECT a.{Q("ID")} AS {Q(nameof(CustomerJoinResult.CustomerId))},
                   a.{Q("DISPLAY_NAME")} AS {Q(nameof(CustomerJoinResult.CustomerName))},
                   b.{Q("DISPLAY_NAME")} AS {Q(nameof(CustomerJoinResult.PartnerName))},
                   b.{Q("CITY")} AS {Q(nameof(CustomerJoinResult.PartnerCity))}
            FROM {Q("PASSERO_CUSTOMERS")} a
            JOIN {Q("PASSERO_CUSTOMERS")} b ON b.{Q("ID")} = {P("partner")}
            WHERE a.{Q("ID")} = {P("id")} AND a.{Q("DISPLAY_NAME")} = {P("name")}
              AND (b.{Q("CITY")} = {P("city")} OR {P("city")} IS NULL)
            """,
            [new("partner", 902, DbType.Int32), new("id", 901, DbType.Int32),
                new("name", input, DbType.String, Size: 120), new("city", null, DbType.String, Size: 100)], 20);
        var row = (await projections.QuerySqlAsync(join)).Single();
        Check(row.CustomerId == 901 && row.CustomerName == input && row.PartnerName == "Partner" && row.PartnerCity is null,
            "JOIN, projected aliases, bound literal and typed NULL");

        var composedJoin = new QueryBuilder<CustomerJoinResult>()
            .Where(Criterion.Where(nameof(CustomerJoinResult.CustomerName), "O'Reilly%", FilterOperator.Like))
            .OrderBy(nameof(CustomerJoinResult.CustomerId)).Seek(1).Compose(join, provider);
        Check((await projections.QuerySqlAsync(composedJoin)).Single().CustomerId == 901, "Outer QBE over base JOIN");

        var cte = new SqlQuerySpec($"""
            WITH selected_rows AS (
                SELECT {Q("ID")}, {Q("DISPLAY_NAME")}, {Q("CITY")}
                FROM {Q("PASSERO_CUSTOMERS")} WHERE {Q("ID")} = {P("id")}
            )
            SELECT {Q("ID")} AS {Q(nameof(Customer.Id))}, {Q("DISPLAY_NAME")} AS {Q(nameof(Customer.Name))},
                   {Q("CITY")} AS {Q(nameof(Customer.City))} FROM selected_rows
            """, [new("id", 901, DbType.Int32)]);
        // Mapped entity has different physical column names from CLR property names.
        var mapped = (ISqlQueryRepository<Customer>)repo;
        var customer = (await mapped.QuerySqlAsync(cte)).Single();
        Check(customer.Id == 901 && customer.Name == input && customer.City == "Rome", "Mapped entity SQL alias and CTE");

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Expect<OperationCanceledException>(() => projections.QuerySqlAsync(join, cancelled.Token));

        var vm = new ViewModel<Customer>(repo);
        await vm.LoadSqlAsync(cte);
        Check(vm.IsReadOnlyQuery && vm.ModelItem?.Id == 901 && vm.Count == 1, "ViewModel SQL result");
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        await Expect<InvalidOperationException>(() => vm.DeleteAsync());
        await Expect<InvalidOperationException>(() => vm.SaveBatchAsync([]));
        await Expect<InvalidOperationException>(() => Task.FromResult(vm.CreateBatchEdit(0)));
        await Expect<InvalidOperationException>(() => { vm.AddNew(); return Task.CompletedTask; });
        await vm.ReloadAsync();
        Check(vm.ModelItem?.Name == input && vm.IsReadOnlyQuery, "Reload uses current custom SQL");
        await vm.LoadAsync(new(Filters: [new(nameof(Customer.Id), 901)]));
        Check(!vm.IsReadOnlyQuery && vm.ModelItem?.Id == 901, "Ordinary table query restores edit mode");
        vm.ModelItem!.Name = "Changed";
        await vm.SaveAsync();
        Check((await repo.QueryAsync(new(Filters: [new(nameof(Customer.Id), 901)]))).Single().Name == "Changed",
            "Existing CRUD unchanged after custom read");
        await repo.ApplyAsync([new(ChangeKind.Delete, new() { Id = 901 }), new(ChangeKind.Delete, new() { Id = 902 })]);
        Console.WriteLine($"PASS custom SQL repository/CTE/JOIN/mapped ViewModel: {provider}/{factory.GetType().Name}");
    }
}

public sealed class CustomerJoinResult
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string PartnerName { get; set; } = "";
    public string? PartnerCity { get; set; }
}
