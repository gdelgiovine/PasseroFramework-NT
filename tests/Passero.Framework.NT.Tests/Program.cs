using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;
using Microsoft.EntityFrameworkCore;

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
static async Task Throws(Func<Task> action, string message)
{
    try { await action(); }
    catch { return; }
    throw new Exception(message);
}

if (args is ["--generate-demo-scaffolds" or "--verify-demo-scaffolds", var scaffoldRoot])
{
    ScaffoldTests.Demo(scaffoldRoot, args[0] == "--verify-demo-scaffolds");
    return;
}

if (args is ["--reflection-accessors"])
{
    AppContext.SetSwitch("Passero.Framework.NT.DisableCompiledAccessors", true);
    AppContext.SetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", true);
    args = [];
}
if (args is ["--demo-live", var demoProvider, var demoEngine])
{
    await PasseroDemoTests.RunLiveAsync(demoProvider, demoEngine);
    return;
}

if (args is ["--live-only", var liveProvider])
{
    await LiveTests.RunAsync(liveProvider);
    return;
}

MetadataTests.Run();
ResidualDevTests.Run();
GeneratedMetadataTests.Run();
PackagingQueryTests.Run();
await ViewModelStateTests.RunAsync();
await LifecycleTests.RunStateAsync();
await LifecycleTests.RunBoundaryAsync();
await BatchUpdateTests.RunPublicationAsync();
await CollectionEditingTests.RunStateAsync();
await ExecutionResultTests.RunStateAsync();
await UnitOfWorkTests.RunStateTestsAsync();
await SessionTests.RunAsync();
await MvvmContractTests.RunAsync();
await RadBindingTests.RunAsync();
await SchemaUtilityTests.RunAsync();
ScaffoldTests.Run();
await PerformanceTests.RunAsync();

if (args.Length != 0)
{
    if (args.Length != 2 || args[0] != "--live")
        throw new ArgumentException("Usage: --live SqlServer|Oracle|MySql|PostgreSql");
    await LiveTests.RunAsync(args[1]);
    return;
}

await PasseroDemoTests.RunAsync();

foreach (var provider in Enum.GetValues<DatabaseProvider>())
{
    var repo = new DapperRepository<Customer>(new(provider, "not-opened"));
    var query = repo.BuildQuery(new(5, 10, [new(nameof(Customer.Name), "x' OR 1=1 --"), new(nameof(Customer.City), null)]));
    Assert(!query.Sql.Contains("OR 1=1"), "Values must not be interpolated");
    Assert(query.Sql.Contains("IS NULL") && query.Sql.Contains("ORDER BY"), "Filter and stable paging");
    Assert(query.Sql.Contains(provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle ? "FETCH NEXT" : "LIMIT"), "Dialect paging");
    Assert(query.Sql.Contains(provider == DatabaseProvider.Oracle ? ":f0" : "@f0"), "Dialect parameter");
    await Throws(() => Task.FromResult(repo.BuildQuery(new(Filters: [new("invalid column", 1)]))), "Unknown properties must fail");
    Console.WriteLine($"PASS SQL generation: {provider}");
}

foreach (var engine in Enum.GetValues<OrmEngine>())
{
    var path = Path.Combine(Path.GetTempPath(), $"passero-test-{Guid.NewGuid():N}.db");
    try
    {
        var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
        await using (var context = new PasseroDbContext<Customer>(EfRepositoryFactory.CreateOptions<Customer>(options)))
            await context.Database.EnsureCreatedAsync();
        IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
        var repo = factory.Create<Customer>();
        await repo.ApplyAsync([new(ChangeKind.Insert, new() { Id = 1, Name = "Existing", City = "Rome" }),
            new(ChangeKind.Insert, new() { Id = 2, Name = "Second", City = null })]);
        var vm = new ViewModel<Customer>(repo);
        await vm.LoadAsync();
        Assert(vm.Count == 2 && vm.ModelItem?.Id == 1, "Load");
        Assert(vm.State == ViewModelState.Browsing && vm.CanExecute(ViewModelCommand.Next), "F05 loaded state");
        vm.AddNew();
        Assert(vm.AddNewState && vm.ModelItem?.Id == 0 && vm.ModelItem.Name == "", "AddNew must be a blank edit buffer");
        vm.NotifyEdited();
        Assert(vm.HasErrors && vm.State == ViewModelState.Adding && !vm.CanExecute(ViewModelCommand.Save), "F05 validation");
        Assert(vm.ModelItems[0].Name == "Existing", "Existing rows unaffected");
        vm.Undo();
        Assert(vm.ModelItem?.Id == 1 && !vm.IsDirty && !vm.HasErrors, "Undo new restores currency");
        vm.ModelItem!.Name = "Dirty";
        await Throws(() => { vm.MoveNext(); return Task.CompletedTask; }, "Dirty navigation must fail");
        vm.Undo();
        Assert(vm.ModelItem!.Name == "Existing", "Undo restores shadow");
        vm.ModelItem.Name = "Updated";
        await vm.SaveAsync();
        Assert(!vm.IsDirty && vm.ModelItem!.Name == "Updated", "Save commits buffer");
        vm.AddNew();
        vm.ModelItem!.Id = 3;
        vm.ModelItem.Name = "Third";
        await vm.SaveAsync();
        Assert(vm.Count == 3 && vm.ModelItem!.Id == 3, "Insert save");
        vm.ModelItem.Id = 99;
        Assert(vm.IsDirty && vm.ModelItemShadow?.Id == 3, "Key edit preserves original shadow");
        await vm.SaveAsync();
        Assert(!vm.IsDirty && vm.ModelItemShadow?.Id == 99 &&
            (await repo.QueryAsync(new(Filters: [new(nameof(Customer.Id), 3)]))).Count == 0, "Primary key updated in place");
        vm.ModelItem!.Id = 1;
        await Throws(() => vm.SaveAsync(), "Duplicate key edits rejected");
        Assert(vm.IsDirty && !vm.IsBusy && vm.ModelItemShadow?.Id == 99, "Failed save preserves original shadow");
        vm.Undo();
        await vm.DeleteAsync();
        Assert(vm.Count == 2, "Delete");
        var page = await repo.QueryAsync(new(1, 1));
        Assert(page.Count == 1 && page[0].Id == 2, "Paging");
        var match = await repo.QueryAsync(new(Filters: [new(nameof(Customer.City), null)]));
        Assert(match.Count == 1 && match[0].Id == 2, "Nullable filter");
        await Throws(() => repo.ApplyAsync([new(ChangeKind.Insert, new() { Id = 4, Name = "Rollback" }),
            new(ChangeKind.Insert, new() { Id = 1, Name = "Duplicate" })]), "Duplicate must fail");
        Assert((await repo.QueryAsync(new())).Count == 2, "Atomic rollback");
        await Throws(() => repo.ApplyAsync([new(ChangeKind.Delete, new() { Id = 77 })]), "Missing delete must fail");
        IRepositoryFactory other = engine == OrmEngine.Dapper ? new EfRepositoryFactory(options) : new DapperRepositoryFactory(options);
        await BatchUpdateTests.RunAsync(repo, other.Create<Customer>());
        await CollectionEditingTests.RunAsync(repo, other.Create<Customer>());
        await ExecutionResultTests.RunAsync((IUnitOfWorkFactory)factory);
        var hybrid = new Passero.Framework.NT.Hybrid.HybridRepositoryFactory(options,
            new Dictionary<Type, OrmEngine> { [typeof(Customer)] = engine });
        await CollectionEditingTests.RunAsync(hybrid.Create<Customer>(), other.Create<Customer>());
        await ExecutionResultTests.RunAsync(hybrid);
        await LifecycleTests.RunProviderAsync(options, engine);
        await SessionTests.RunProviderAsync(options, engine);
        await PerformanceTests.RunProviderAsync(options, engine);
        Console.WriteLine($"PASS SQLite CRUD/MVVM/batch: {engine}");
    }
    finally { File.Delete(path); }
}

foreach (var engine in Enum.GetValues<OrmEngine>())
{
    var path = Path.Combine(Path.GetTempPath(), $"passero-collection-version-{Guid.NewGuid():N}.db");
    try
    {
        var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
        await using (var context = new PasseroDbContext<VersionedRecord>(EfRepositoryFactory.CreateOptions<VersionedRecord>(options)))
            await context.Database.EnsureCreatedAsync();
        IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
        IRepositoryFactory other = engine == OrmEngine.Dapper ? new EfRepositoryFactory(options) : new DapperRepositoryFactory(options);
        await CollectionEditingTests.RunVersionedAsync(factory.Create<VersionedRecord>(), other.Create<VersionedRecord>());
    }
    finally { File.Delete(path); }
}

await AdvancedTests.RunAsync();
await UnitOfWorkTests.RunSqliteAsync();
await AnnotationTests.RunAsync();
await GeneratedColumnTests.RunAsync();
await MutableKeyTests.RunSqliteAsync();
await CustomSqlTests.RunSqliteAsync();

await QueryBuilderTests.RunSqliteAsync();

