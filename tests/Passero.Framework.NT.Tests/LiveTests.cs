using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class LiveTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static async Task Expect<TException>(Func<Task> action) where TException : Exception
    {
        try { await action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}");
    }

    private static DbConnection Connect(DatabaseOptions options) => options.Provider switch
    {
        DatabaseProvider.SqlServer => new SqlConnection(options.ConnectionString),
        DatabaseProvider.Oracle => new OracleConnection(options.ConnectionString),
        DatabaseProvider.MySql => new MySqlConnection(options.ConnectionString),
        DatabaseProvider.PostgreSql => new NpgsqlConnection(options.ConnectionString),
        _ => throw new ArgumentOutOfRangeException(nameof(options))
    };

    public static async Task RunAsync(string providerName)
    {
        if (!Enum.TryParse<DatabaseProvider>(providerName, out var provider) ||
            provider == DatabaseProvider.Sqlite || !Enum.IsDefined(provider))
            throw new ArgumentException("Select a supported server DBMS.");
        var connectionString = Environment.GetEnvironmentVariable("PASSERO_LIVE_CONNECTION");
        if (Environment.GetEnvironmentVariable("PASSERO_LIVE_DISPOSABLE") != "1" ||
            string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("LIVE requires an empty disposable database and explicit PASSERO_LIVE_DISPOSABLE=1.");
        var options = new DatabaseOptions(provider, connectionString, 60);
        // Oracle startup can take several minutes. Only readiness is retried, never a failed test.
        using var startup = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        while (true)
        {
            await using var connection = Connect(options);
            try { await connection.OpenAsync(startup.Token); break; }
            catch (DbException) when (!startup.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), startup.Token);
            }
        }

        await using var fixture = Connect(options);
        await fixture.OpenAsync();
        Console.WriteLine($"LIVE {provider}, server {fixture.ServerVersion}");
        var ddl = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Live", $"{provider}.sql"));
        foreach (var statement in ddl.Split("-- batch", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            await ExecuteAsync(fixture, statement);

        foreach (var statement in MasterDetailTests.Schema(provider))
            await ExecuteAsync(fixture, statement);

        await SchemaUtilityTests.RunProviderAsync(options, () => Connect(options));

        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            IRepositoryFactory dapper = new DapperRepositoryFactory(options);
            IRepositoryFactory ef = new EfRepositoryFactory(options);
            var factory = engine == OrmEngine.Dapper ? dapper : ef;
            var other = engine == OrmEngine.Dapper ? ef : dapper;
            Console.WriteLine($"RUN {provider}/{engine}");
            Console.WriteLine("  CRUD/MVVM");
            await CrudAsync(factory, other);
            await BatchUpdateTests.RunAsync(factory.Create<Customer>(), other.Create<Customer>());
            await CollectionEditingTests.RunAsync(factory.Create<Customer>(), other.Create<Customer>());
            await ExecutionResultTests.RunAsync((IUnitOfWorkFactory)factory);
            Console.WriteLine("  Custom SQL projections / JOIN / CTE");
            await CustomSqlTests.RunAsync(factory, provider);
            Console.WriteLine("  F04 nested QBE / keyset / SQL composition");
            await QueryBuilderTests.RunAsync(factory, provider);
            Console.WriteLine("  Identity/managed concurrency");
            await VersionAsync(factory, other);
            await CollectionEditingTests.RunVersionedAsync(factory.Create<VersionedRecord>(), other.Create<VersionedRecord>());
            Console.WriteLine("  Composite keys");
            await CompositeAsync(factory, other);
            Console.WriteLine("  Annotations/decimal");
            await AnnotationAsync(factory, other);
            Console.WriteLine("  Computed columns/binary concurrency");
            await GeneratedAsync(factory, other, provider);
            Console.WriteLine("  Mutable primary keys / original shadows");
            await MutableKeyTests.RunAsync(factory, other);
            Console.WriteLine("  F07 shared multi-model transaction");
            await UnitOfWorkTests.RunAsync((IUnitOfWorkFactory)factory, other);
            await MasterDetailTests.RunAsync((IUnitOfWorkFactory)factory, other);
            await HybridTests.RunAsync(options, engine);
            await LifecycleTests.RunProviderAsync(options, engine);
            await SessionTests.RunProviderAsync(options, engine);
            await PerformanceTests.RunProviderAsync(options, engine);
            await SecurityTests.RunProviderAsync(options, engine);
            Console.WriteLine($"PASS LIVE {provider}/{engine}: CRUD, MVVM, QBE, paging, identity, composite keys, validation, decimal, concurrency, generated values, rollback");
            // Only tables created by this invocation are cleared; never drop or modify an existing schema.
            var dialect = new SqlDialect(provider);
            foreach (var table in MasterDetailTests.Tables.Concat(new[] { "PASSERO_CUSTOMERS", "VERSIONED_RECORD", "COMPOSITE_RECORD", "ANNOTATED_MODEL", "LIVE_GENERATED_LINE", "MUTABLE_KEY_RECORD" }))
                await ExecuteAsync(fixture, $"DELETE FROM {dialect.Quote(table)}");
        }
    }

    private static async Task ExecuteAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 60;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task CrudAsync(IRepositoryFactory factory, IRepositoryFactory other)
    {
        var repo = factory.Create<Customer>();
        var reader = other.Create<Customer>();
        await repo.ApplyAsync([new(ChangeKind.Insert, new() { Id = 1, Name = "Existing", City = "Rome" }),
            new(ChangeKind.Insert, new() { Id = 2, Name = "Second", City = null })]);
        var vm = new ViewModel<Customer>(repo);
        await vm.LoadAsync();
        Check(vm.Count == 2 && vm.ModelItem?.Id == 1, "Load");
        vm.AddNew();
        Check(vm.AddNewState && vm.ModelItem?.Id == 0 && vm.ModelItem.Name == "", "Blank AddNew");
        Check(vm.ModelItems[0].Name == "Existing", "Existing rows unaffected");
        vm.Undo();
        Check(vm.ModelItem?.Id == 1 && !vm.IsDirty, "Undo new");
        vm.ModelItem!.Name = "Updated";
        await vm.SaveAsync();
        Check((await reader.QueryAsync(new(Filters: [new(nameof(Customer.Id), 1)]))).Single().Name == "Updated", "Cross-ORM update");
        vm.AddNew();
        vm.ModelItem!.Id = 3;
        vm.ModelItem.Name = "Third";
        await vm.SaveAsync();
        Check(vm.Count == 3 && !vm.IsDirty, "Save new");
        vm.ModelItem!.Id = 30;
        Check(vm.ModelItemShadow?.Id == 3 && vm.IsDirty, "Single key edit preserves shadow");
        await vm.SaveAsync();
        Check(vm.ModelItemShadow?.Id == 30 && !vm.IsDirty &&
            (await reader.QueryAsync(new(Filters: [new(nameof(Customer.Id), 3)]))).Count == 0, "Single key updated in place");
        await vm.DeleteAsync();
        Check((await reader.QueryAsync(new())).Count == 2, "Delete");
        Check((await reader.QueryAsync(new(1, 1))).Single().Id == 2, "Stable offset paging");
        Check((await reader.QueryAsync(new(Filters: [new(nameof(Customer.City), null)]))).Single().Id == 2, "NULL filter");
        Check((await reader.QueryAsync(new(Filters: [new(nameof(Customer.Name), "x' OR 1=1 --")]))).Count == 0, "Parameterized filter");
        // Duplicate must fail and first operation must be rolled back.
        Task DuplicateBatch() => repo.ApplyAsync([new(ChangeKind.Insert, new() { Id = 4, Name = "Rollback" }),
            new(ChangeKind.Insert, new() { Id = 1, Name = "Duplicate" })]);
        if (factory is DapperRepositoryFactory) await Expect<DbException>(DuplicateBatch);
        else await Expect<DbUpdateException>(DuplicateBatch);
        Check((await reader.QueryAsync(new())).Count == 2, "Atomic rollback");
    }

    private static async Task VersionAsync(IRepositoryFactory factory, IRepositoryFactory other)
    {
        var repo = factory.Create<VersionedRecord>();
        var reader = other.Create<VersionedRecord>();
        var vm = new ViewModel<VersionedRecord>(repo);
        await vm.LoadAsync();
        vm.AddNew();
        vm.ModelItem!.Name = "First";
        await vm.SaveAsync();
        var key = vm.ModelItem!.Id;
        Check(key > 0 && vm.ModelItem.Version == 1 && !vm.IsDirty, "Identity and initial version");
        var stale = (await reader.QueryAsync(new())).Single();
        var original = EntityMap<VersionedRecord>.Instance.Clone(stale);
        vm.ModelItem.Name = "Winner";
        await vm.SaveAsync();
        Check(vm.ModelItem!.Version == 2, "Managed version increment");
        vm.ModelItem.Id = key + 100;
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        vm.Undo();
        Check(vm.ModelItem!.Id == key, "Generated identity remains immutable");
        stale.Name = "Loser";
        await Expect<DBConcurrencyException>(() => reader.ApplyAsync([new(ChangeKind.Update, stale, original)]));
        await Expect<DBConcurrencyException>(() => reader.ApplyAsync([new(ChangeKind.Delete, original, original)]));
        vm.AddNew();
        vm.ModelItem!.Name = "Second";
        await vm.SaveAsync();
        var rows = await reader.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Id), key, FilterOperator.GreaterThan),
            new(nameof(VersionedRecord.Name), "Winner")], Sorts: [new(nameof(VersionedRecord.Id), true)], Match: FilterMatch.Any));
        Check(rows.Count == 2 && rows[0].Id > rows[1].Id && rows[1].Name == "Winner", "OR, range, sorting and stale update rejection");
        var input = new VersionedRecord { Name = "Rolled back" };
        await Expect<DBConcurrencyException>(() => repo.ApplyAsync([new(ChangeKind.Insert, input), new(ChangeKind.Delete, original, original)]));
        Check(input.Id == 0 && input.Version == 0 && (await reader.QueryAsync(new())).Count == 2, "Rollback with generated identity/version");
        await vm.DeleteAsync();
        Check((await reader.QueryAsync(new())).Count == 1, "Versioned delete");
    }

    private static async Task CompositeAsync(IRepositoryFactory factory, IRepositoryFactory other)
    {
        var repo = factory.Create<CompositeRecord>();
        var reader = other.Create<CompositeRecord>();
        await repo.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = 1, Code = 1, Label = "A" }),
            new(ChangeKind.Insert, new() { Tenant = 2, Code = 1, Label = "B" }),
            new(ChangeKind.Insert, new() { Tenant = 1, Code = 2, Label = null })]);
        var row = (await reader.QueryAsync(new())).First();
        var original = EntityMap<CompositeRecord>.Instance.Clone(row);
        row.Label = "Updated";
        await repo.ApplyAsync([new(ChangeKind.Update, row, original)]);
        var rows = await reader.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Label), "Updated", FilterOperator.NotEqual)]));
        Check(rows.Count == 2 && rows.Any(x => x.Label is null), "Nullable inequality");
        var updated = EntityMap<CompositeRecord>.Instance.Clone(row);
        row.Tenant = 3;
        await repo.ApplyAsync([new(ChangeKind.Update, row, updated)]);
        Check((await reader.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Tenant), 3)]))).Single().Label == "Updated", "Composite key component updated");
        await repo.ApplyAsync([new(ChangeKind.Delete, row)]);
        Check((await reader.QueryAsync(new())).Count == 2, "Composite key delete");
    }

    private static async Task AnnotationAsync(IRepositoryFactory factory, IRepositoryFactory other)
    {
        var repo = factory.Create<AnnotatedModel>();
        var vm = new ViewModel<AnnotatedModel>(repo);
        await vm.LoadAsync();
        vm.AddNew();
        var item = vm.ModelItem!;
        item.Id = 1;
        item.Code = "ABCDE";
        item.Mandatory = null!;
        item.Amount = 1000.001m;
        item.Quantity = 0;
        item.Confirmation = "bad";
        Check(vm.ValidateCurrent().Count >= 5, "Model validation");
        await Expect<ModelValidationException>(() => vm.SaveAsync());
        Check(vm.IsDirty && (await repo.QueryAsync(new())).Count == 0, "Invalid write rejected");
        item.Code = "AB12";
        item.Mandatory = "Value";
        item.Amount = 999.9900m;
        item.Quantity = 1;
        item.Confirmation = "AB12";
        await vm.SaveAsync();
        Check((await other.Create<AnnotatedModel>().QueryAsync(new())).Single().Amount == 999.99m, "Decimal precision");
    }

    private static async Task GeneratedAsync(IRepositoryFactory factory, IRepositoryFactory other, DatabaseProvider provider)
    {
        var repo = factory.Create<LiveGeneratedLine>();
        var reader = other.Create<LiveGeneratedLine>();
        var vm = new ViewModel<LiveGeneratedLine>(repo);
        await vm.LoadAsync();
        vm.AddNew();
        vm.ModelItem!.Qty = 2;
        vm.ModelItem.Price = 15;
        Check(vm.ValidateCurrent().Count == 0, "Generated required fields skipped before insert");
        await vm.SaveAsync();
        var current = vm.ModelItem!;
        Check(current.Id > 0 && current.Total == 30 && current.Label == "Line 2" &&
            current.Token.Length == (provider == DatabaseProvider.SqlServer ? 8 : 16) && !vm.IsDirty, "Generated values after insert");
        var token = current.Token.ToArray();
        var stale = (await reader.QueryAsync(new())).Single();
        var original = EntityMap<LiveGeneratedLine>.Instance.Clone(stale);
        current.Qty = 3;
        await vm.SaveAsync();
        var db = (await reader.QueryAsync(new())).Single();
        Check(db.Total == 45 && db.Label == "Line 3" && !db.Token.SequenceEqual(token) &&
            db.Token.SequenceEqual(vm.ModelItem!.Token), "Generated values after update");
        stale.Price = 20;
        await Expect<DBConcurrencyException>(() => reader.ApplyAsync([new(ChangeKind.Update, stale, original)]));
        await Expect<DBConcurrencyException>(() => reader.ApplyAsync([new(ChangeKind.Delete, original, original)]));
        vm.ModelItem.Total = 99;
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        vm.Undo();
        vm.ModelItem!.Token[0] ^= 0xFF;
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        vm.Undo();
        Check(vm.ModelItem!.Token.SequenceEqual(db.Token), "Binary snapshot undo");
        var input = new LiveGeneratedLine { Qty = 1, Price = 1 };
        await Expect<DBConcurrencyException>(() => repo.ApplyAndReturnAsync([new(ChangeKind.Insert, input),
            new(ChangeKind.Delete, original, original)]));
        Check(input.Id == 0 && input.Token.Length == 0 && input.Label is null &&
            (await reader.QueryAsync(new())).Count == 1, "Generated values do not leak on rollback");
        var partial = vm.CreateBatchEdit(0);
        partial.Item.Price = 16;
        Check(await vm.SaveBatchAsync([partial]) == 1 && vm.ModelItemShadow!.Total == 48 &&
            !vm.ModelItemShadow.Token.SequenceEqual(partial.Original.Token) &&
            partial.Item.Token.SequenceEqual(partial.Original.Token), "F06 timestamp and computed refresh");
        await vm.DeleteAsync();
        Check((await reader.QueryAsync(new())).Count == 0, "Current timestamp delete");
    }
}

[GenerateEntityMetadata]
[Table("LIVE_GENERATED_LINE")]
public sealed class LiveGeneratedLine
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity), Column("Line ID")]
    public int Id { get; set; }
    [Range(1, 100), Column("Unit-Qty")] public int Qty { get; set; }
    [Range(1, 100), Column("Price Value")] public int Price { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.Computed), Column("Total Value")] public int Total { get; set; }
    [Required, MaxLength(20), Unicode(false), DatabaseGenerated(DatabaseGeneratedOption.Computed), Column("Line Label")] public string? Label { get; set; }
    [Timestamp, MaxLength(16), Column("Row Token")] public byte[] Token { get; set; } = [];
}

