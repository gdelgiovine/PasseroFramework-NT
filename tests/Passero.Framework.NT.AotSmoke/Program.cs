using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;

var metadata = EntityRuntime<SmokeModel>.GetGenerated();
var seek = new QueryBuilder<SmokeModel>().Where(Criterion.Contains(nameof(SmokeModel.Name), "hello"))
    .OrderBy(nameof(SmokeModel.Id)).Seek(5).Build();
var cursor = QueryBuilder<SmokeModel>.Cursor(new() { Id = 7 }, seek, metadata);
var compiled = QueryCompiler<SmokeModel>.ForEntity(seek with { Keyset = cursor }, metadata);
if (cursor.After?.Count != 1 || !Equals(cursor.After[0], 7) || compiled.Predicate is null || compiled.Sorts.Count != 1)
    throw new Exception("F21 generated QBE cursor/criteria");
try
{
    _ = QueryCompiler<SmokeModel>.ForEntity(new QueryBuilder<SmokeModel>().OrderBy("Unknown").Build(), metadata);
    throw new Exception("F21 accepted unknown property");
}
catch (ArgumentException) { }
Console.WriteLine("PASS F21 generated QBE metadata");
var repository = new MemoryRepository();
var vm = new ViewModel<SmokeModel>(repository, metadata);
var requests = 0;
var commits = 0;
vm.TransitionRequested += (_, _) => requests++;
vm.TransitionFinished += (_, e) => { if (e.Outcome == OperationOutcome.Committed) commits++; };
vm.PropertyChanging += (_, _) => throw new InvalidOperationException("Observer should not disrupt publication");
await vm.LoadAsync();
vm.AddNew();
vm.ModelItem!.Id = 1;
vm.ModelItem.Name = "hello";
vm.ModelItem.Bytes = [1, 2];
await vm.SaveAsync();
if (vm.Count != 1 || vm.IsDirty || vm.ModelItemShadow!.Bytes[0] != 1)
    throw new Exception("Committed snapshot failed");
vm.ModelItem!.Bytes[0] = 9;
if (!vm.IsDirty || vm.ModelItemShadow!.Bytes[0] != 1)
    throw new Exception("Independent shadow failed");
vm.Undo();
if (vm.IsDirty || vm.ModelItem!.Bytes[0] != 1)
    throw new Exception("Undo failed");
vm.ModelItem.Name = "";
if (vm.ValidateCurrent().Count == 0) throw new Exception("Generated validation failed");
vm.ModelItem.Name = "hello";
vm.ModelItem.Bytes = new byte[17];
if (!vm.ValidateCurrent().Any(e => e.MemberNames.Contains(nameof(SmokeModel.Bytes))))
    throw new Exception("Generated binary length validation failed");
vm.Undo();
var edit = vm.CreateBatchEdit(0);
edit.Item.Bytes[0] = 7;
if (await vm.SaveBatchAsync([edit]) != 1 || vm.ModelItemShadow!.Bytes[0] != 7 ||
    edit.Original.Bytes[0] != 1 || vm.IsDirty)
    throw new Exception("F06 generated batch shadow failed");
await using (var uow = new SmokeUnit())
{
    var a = uow.Enqueue<SmokeModel>([new(ChangeKind.Insert, new() { Id = 2, Name = "First" })]);
    var b = uow.EnqueueDependent<SmokeModel, SmokeOther>(a, 0,
        [new(ChangeKind.Insert, new() { Id = 3, Note = "Second" })], new ForeignKeyBinding(nameof(SmokeModel.Id), nameof(SmokeOther.ParentId)));
    var c = uow.EnqueueDependent<SmokeOther, SmokeModel>(b, 0,
        [new(ChangeKind.Insert, new() { Name = "Third" })], new ForeignKeyBinding(nameof(SmokeOther.Id), nameof(SmokeModel.Id)));
    if (a.IsCommitted || b.IsCommitted) throw new Exception("F07 results leaked");
    await uow.CommitAsync();
    if (a.Values.Single().Id != 2 || b.Values.Single().Note != "Second" || b.Values.Single().ParentId != 2 || c.Values.Single().Id != 3)
        throw new Exception("F07 typed committed results");
}
if (requests == 0 || commits != 2 || vm.LastOutcome != OperationOutcome.Committed || vm.LastObserverError is null)
    throw new Exception("F13 lifecycle outcome/observers");
await using (var session = new PasseroSession(new(Guid.NewGuid()), new SmokeFactory()))
{
    var editor = session.CreateViewModel(metadata);
    await editor.LoadAsync();
    editor.AddNew();
    editor.ModelItem!.Id = 4;
    editor.ModelItem.Name = "F14";
    await editor.SaveAsync();
    if (editor.SessionContext != session.Context || editor.Count != 1) throw new Exception("F14 scoped editor");
}
Console.WriteLine("PASS F14 Core session AOT smoke");

// Exercise the public QBE session with explicit generated metadata; the fixture
// implements only the equality predicate subset required by this test.
await repository.ApplyAndReturnAsync([new(ChangeKind.Insert, new SmokeModel { Id = 2, Name = "other" })]);
await vm.LoadAsync(new QuerySpec());
var definition = QbeQuery<SmokeModel>.ForEntity(metadata, fixedQuery: new QuerySpec(Filters: [new(nameof(SmokeModel.Id), 1)]));
var qbe = new QbeSession<SmokeModel>(definition, repository, vm);
var filter = definition.Build([new QbeInput(nameof(SmokeModel.Name), FilterOperator.Equal, "hello")]);
var preview = await qbe.PreviewAsync(filter);
if (preview.Count != 1 || preview[0].Id != 1 || vm.Count != 2 ||
    qbe.SelectRows(preview, [0], QbeSelectionMode.Single).Single().Id != 1)
    throw new Exception("F21.2 scoped QBE preview/selection");
vm.ModelItem!.Name = "dirty";
try
{
    await qbe.ApplyAsync(filter);
    throw new Exception("F21.2 QBE replaced a dirty editor");
}
catch (InvalidOperationException) { }
vm.Undo();
if (await qbe.ApplyAsync(filter) != OperationOutcome.Succeeded || vm.Count != 1 || vm.ModelItem!.Id != 1)
    throw new Exception("F21.2 scoped QBE apply");
var miss = definition.Build([new QbeInput(nameof(SmokeModel.Name), FilterOperator.Equal, "other")]);
if ((await qbe.PreviewAsync(miss)).Count != 0)
    throw new Exception("F21.2 fixed QBE criteria escaped");
using (var canceled = new CancellationTokenSource())
{
    canceled.Cancel();
    try
    {
        await qbe.PreviewAsync(filter, canceled.Token);
        throw new Exception("F21.2 canceled QBE was executed");
    }
    catch (OperationCanceledException) { }
}
Console.WriteLine("PASS F21.2 generated scoped QBE session");
Console.WriteLine("PASS generated metadata ViewModel AOT smoke (including F06 batch, F07 UoW and F08 dependencies, F13 lifecycle)");

[GenerateEntityMetadata]
public sealed class SmokeModel
{
    [Key] public int Id { get; set; }
    [Required, StringLength(20), MaxLength(20)] public string Name { get; set; } = "";
    [MaxLength(16)] public byte[] Bytes { get; set; } = [];
    [NotMapped] public int Transient { get; set; }
}

public sealed class MemoryRepository : IPartialUpdateRepository<SmokeModel>
{
    private readonly List<SmokeModel> _rows = [];
    private readonly IEntityRuntime<SmokeModel> _metadata = EntityRuntime<SmokeModel>.GetGenerated();
    public Task<IReadOnlyList<SmokeModel>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var compiled = QueryCompiler<SmokeModel>.ForEntity(query, _metadata);
        var rows = _rows.Where(row => Matches(row, compiled.Predicate)).OrderBy(row => row.Id)
            .Skip(query.Offset).Take(query.Limit).Select(_metadata.Clone).ToArray();
        return Task.FromResult<IReadOnlyList<SmokeModel>>(rows);
    }
    private bool Matches(SmokeModel row, Criterion? criterion) => criterion switch
    {
        null => true,
        FilterCriterion { Filter.Operator: FilterOperator.Equal } f =>
            Equals(_metadata.Member(f.Filter.Property).GetValue(row), f.Filter.Value),
        CriterionGroup { Match: FilterMatch.All } g => g.Children.All(c => Matches(row, c)),
        CriterionGroup { Match: FilterMatch.Any } g => g.Children.Any(c => Matches(row, c)),
        _ => throw new NotSupportedException("Smoke repository only implements equality criteria.")
    };

    public async Task ApplyAsync(IReadOnlyList<Change<SmokeModel>> changes, CancellationToken cancellationToken = default) =>
        _ = await ApplyAndReturnAsync(changes, cancellationToken);
    public Task<IReadOnlyList<SmokeModel>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<SmokeModel>> changes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var pending = changes.Select(c => _metadata.Clone(c.Item)).ToArray();
        foreach (var item in pending)
            _rows[_rows.FindIndex(row => row.Id == item.Id)] = _metadata.Clone(item);
        return Task.FromResult<IReadOnlyList<SmokeModel>>(pending);
    }
    public Task<IReadOnlyList<SmokeModel>> ApplyAndReturnAsync(IReadOnlyList<Change<SmokeModel>> changes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var change in changes)
        {
            if (change.Kind != ChangeKind.Insert) throw new NotSupportedException("Smoke only supports insert.");
            _rows.Add(_metadata.Clone(change.Item));
        }
        return Task.FromResult<IReadOnlyList<SmokeModel>>(changes.Select(x => _metadata.Clone(x.Item)).ToArray());
    }
}

[GenerateEntityMetadata]
public sealed class SmokeOther
{
    [Key] public int Id { get; set; }
    public string Note { get; set; } = "";
    public int ParentId { get; set; }
}

public sealed class SmokeUnit : UnitOfWork
{
    protected override Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) =>
        Task.FromResult<IUnitOfWorkTransaction>(new SmokeTransaction());

    private sealed class SmokeTransaction : IUnitOfWorkTransaction
    {
        public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new() =>
            Task.FromResult<IReadOnlyList<T>>(changes.Select(c => c.Item).ToArray());
        public Task CommitAsync(CancellationToken ct) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken ct) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

public sealed class SmokeFactory : IRepositoryFactory
{
    public IPasseroRepository<T> Create<T>() where T : class, new() =>
        typeof(T) == typeof(SmokeModel) ? (IPasseroRepository<T>)(object)new MemoryRepository() : throw new NotSupportedException();
}
