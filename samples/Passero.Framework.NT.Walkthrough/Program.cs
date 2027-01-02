using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

var engine = args.Contains("--ef") ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
var path = Path.Combine(Path.GetTempPath(), $"passero-walkthrough-{Guid.NewGuid():N}.db");
try
{
    var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
    // Teaching fixture only: create a fresh database. Never do this to a production schema.
    await using (var context = new PasseroDbContext<WalkthroughCustomer>(EfRepositoryFactory.CreateOptions<WalkthroughCustomer>(options)))
        await context.Database.EnsureCreatedAsync();

    IRepositoryFactory factory = engine == OrmEngine.Dapper
        ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
    var metadata = EntityRuntime<WalkthroughCustomer>.GetGenerated();
    await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
    var vm = session.CreateViewModel(metadata);
    var repository = vm.Repository;

    // 1. New buffer, validation and committed publication.
    (await vm.LoadWithResultAsync()).ThrowIfFailed();
    Check(vm.Count == 0 && !vm.HasCurrent, "empty load");
    vm.AddNew();
    Check(vm.AddNewState && vm.Position == -1 && vm.ModelItemShadow is null, "detached New");
    vm.ModelItem!.Id = 1;
    Check(vm.ValidateCurrent().Count > 0, "required name validation");
    vm.ModelItem.Name = "Ada";
    vm.ModelItem.City = "Teramo";
    vm.NotifyEdited();
    Check(!vm.HasErrors, "resolved validation");
    var inserted = await vm.SaveWithResultAsync();
    Check(inserted.Success && inserted.IsCommitted && vm.Count == 1 &&
        vm.ModelItemShadow!.Name == "Ada" && !vm.IsDirty, "committed insert");

    // 2. Atomic Unit of Work with detached results. No implicit editor refresh.
    await using (var unit = session.CreateUnitOfWork())
    {
        var result = unit.Enqueue<WalkthroughCustomer>([
            new(ChangeKind.Insert, new() { Id = 2, Name = "Bruno", City = "Pescara" }),
            new(ChangeKind.Insert, new() { Id = 3, Name = "Carla", City = "Teramo" })
        ]);
        Check(!result.IsCommitted, "unpublished unit of work");
        var committed = await unit.CommitWithResultAsync();
        Check(committed.Success && committed.IsCommitted && result.IsCommitted && result.Values.Select(c => c.Id).SequenceEqual([2, 3]), "unit committed");
    }
    Check(vm.Count == 1, "unit of work did not implicitly replace editor");
    (await vm.LoadWithResultAsync(new QuerySpec(Sorts: [new(nameof(WalkthroughCustomer.Id))]))).ThrowIfFailed();
    Check(vm.Count == 3 && vm.ModelItem!.Id == 1, "explicit reload");

    // 3. Edit/Undo, then update and atomic changed-column batch.
    vm.BeginEdit();
    vm.ModelItem!.Name = "Unsaved";
    vm.NotifyEdited();
    Check(vm.IsDirty && vm.ModelItemShadow!.Name == "Ada", "independent shadow");
    vm.Undo();
    Check(!vm.IsDirty && vm.ModelItem!.Name == "Ada", "undo");
    vm.BeginEdit();
    vm.ModelItem!.Name = "Ada Rossi";
    vm.NotifyEdited();
    var updated = await vm.SaveWithResultAsync();
    Check(updated.Success && updated.IsCommitted && vm.ModelItemShadow!.Name == "Ada Rossi", "update");
    var second = vm.CreateBatchEdit(1);
    var third = vm.CreateBatchEdit(2);
    second.Item.Name = "Bruno Bianchi";
    third.Item.Name = "Carla Verdi";
    ExecutionResult<int> batch = await vm.SaveBatchWithResultAsync([second, third]);
    Check(batch.Success && batch.IsCommitted && batch.HasValue && batch.Value == 2, "atomic batch");
    Check(vm.GetModelItem(1).Name == "Bruno Bianchi" && vm.GetModelItem(2).Name == "Carla Verdi", "batch publication");

    // 4. Deterministic keyset paging using explicit generated metadata.
    var firstPage = new QueryBuilder<WalkthroughCustomer>().OrderBy(nameof(WalkthroughCustomer.Id)).Seek(2).Build();
    ExecutionResult<IReadOnlyList<WalkthroughCustomer>> firstResult = await repository.QueryWithResultAsync(firstPage);
    firstResult.ThrowIfFailed();
    Check(firstResult.HasValue, "first page payload");
    var first = firstResult.Value!;
    Check(first.Select(c => c.Id).SequenceEqual([1, 2]), "first keyset page");
    var cursor = QueryBuilder<WalkthroughCustomer>.Cursor(first[^1], firstPage, metadata);
    var nextResult = await repository.QueryWithResultAsync(firstPage with { Keyset = cursor });
    nextResult.ThrowIfFailed();
    Check(nextResult.HasValue, "next page payload");
    var next = nextResult.Value!;
    Check(next.Single().Id == 3, "continuation");

    // 5. Scoped QBE preview, selection, dirty-state guard and application.
    // Fixed criteria are a UX scope, NOT an authorization boundary.
    var definition = QbeQuery<WalkthroughCustomer>.ForEntity(metadata,
        fixedQuery: new QuerySpec(Filters: [new(nameof(WalkthroughCustomer.City), "Teramo")]));
    var qbe = new QbeSession<WalkthroughCustomer>(definition, repository, vm);
    var query = definition.Build([new QbeInput(nameof(WalkthroughCustomer.Name), FilterOperator.Contains, "Ada")]);
    var preview = await qbe.PreviewAsync(query);
    Check(vm.Count == 3 && preview.Single().Id == 1, "preview did not change editor");
    Check(qbe.SelectRows(preview, [0], QbeSelectionMode.Single).Single().Id == 1, "select latest result");
    var outside = definition.Build([new QbeInput(nameof(WalkthroughCustomer.Name), FilterOperator.Contains, "Bruno")]);
    Check((await qbe.PreviewAsync(outside)).Count == 0, "fixed scope");
    vm.ModelItem!.Name = "Unsaved";
    vm.NotifyEdited();
    var blocked = false;
    try { await qbe.ApplyAsync(query); }
    catch (InvalidOperationException) { blocked = true; }
    Check(blocked && vm.IsDirty, "dirty search rejected");
    vm.Undo();
    Check(await qbe.ApplyAsync(query) == OperationOutcome.Succeeded &&
        vm.Count == 1 && vm.ModelItem!.Id == 1, "apply search");

    // 6. Delete, preserve the current query, then explicitly reset it.
    var deleted = await vm.DeleteWithResultAsync();
    Check(deleted.Success && deleted.IsCommitted && vm.Count == 0, "delete");
    (await vm.ReloadWithResultAsync()).ThrowIfFailed();
    Check(vm.Count == 0, "reload retains query");
    (await vm.LoadWithResultAsync(new QuerySpec())).ThrowIfFailed();
    Check(vm.Count == 2 && vm.ModelItems.All(c => c.Id != 1), "reset query");
    // 7. A no-op is a warning; cancellation is not an empty successful result.
    var cleanSave = await vm.SaveWithResultAsync();
    Check(cleanSave.Success && cleanSave.Warning && !cleanSave.IsCommitted, "no-op warning");
    using var canceled = new CancellationTokenSource();
    canceled.Cancel();
    var canceledRead = await repository.QueryWithResultAsync(new QuerySpec(), canceled.Token);
    Check(canceledRead.Failed && canceledRead.IsCanceled && !canceledRead.HasValue, "canceled read");
    // A missing original row is a concurrency conflict, not a committed delete.
    var stale = await repository.ApplyAndReturnWithResultAsync([
        new(ChangeKind.Delete, new() { Id = 9999, Name = "Missing" })
    ]);
    Check(stale.Failed && !stale.IsCommitted && !stale.HasValue &&
        stale.ErrorKind == ExecutionErrorKind.Concurrency, "stale delete");
    Console.WriteLine($"PASS F21.3 walkthrough ({engine})");
}
finally { File.Delete(path); }

static void Check(bool condition, string step)
{
    if (!condition) throw new InvalidOperationException($"Walkthrough assertion failed: {step}");
}

[GenerateEntityMetadata]
[Table("PASSERO_WALKTHROUGH_CUSTOMERS")]
public sealed class WalkthroughCustomer
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")]
    public int Id { get; set; }
    [Required, MaxLength(120), Column("DISPLAY_NAME")]
    public string Name { get; set; } = "";
    [MaxLength(100), Column("CITY")]
    public string? City { get; set; }
}
