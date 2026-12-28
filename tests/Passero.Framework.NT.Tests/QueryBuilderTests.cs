using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class QueryBuilderTests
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
            var path = Path.Combine(Path.GetTempPath(), $"passero-qbe-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
                await using (var ctx = new PasseroDbContext<Customer>(EfRepositoryFactory.CreateOptions<Customer>(options)))
                    await ctx.Database.EnsureCreatedAsync();
                await using (var ctx = new PasseroDbContext<CompositeRecord>(EfRepositoryFactory.CreateOptions<CompositeRecord>(options)))
                    await ctx.Database.ExecuteSqlRawAsync("CREATE TABLE \"COMPOSITE_RECORD\" (\"TENANT\" INTEGER NOT NULL, \"CODE\" INTEGER NOT NULL, \"LABEL\" TEXT NULL, PRIMARY KEY (\"TENANT\", \"CODE\"))");
                IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                await RunAsync(factory, options.Provider);
            }
            finally { File.Delete(path); }
        }
        foreach (var provider in Enum.GetValues<DatabaseProvider>())
        {
            var repo = new DapperRepository<Customer>(new(provider, "not-opened"));
            var query = new QueryBuilder<Customer>().Where(Criterion.Where(nameof(Customer.Name), "x' OR 1=1 --", FilterOperator.Like))
                .Seek(2, 900).Build();
            var sql = repo.BuildQuery(query).Sql;
            Check(!sql.Contains("OR 1=1") && sql.Contains("LIKE") && sql.Contains("ORDER BY") &&
                !sql.Contains(provider == DatabaseProvider.Oracle ? ":offset" : "@offset"), "Bound LIKE and offset-free seek");
        }
    }

    public static async Task RunAsync(IRepositoryFactory factory, DatabaseProvider provider)
    {
        var repo = factory.Create<Customer>();
        Customer[] seed = [
            new() { Id = 911, Name = "Alpha", City = "Rome" },
            new() { Id = 912, Name = "Alpha", City = null },
            new() { Id = 913, Name = "Beta", City = "Rome" },
            new() { Id = 914, Name = "Gamma", City = null },
            new() { Id = 915, Name = "O'Reilly%_![x", City = "Paris" }];
        await repo.ApplyAsync(seed.Select(x => new Change<Customer>(ChangeKind.Insert, x)).ToArray());
        await QbeFormTests.RunEntityAsync(repo);
        await QbeReportTests.RunAsync(repo);
        var range = Criterion.Between(nameof(Customer.Id), 911, 915);
        var nested = new QueryBuilder<Customer>().Where(range).Where(Criterion.Any(
            Criterion.All(Criterion.Where(nameof(Customer.Name), "Al%", FilterOperator.Like), Criterion.IsNull(nameof(Customer.City))),
            Criterion.All(Criterion.In(nameof(Customer.Id), 913, 915), Criterion.IsNotNull(nameof(Customer.City)))))
            .OrderBy(nameof(Customer.Id), true).Build();
        Check((await repo.QueryAsync(nested)).Select(x => x.Id).SequenceEqual(new[] { 915, 913, 912 }), "Nested AND/OR, LIKE/IN/BETWEEN/NULL");
        Check((await repo.QueryAsync(nested with { Offset = 1, Limit = 1 })).Single().Id == 913, "Advanced offset");
        Check((await repo.QueryAsync(new QuerySpec(Filters: [new(nameof(Customer.Id), 912)])
            { Criteria = Criterion.Any(Criterion.IsNull(nameof(Customer.City)), Criterion.Where(nameof(Customer.Id), 911)) })).Single().Id == 912,
            "Legacy filters AND nested criteria");
        Check((await repo.QueryAsync(new QueryBuilder<Customer>().Where(range)
            .Where(Criterion.In(nameof(Customer.City), null, "Paris")).Build())).Select(x => x.Id)
            .SequenceEqual(new[] { 912, 914, 915 }), "IN with explicit null");
        Check((await repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.Where(nameof(Customer.Name), "x' OR 1=1 --", FilterOperator.Like)).Build())).Count == 0,
            "Hostile pattern stays a value");
        Check((await repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.Contains(nameof(Customer.Name), "%_![")).Build())).Single().Id == 915,
            "Literal search escapes percent, underscore, escape character and SQL Server bracket");
        Check((await repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.StartsWith(nameof(Customer.Name), "O'Reilly%")).Build())).Single().Id == 915,
            "Literal starts with");
        Check((await repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.EndsWith(nameof(Customer.Name), "_![x")).Build())).Single().Id == 915,
            "Literal ends with");
        var firstQuery = new QueryBuilder<Customer>().Where(range).OrderBy(nameof(Customer.Id), true).Seek(2).Build();
        var first = await repo.QueryAsync(firstQuery);
        var secondQuery = firstQuery with { Keyset = QueryBuilder<Customer>.Cursor(first.Last(), firstQuery) };
        var second = await repo.QueryAsync(secondQuery);
        var third = await repo.QueryAsync(secondQuery with { Keyset = QueryBuilder<Customer>.Cursor(second.Last(), secondQuery) });
        Check(first.Concat(second).Concat(third).Select(x => x.Id).SequenceEqual(new[] { 915, 914, 913, 912, 911 }), "Keyset pages without gaps or duplicates");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Expect<OperationCanceledException>(() => repo.QueryAsync(firstQuery, cancelled.Token));
        await Expect<ArgumentException>(() => repo.QueryAsync(firstQuery with { Offset = 1 }));
        await Expect<ArgumentException>(() => repo.QueryAsync(firstQuery with { Keyset = new KeysetPage([null]) }));
        await Expect<ArgumentException>(() => repo.QueryAsync(firstQuery with { Keyset = new KeysetPage([911L]) }));
        await Expect<NotSupportedException>(() => repo.QueryAsync(new QueryBuilder<Customer>().OrderBy(nameof(Customer.City)).Seek(2).Build()));
        await Expect<ArgumentException>(() => repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.Where("ID; DROP TABLE", 1)).Build()));
        await Expect<ArgumentException>(() => repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.Any()).Build()));
        await Expect<ArgumentException>(() => repo.QueryAsync(new QueryBuilder<Customer>().Where(Criterion.In(nameof(Customer.Id))).Build()));

        var composite = factory.Create<CompositeRecord>();
        var compositeRows = new[]
        {
            new CompositeRecord { Tenant = 911, Code = 1, Label = "A" },
            new CompositeRecord { Tenant = 912, Code = 1, Label = "B" },
            new CompositeRecord { Tenant = 911, Code = 2, Label = "C" },
            new CompositeRecord { Tenant = 912, Code = 2, Label = "D" }
        };
        await composite.ApplyAsync(compositeRows.Select(x => new Change<CompositeRecord>(ChangeKind.Insert, x)).ToArray());
        var compositeQuery = new QueryBuilder<CompositeRecord>().Where(Criterion.Between(nameof(CompositeRecord.Tenant), 911, 912))
            .OrderBy(nameof(CompositeRecord.Code), true).Seek(1).Build();
        var all = new List<string?>();
        for (int i = 0; i < 5; i++)
        {
            var page = await composite.QueryAsync(compositeQuery);
            if (page.Count == 0) break;
            all.Add(page.Single().Label);
            compositeQuery = compositeQuery with { Keyset = QueryBuilder<CompositeRecord>.Cursor(page.Single(), compositeQuery) };
        }
        Check(all.SequenceEqual(new[] { "C", "D", "A", "B" }), "Composite keyset mixed directions and implicit PK");
        await composite.ApplyAsync(compositeRows.Select(x => new Change<CompositeRecord>(ChangeKind.Delete, x)).ToArray());

        var dialect = new SqlDialect(provider);
        string Q(string n) => dialect.Quote(n);
        string P(string n) => dialect.Parameter(n);
        var source = new SqlQuerySpec($"""
            SELECT MIN({Q("ID")}) AS {Q(nameof(QbeProjection.Id))}, {Q("DISPLAY_NAME")} AS {Q(nameof(QbeProjection.Name))}
            FROM {Q("PASSERO_CUSTOMERS")} WHERE {Q("ID")} >= {P("fromId")} AND {Q("ID")} <= {P("toId")}
            GROUP BY {Q("DISPLAY_NAME")}
            UNION ALL
            SELECT {Q("ID")} AS {Q(nameof(QbeProjection.Id))}, {Q("DISPLAY_NAME")} AS {Q(nameof(QbeProjection.Name))}
            FROM {Q("PASSERO_CUSTOMERS")} WHERE {Q("ID")} = {P("extra")}
            """, [new("fromId", 911), new("toId", 914), new("extra", 915)], 30);
        var projection = ((ISqlQueryRepositoryFactory)factory).CreateSqlQuery<QbeProjection>();
        await QbeFormTests.RunProjectionAsync(projection, source, provider);
        await QbeReportTests.RunProjectionAsync(projection, source, provider);
        var projectionQuery = new QueryBuilder<QbeProjection>().Where(Criterion.Between(nameof(QbeProjection.Id), 911, 915))
            .OrderBy(nameof(QbeProjection.Id)).Seek(2).Build();
        var projectedFirst = await projection.QuerySqlAsync(QueryCompiler<QbeProjection>.Compose(source, projectionQuery, provider));
        var projectedSecond = await projection.QuerySqlAsync(QueryCompiler<QbeProjection>.Compose(source,
            projectionQuery with { Keyset = new KeysetPage([projectedFirst.Last().Id]) }, provider));
        Check(projectedFirst.Concat(projectedSecond).Select(x => x.Id).SequenceEqual(new[] { 911, 913, 914, 915 }),
            "Outer QBE preserves aggregate and UNION ALL, base parameters and keyset");
        var projectedOffset = await projection.QuerySqlAsync(new QueryBuilder<QbeProjection>().OrderBy(nameof(QbeProjection.Id)).Page(1, 1).Compose(source, provider));
        Check(projectedOffset.Single().Id == 913, "Custom SQL offset");
        var literalProjection = await projection.QuerySqlAsync(new QueryBuilder<QbeProjection>()
            .Where(Criterion.Contains(nameof(QbeProjection.Name), "%_![")).OrderBy(nameof(QbeProjection.Id)).Compose(source, provider));
        Check(literalProjection.Single().Id == 915, "Literal search over composable SQL");
        await Expect<ArgumentException>(() => Task.FromResult(new QueryBuilder<QbeProjection>().Compose(source, provider)));
        await Expect<ArgumentException>(() => Task.FromResult(new QueryBuilder<QbeProjection>().OrderBy(nameof(QbeProjection.Id))
            .Compose(new SqlQuerySpec(source.CommandText + $" ORDER BY {Q(nameof(QbeProjection.Id))}", source.Parameters), provider)));
        await repo.ApplyAsync(seed.Select(x => new Change<Customer>(ChangeKind.Delete, x)).ToArray());
        Console.WriteLine($"PASS F04 nested QBE / keyset / SQL composition: {provider}/{factory.GetType().Name}");
    }
}
public sealed class QbeProjection
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

