using Passero.Framework.NT;
using Passero.Framework.NT.Hybrid;
using Passero.Framework.NT.Sample;

internal static class CollectionEditingTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("F21.3.3: " + message);
    }
    private static async Task Reject<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException("F21.3.3 expected " + typeof(T).Name);
    }

    // Isolated IDs in a disposable fixture. Executed both on SQLite and LIVE.
    public static async Task RunAsync(IPasseroRepository<Customer> repository, IPasseroRepository<Customer> independent)
    {
        const int a = 8101, b = 8102, c = 8103, d = 8104, moved = 8105;
        var scope = new QuerySpec(Filters: [new(nameof(Customer.Id), a, FilterOperator.GreaterOrEqual),
            new(nameof(Customer.Id), moved, FilterOperator.LessOrEqual)]);
        await repository.ApplyAsync([new(ChangeKind.Insert, new() { Id = a, Name = "First", City = "Initial" }),
            new(ChangeKind.Insert, new() { Id = b, Name = "Second" }), new(ChangeKind.Insert, new() { Id = c, Name = "Third" })]);
        try
        {
            await using var vm = new ViewModel<Customer>(repository);
            var committedCounts = new List<int>();
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm.CommittedCount)) committedCounts.Add(vm.CommittedCount);
            };
            await vm.LoadAsync(scope);
            Check(vm.Count == 3 && !vm.IsCollectionEditing, "initial ordinary mode");
            Check(committedCounts.Count == 0, "ordinary load preserves legacy notification contract");
            vm.MoveNext();
            vm.MoveFirst();
            Check(committedCounts.Count == 0, "ordinary navigation preserves legacy notification contract");
            vm.ModelItems[0].Name = "Detached";
            Check(!vm.IsDirty && vm.ModelItem!.Name == "First", "legacy detached snapshots unchanged");
            vm.BeginCollectionEdit();
            Check(committedCounts.SequenceEqual([3]), "collection mode publishes committed count on entry");
            committedCounts.Clear();
            Check(vm.ModelItemsShadow.Count == 3 && ReferenceEquals(vm.ModelItem, vm.ModelItems[0]), "shared working buffer");
            vm.ModelItems[0].Name = "Edited";
            vm.ModelItems[0].Id = moved;
            vm.ModelItemsShadow[0].Name = "External snapshot";
            Check(vm.IsDirty && vm.ModelItemShadow!.Id == a && vm.ModelItemShadow.Name == "First", "isolated original key and values");
            vm.MoveNext();
            vm.ModelItem!.Name = "Edited second";
            vm.MoveNext();
            await vm.DeleteAsync();
            Check(vm.LastOutcome == OperationOutcome.Succeeded && vm.Count == 2 && vm.CommittedCount == 3, "delete staged, not committed");
            Check(vm.GetCollectionRowState(0) == CollectionRowState.Modified &&
                vm.GetCollectionRowShadow(0)!.Id == a && vm.GetDeletedCollectionPositions().SequenceEqual([2]),
                "stable per-row shadow tracking");
            vm.AddNew();
            Check(committedCounts.Count == 0, "staged deletes and inserts do not publish committed count");
            Check(vm.GetCollectionRowState(2) == CollectionRowState.Added && vm.GetCollectionRowShadow(2) is null,
                "new row has no original");
            Check(vm.ModelItem!.Name == "" && vm.ModelItemShadow is null, "blank new collection item");
            vm.ModelItem.Id = d;
            Check(vm.GetCollectionValidationErrors().Single().Position == 2, "row validation across selection");
            await Reject<CollectionValidationException>(() => vm.SaveCollectionAsync());
            Check(vm.IsDirty && vm.ModelItemsShadow[0].Id == a && (await independent.QueryAsync(scope)).Count == 3,
                "invalid collection does not write");
            vm.ModelItem.Name = "New";
            await Reject<InvalidOperationException>(() => vm.ReloadAsync());
            // A concurrent write to an unchanged column is preserved by changed-column update.
            var external = (await independent.QueryAsync(scope))[0];
            var original = EntityMap<Customer>.Instance.Clone(external);
            external.City = "External";
            await independent.ApplyAsync([new(ChangeKind.Update, external, original)]);
            Check(await vm.SaveCollectionAsync() == 4 && vm.LastOutcome == OperationOutcome.Committed,
                "mixed transaction: two updates, one delete, one insert");
            var actual = await independent.QueryAsync(scope);
            Check(actual.Select(x => x.Id).SequenceEqual([b, d, moved]) &&
                actual.Single(x => x.Id == moved).City == "External" &&
                vm.ModelItemsShadow[0].Id == moved && vm.ModelItems[0].City == "External" && !vm.IsDirty, "key and full result refresh");
            // Duplicate key update after an earlier staged deletion must roll back both.
            vm.MoveAt(1);
            await vm.DeleteAsync(); // delete b
            vm.MoveAt(0);
            vm.ModelItem!.Id = d; // conflicts with retained d
            bool rejected = false;
            try { await vm.SaveCollectionAsync(); } catch { rejected = true; }
            Check(rejected && vm.IsDirty && vm.CommittedCount == 3 && (await independent.QueryAsync(scope)).Count == 3,
                "mixed rollback preserves persisted and working rows");
            vm.UndoCollectionRow(0);
            Check(vm.ModelItems[0].Id == moved && vm.IsDirty, "row-only undo retains deletion");
            vm.RestoreCollectionRow(1);
            Check(!vm.IsDirty && vm.Count == 3, "restore staged deletion by committed position");
            vm.AddNew();
            vm.ModelItem!.Id = a;
            vm.ModelItem.Name = "Discard";
            vm.Undo();
            Check(vm.Count == 3 && !vm.IsDirty, "undo whole collection");
            Check(await vm.SaveCollectionAsync() == 0 && vm.LastOutcome == OperationOutcome.NoOp, "no-op collection write");
            committedCounts.Clear();
            // Empty working list can still save staged deletes.
            while (vm.Count > 0) { vm.MoveFirst(); await vm.DeleteAsync(); }
            Check(vm.ModelItem is null && vm.IsDirty && vm.CanExecute(ViewModelCommand.Save), "save all deletes");
            await vm.SaveAsync();
            Check(vm.LastOutcome == OperationOutcome.Committed && vm.CommittedCount == 0 &&
                (await independent.QueryAsync(scope)).Count == 0, "empty collection commit");
            Check(committedCounts.SequenceEqual([0]), "committed count published once after successful collection save");
            vm.EndCollectionEdit();
            Check(!vm.IsCollectionEditing && vm.Count == 0, "return to ordinary mode");
            Console.WriteLine("PASS F21.3.3 mixed CRUD, shadow isolation, selective update, mutable key, validation, undo and rollback");
        }
        finally
        {
            var remaining = await independent.QueryAsync(scope);
            if (remaining.Count > 0)
                await independent.ApplyAsync(remaining.Select(row => new Change<Customer>(ChangeKind.Delete, row, row)).ToArray());
        }
    }

    public static async Task RunVersionedAsync(IPasseroRepository<VersionedRecord> repository,
        IPasseroRepository<VersionedRecord> independent)
    {
        var scope = new QuerySpec(Filters: [new(nameof(VersionedRecord.Name), "F233", FilterOperator.StartsWith)]);
        await repository.ApplyAsync([new(ChangeKind.Insert, new() { Name = "F233 A" }),
            new(ChangeKind.Insert, new() { Name = "F233 B" })]);
        try
        {
            await using var vm = new ViewModel<VersionedRecord>(repository);
            await vm.LoadAsync(scope);
            vm.BeginCollectionEdit();
            vm.ModelItems[0].Name = "F233 Changed";
            vm.AddNew(); vm.ModelItem!.Name = "F233 New";
            Check(await vm.SaveCollectionAsync() == 2 && vm.ModelItemsShadow[0].Version == 2 &&
                vm.ModelItemsShadow[2].Id > 0 && vm.ModelItemsShadow[2].Version == 1, "identity and version returned");
            var external = (await independent.QueryAsync(scope))[1];
            var original = EntityMap<VersionedRecord>.Instance.Clone(external);
            external.Name = "F233 External";
            await independent.ApplyAsync([new(ChangeKind.Update, external, original)]);
            vm.ModelItems[0].Name = "F233 Rollback";
            vm.ModelItems[1].Name = "F233 Stale";
            await Reject<System.Data.DBConcurrencyException>(() => vm.SaveCollectionAsync());
            Check((await independent.QueryAsync(scope))[0].Name == "F233 Changed" && vm.ModelItemsShadow[1].Version == 1
                && vm.IsDirty, "stale collection update rolls back earlier write");
            vm.Undo();
            await vm.ReloadAsync();
            Check(vm.ModelItemsShadow[1].Version == 2, "reload refreshes version");
            Console.WriteLine("PASS F21.3.3 generated identity and optimistic concurrency");
        }
        finally
        {
            var remaining = await independent.QueryAsync(scope);
            if (remaining.Count > 0)
                await independent.ApplyAsync(remaining.Select(row => new Change<VersionedRecord>(ChangeKind.Delete, row, row)).ToArray());
        }
    }

    public static async Task RunStateAsync()
    {
        var repo = new GateRepository();
        await using var vm = new ViewModel<Customer>(repo);
        await vm.LoadAsync();
        vm.BeginCollectionEdit();
        vm.ModelItem!.Name = "Submitted";
        var task = vm.SaveCollectionAsync();
        Check(vm.IsBusy && vm.ModelItemsShadow[0].Name == "Original", "no before-commit publication");
        vm.ModelItems[0].Name = "Late mutation";
        repo.Gate.SetResult();
        Check(await task == 1 && vm.ModelItem!.Name == "Submitted" && !vm.IsDirty && repo.Last!.Single().Item.Name == "Submitted",
            "transaction snapshots and authoritative publication");
        vm.ModelItem.Name = "Cancel";
        repo.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        task = vm.SaveCollectionAsync();
        vm.CancelOperation();
        await Reject<OperationCanceledException>(() => task);
        Check(vm.LastExecutionResult is { IsCanceled: true, Failed: true, Exception: OperationCanceledException }, "unified cancellation retains original exception");
        Check(vm.IsDirty && vm.ModelItemsShadow[0].Name == "Submitted" && vm.WasOperationCanceled, "cancellation");
        repo.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        repo.Unknown = true;
        task = vm.SaveCollectionAsync();
        repo.Gate.SetResult();
        await Reject<CommitOutcomeUnknownException>(() => task);
        Check(vm.LastExecutionResult is { RequiresReconciliation: true, IsCommitted: false, Failed: true }, "unified unknown outcome");
        Check(vm.RequiresReconciliation && !vm.CanExecute(ViewModelCommand.Save), "ambiguous commit blocks writes");
        await Reject<InvalidOperationException>(() => vm.SaveCollectionAsync());
        await vm.ReconcileAsync();
        Check(vm.IsCollectionEditing && !vm.RequiresReconciliation && !vm.IsDirty && vm.ModelItem!.Name == "Original",
            "explicit reconcile reestablishes collection");
        Console.WriteLine("PASS F21.3.3 cancellation, snapshot freezing and ambiguous-outcome recovery");
    }

    private sealed class GateRepository : ICollectionChangeRepository<Customer>
    {
        public TaskCompletionSource Gate { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<Change<Customer>>? Last { get; private set; }
        public bool Unknown { get; set; }
        public Task<IReadOnlyList<Customer>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Customer>>([new() { Id = 1, Name = "Original" }]);
        public Task ApplyAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
        public Task<IReadOnlyList<Customer>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<Customer>> changes,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public async Task<IReadOnlyList<Customer>> ApplyAndReturnAsync(IReadOnlyList<Change<Customer>> changes,
            CancellationToken cancellationToken = default)
        {
            Last = changes;
            await Gate.Task.WaitAsync(cancellationToken);
            if (Unknown) throw new CommitOutcomeUnknownException(new IOException("test"));
            return changes.Select(c => c.Item).ToArray();
        }
    }
}
