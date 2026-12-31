using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;

internal static class MvvmContractTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("F19.2.2: " + message);
    }

    private static async Task Reject<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new Exception("F19.2.2 expected " + typeof(T).Name);
    }

    public static async Task RunAsync()
    {
        await LookupAndSelectionAsync();
        await MasterDetailAsync();
        await SpecializedEditorAsync();
        Console.WriteLine("PASS F19.2.2 lookup, QBE selection, master/detail and specialized session editors");
    }

    private static async Task LookupAndSelectionAsync()
    {
        var repo = new MemoryRepo<Parent>([new() { Id = 1, Name = "A" }, new() { Id = 2, Name = "A" }, new() { Id = 3, Name = "B" }]);
        var lookup = new RecordLookup<Parent>(repo);
        Check((await lookup.FindAsync(nameof(Parent.Name), "")).Outcome == LookupOutcome.EmptyKey && repo.Reads == 0, "empty key never queries");
        Check((await lookup.FindAsync(nameof(Parent.Id), 3)).Item?.Name == "B" && repo.LastQuery?.Limit == 2, "typed key");
        Check((await lookup.FindAsync(nameof(Parent.Name), "A")).Outcome == LookupOutcome.Ambiguous, "ambiguous lookup");
        Check((await lookup.FindAsync(nameof(Parent.Id), 99)).Outcome == LookupOutcome.NotFound, "missing row");
        Check((await lookup.FindAsync([new(nameof(Parent.Id), 1), new(nameof(Parent.Name), "A")])).Outcome == LookupOutcome.Found, "compound exact match");
        await Reject<ArgumentException>(() => lookup.FindAsync(nameof(Parent.Id), "1"));
        repo.Denied = true;
        await Reject<PasseroAuthorizationException>(() => lookup.FindAsync(nameof(Parent.Id), 1));
        repo.Denied = false;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Reject<OperationCanceledException>(() => lookup.FindAsync(nameof(Parent.Id), 1, canceled.Token));

        using (var control = new LookupSession<Parent>(repo))
        {
            var empty = await control.FindAsync([new(nameof(Parent.Id), null)]);
            Check(empty.Warning && empty.Value?.Outcome == LookupOutcome.EmptyKey, "lookup result empty");
            Check((await control.FindAsync([new(nameof(Parent.Name), "A")])).Value?.Outcome == LookupOutcome.Ambiguous, "lookup result ambiguous");
            repo.BlockRead = true;
            var older = control.FindAsync([new(nameof(Parent.Id), 1)]);
            repo.BlockRead = false;
            var newer = await control.FindAsync([new(nameof(Parent.Id), 3)]);
            Check((await older).IsCanceled && newer.Value?.Item?.Id == 3, "superseded serialized lookup");
            Check((await control.SelectAsync(_ => Task.FromResult<Parent?>(new() { Id = 3, Name = "untrusted" }),
                row => [new(nameof(Parent.Id), row.Id), new(nameof(Parent.Name), "B")])).Value?.Item?.Name == "B", "picker re-read composite key");
            repo.Denied = true;
            bool opened = false;
            var deniedLookup = await control.SelectAsync(_ => { opened = true; return Task.FromResult<Parent?>(null); },
                row => [new(nameof(Parent.Id), row.Id)]);
            Check(!opened && deniedLookup.ErrorKind == ExecutionErrorKind.Authorization, "denied picker");
            repo.Denied = false;
            Check((await control.FindAsync([new(nameof(Parent.Id), 1)], canceled.Token)).IsCanceled, "lookup cancellation");
        }

        var dynamicSource = repo;
        using (var dynamicLookup = new LookupSession<Parent>(() => dynamicSource))
        {
            Check((await dynamicLookup.FindAsync([new(nameof(Parent.Id), 3)])).Value?.Item?.Name == "B", "dynamic source first");
            dynamicSource = new MemoryRepo<Parent>([new() { Id = 3, Name = "C" }]);
            Check((await dynamicLookup.FindAsync([new(nameof(Parent.Id), 3)])).Value?.Item?.Name == "C", "dynamic source resolved per request");
        }
        using (var scopedLookup = new LookupSession<Parent>(repo, new QuerySpec { Criteria = Criterion.Where(nameof(Parent.Name), "B") }))
        {
            Check((await scopedLookup.FindAsync([new(nameof(Parent.Id), 1)])).Value?.Outcome == LookupOutcome.NotFound &&
                (await scopedLookup.FindAsync([new(nameof(Parent.Id), 3)])).Value?.Outcome == LookupOutcome.Found, "lookup fixed scope");
        }
        using (var scopedLookup = new LookupSession<Parent>(repo, new QuerySpec(
            Filters: [new(nameof(Parent.Name), "A"), new(nameof(Parent.Name), "B")], Match: FilterMatch.Any)))
        {
            Check((await scopedLookup.FindAsync([new(nameof(Parent.Id), 3)])).Value?.Item?.Id == 3 &&
                (await scopedLookup.FindAsync([new(nameof(Parent.Id), 99)])).Value?.Outcome == LookupOutcome.NotFound,
                "OR scope must not widen exact key");
        }
        await using var target = new ViewModel<Parent>(repo);
        var qbe = new QbeSession<Parent>(QbeQuery<Parent>.ForEntity(), repo, target);
        var preview = await qbe.PreviewAsync(new QuerySpec());
        int reads = repo.Reads;
        Check(qbe.SelectRows(preview, [2, 0], QbeSelectionMode.Multiple).Select(x => x.Id).SequenceEqual([1, 3]) &&
            qbe.SelectRows(preview, [1], QbeSelectionMode.Single).Single().Id == 2 &&
            target.Count == 0 && repo.Reads == reads && repo.Writes == 0, "selection is ordered and not apply/write");
        await Reject<ArgumentException>(() => Task.FromResult(qbe.SelectRows(preview, [0, 1], QbeSelectionMode.Single)));
        await Reject<ArgumentException>(() => Task.FromResult(qbe.SelectRows(preview, [1, 1], QbeSelectionMode.Multiple)));
        await Reject<ArgumentException>(() => Task.FromResult(qbe.SelectRows(preview, [9], QbeSelectionMode.Single)));
        var next = await qbe.PreviewAsync(new QuerySpec());
        await Reject<InvalidOperationException>(() => Task.FromResult(qbe.SelectRows(preview, [0], QbeSelectionMode.Single)));
        repo.Denied = true;
        await Reject<PasseroAuthorizationException>(() => Task.FromResult(qbe.SelectRows(next, [0], QbeSelectionMode.Single)));
        var denied = await qbe.CompleteResultAsync(QbeResultMode.AllRowsItems, next);
        Check(denied.ErrorKind == ExecutionErrorKind.Authorization && !denied.HasValue, "result authorization rechecked");
        repo.Denied = false;
        var accepted = await qbe.CompleteResultAsync(QbeResultMode.MultipleRowsItems, next, [2, 0]);
        Check(accepted.Success && accepted.Value!.Rows.Count == 2 && repo.Reads == reads + 1 && repo.Writes == 0,
            "result modes do not issue a second query or write");
        await target.LoadAsync();
        var original = target.ModelItem!;
        var chosen = qbe.SelectRows(next, [2], QbeSelectionMode.Single).Single();
        await Reject<InvalidOperationException>(() =>
        {
            target.EditCurrent(original, row => { row.Name = "not published"; throw new InvalidOperationException(); });
            return Task.CompletedTask;
        });
        Check(ReferenceEquals(original, target.ModelItem) && target.ModelItem!.Name == "A", "failed mapping does not publish");
        target.EditCurrent(original, row => row.Name = chosen.Name);
        Check(target.IsDirty && target.ModelItem!.Name == "B" && target.ModelItemShadow!.Name == "A" && repo.Writes == 0,
            "accepted lookup mapped to edit buffer only");
        await Reject<InvalidOperationException>(() => { target.EditCurrent(original, row => row.Name = "stale"); return Task.CompletedTask; });
        target.Undo();
        var map = new ModelDtoMap<Parent, Parent>(row => row,
            ModelDtoMember<Parent, Parent>.Create(row => row.Name, row => row.Name));
        var apply = LookupTarget.ForEdit<Parent, Parent, Parent>(target, map, row => row);
        target.MoveNext();
        Check(apply(chosen).Outcome == OperationOutcome.Vetoed && repo.Writes == 0, "stale target veto");
        apply = LookupTarget.ForEdit<Parent, Parent, Parent>(target, map, row => row, () => new Parent());
        Check(apply(chosen).Success && target.ModelItem!.Name == "B" && repo.Writes == 0, "typed staged target");
        apply = LookupTarget.ForEdit<Parent, Parent, Parent>(target, map, row => row, () => new Parent());
        Check(apply(null).Success && target.ModelItem!.Name == "" && repo.Writes == 0, "explicit staged clear");
        target.Undo();
    }

    private static async Task MasterDetailAsync()
    {
        var parents = new MemoryRepo<Parent>([new() { Id = 1 }, new() { Id = 2 }]);
        var children = new MemoryRepo<Child>([new() { Id = 10, ParentId = 1 }, new() { Id = 20, ParentId = 2 }]);
        await using var master = new ViewModel<Parent>(parents);
        await using var detail = new ViewModel<Child>(children);
        bool pending = false;
        using var coordinator = new MasterDetailCoordinator<Parent, Child>(master, detail, _ => new QuerySpec(),
            [new(nameof(Parent.Id), nameof(Child.ParentId))], () => !pending);
        await master.LoadAsync();
        detail.AddNew();
        Check(detail.LastOutcome == OperationOutcome.Vetoed && !detail.HasCurrent, "stale detail cannot add");
        Check(await coordinator.RefreshAsync() == OperationOutcome.Succeeded && coordinator.IsSynchronized &&
            detail.Count == 1 && detail.ModelItem!.ParentId == 1, "initial parent scope");
        detail.AddNew();
        Check(detail.AddNewState && detail.ModelItem!.ParentId == 1, "new detail has committed FK");
        detail.ModelItem!.Id = 11;
        detail.ModelItem.ParentId = 2;
        await detail.SaveAsync();
        Check(detail.LastOutcome == OperationOutcome.Vetoed && children.Writes == 0, "wrong FK rejected");
        master.MoveNext();
        Check(master.Position == 0 && master.LastOutcome == OperationOutcome.Vetoed, "dirty detail blocks master");
        detail.Undo();
        pending = true;
        master.MoveNext();
        Check(master.Position == 0, "pending control edit blocks master");
        pending = false;
        master.MoveNext();
        Check(master.Position == 1 && !coordinator.IsSynchronized, "master movement invalidates old scope");
        detail.AddNew();
        Check(detail.LastOutcome == OperationOutcome.Vetoed, "stale scope guarded");
        children.BlockRead = true;
        using (var cancellation = new CancellationTokenSource())
        {
            var refresh = coordinator.RefreshAsync(cancellation.Token);
            Check(coordinator.IsRefreshing, "detail query in progress");
            master.MoveFirst();
            Check(master.Position == 1 && master.LastOutcome == OperationOutcome.Vetoed, "master locked during scoped query");
            cancellation.Cancel();
            await Reject<OperationCanceledException>(() => refresh);
            Check(!coordinator.IsRefreshing && !coordinator.IsSynchronized, "canceled scope not current");
        }
        children.BlockRead = false;
        Check(await coordinator.RefreshAsync() == OperationOutcome.Succeeded &&
            detail.ModelItem!.ParentId == 2, "second parent scope");
        detail.AddNew();
        Check(detail.ModelItem!.ParentId == 2, "foreign key refreshed");
        detail.ModelItem.Id = 21;
        await detail.SaveAsync();
        Check(detail.LastOutcome == OperationOutcome.Committed && children.Writes == 1, "valid scoped detail commit");
        master.ClearLoadedRows();
        var reads = children.Reads;
        Check(await coordinator.RefreshAsync() == OperationOutcome.Succeeded && detail.Count == 0 &&
            !detail.HasCurrent && children.Reads == reads && !coordinator.IsSynchronized, "empty master clears detail without querying");
    }

    private static async Task SpecializedEditorAsync()
    {
        var factory = new Factory();
        await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
        var editor = session.CreateViewModel<Parent, ParentEditor>(r => new ParentEditor(r));
        Check(ReferenceEquals(editor.SessionContext, session.Context) && editor.Repository == factory.Latest, "session owns specialized editor");
        await editor.LoadAsync();
        await session.DisposeAsync();
        Check(editor.IsDisposed && factory.Latest!.Disposed, "specialized editor/repository disposed");
    }

    private sealed class ParentEditor(IPasseroRepository<Parent> repo) : ViewModel<Parent>(repo) { }
    private sealed class Factory : IRepositoryFactory
    {
        public MemoryRepo<Parent>? Latest { get; private set; }
        public IPasseroRepository<T> Create<T>() where T : class, new()
        {
            if (typeof(T) != typeof(Parent)) throw new NotSupportedException();
            Latest = new([new() { Id = 1 }]);
            return (IPasseroRepository<T>)(object)Latest;
        }
    }

    public sealed class Parent
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class Child
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }
        public int ParentId { get; set; }
    }

    private sealed class MemoryRepo<T>(IReadOnlyList<T> rows) : IPasseroRepository<T>, IRepositoryAuthorization, IAsyncDisposable where T : class, new()
    {
        public int Reads, Writes;
        public bool Denied, BlockRead, Disposed;
        public QuerySpec? LastQuery;
        public bool CanAccess(DataOperation operation) => !Denied;
        public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken ct = default)
        {
            Reads++;
            LastQuery = query;
            if (BlockRead) await Task.Delay(Timeout.Infinite, ct);
            ct.ThrowIfCancellationRequested();
            bool FilterMatches(T row, Filter filter) => Equals(typeof(T).GetProperty(filter.Property)!.GetValue(row), filter.Value);
            bool Matches(T row, Criterion rule) => rule switch
            {
                FilterCriterion f => FilterMatches(row, f.Filter),
                CriterionGroup g => g.Match == FilterMatch.All ? g.Children.All(x => Matches(row, x)) : g.Children.Any(x => Matches(row, x)),
                _ => throw new NotSupportedException()
            };
            return rows.Where(row => (query.Filters is null || query.Filters.All(f => FilterMatches(row, f))) &&
                (query.Criteria is null || Matches(row, query.Criteria))).Take(query.Limit).ToArray();
        }
        public Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken ct = default)
        {
            Writes++;
            throw new InvalidOperationException("Unexpected persistence.");
        }
        public Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken ct = default)
        {
            Writes++;
            return Task.FromResult<IReadOnlyList<T>>(changes.Select(c => c.Item).ToArray());
        }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
}
