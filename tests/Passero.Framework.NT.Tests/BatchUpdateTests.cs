using System.Data;
using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class BatchUpdateTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException($"F06: {message}");
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"F06: expected {typeof(T).Name}");
    }

    // Existing fixture has customers 1 and 2. Run after the legacy regression assertions.
    public static async Task RunAsync(IPasseroRepository<Customer> repository, IPasseroRepository<Customer> other)
    {
        var vm = new ViewModel<Customer>(repository);
        await vm.LoadAsync();
        Check(vm.Count == 2, "fixture");
        var first = vm.CreateBatchEdit(0);
        var second = vm.CreateBatchEdit(1);
        Check(await vm.SaveBatchAsync([first, second]) == 0, "no-op batch");
        first.Item.Name = "Batch first";
        second.Item.City = "Batch city";
        var map = EntityMap<Customer>.Instance;
        var change = new Change<Customer>(ChangeKind.Update, first.Item, first.Original) { UpdateMode = UpdateMode.ChangedColumns };
        Check(map.UpdateProperties(change).Select(x => x.Name).SequenceEqual([nameof(Customer.Name)]), "only changed column selected");
        Check(map.UpdateProperties(change with { UpdateMode = UpdateMode.AllWritable }).Count == 2, "legacy mode retained");
        await Expect<ArgumentException>(() => vm.SaveBatchAsync([first, first]));
        vm.ModelItem!.Name = "dirty";
        await Expect<InvalidOperationException>(() => vm.SaveBatchAsync([first]));
        vm.Undo();

        // Simulate unrelated write via the other ORM after the original was loaded.
        var external = map.Clone(first.Original);
        external.City = "External city";
        await other.ApplyAsync([new(ChangeKind.Update, external, first.Original)]);
        Check(await vm.SaveBatchAsync([second, first]) == 2, "reordered batch count");
        var actual = await other.QueryAsync(new());
        Check(actual[0].Name == "Batch first" && actual[0].City == "External city" &&
            actual[1].City == "Batch city", "unmodified external column preserved");
        Check(vm.Position == 0 && vm.ModelItem!.Name == "Batch first" && vm.ModelItem.City == "External city" &&
            vm.ModelItemShadow!.City == "External city" && !vm.IsDirty, "full authoritative committed shadow");
        Check(first.Item.City == first.Original.City && first.Item.Name == "Batch first", "input not mutated");
        await Expect<InvalidOperationException>(() => vm.SaveBatchAsync([first]));

        var a = vm.CreateBatchEdit(0);
        var b = vm.CreateBatchEdit(1);
        a.Item.Name = "Must rollback";
        b.Item.City = null;
        await other.ApplyAsync([new(ChangeKind.Delete, b.Original, b.Original)]);
        await Expect<DBConcurrencyException>(() => vm.SaveBatchAsync([a, b]));
        Check((await other.QueryAsync(new())).Single().Name == "Batch first", "first statement rolled back");
        Check(vm.Count == 2 && vm.ModelItemShadow!.Name == "Batch first" &&
            vm.ModelItemsShadow[1].City == "Batch city" && a.Item.Name == "Must rollback" &&
            vm.LastOperationError is DBConcurrencyException && !vm.IsBusy && !vm.HasErrors, "failed batch did not publish");
        // Restore the second fixture row; the LIVE caller owns cleanup.
        await other.ApplyAsync([new(ChangeKind.Insert, b.Original)]);
        await vm.ReloadAsync();
        var nullable = vm.CreateBatchEdit(1);
        nullable.Item.City = null;
        Check(await vm.SaveBatchAsync([nullable]) == 1 && (await other.QueryAsync(new()))[1].City is null,
            "changed column can be explicitly set to NULL");
        Console.WriteLine("PASS F06 changed-column update, full snapshots, no-op, stale, reordered batch and rollback");
    }

    public static async Task RunPublicationAsync()
    {
        var repository = new GatedRepository();
        var vm = new ViewModel<Customer>(repository);
        await vm.LoadAsync();
        var edit = vm.CreateBatchEdit(0);
        edit.Item.Name = "Edited";
        var task = vm.SaveBatchAsync([edit]);
        Check(vm.IsBusy && vm.Operation == ViewModelOperation.SaveBatch &&
            vm.ModelItemsShadow[0].Name == "Original" && vm.ModelItem!.Name == "Original", "no before-commit publication");
        edit.Item.Name = "Caller mutation";
        repository.Gate.SetResult();
        Check(await task == 1 && vm.ModelItem!.Name == "Edited", "frozen input and post-commit publication");
        var next = vm.CreateBatchEdit(0);
        next.Item.Name = "Cancelled";
        repository.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        task = vm.SaveBatchAsync([next]);
        vm.CancelOperation();
        await Expect<OperationCanceledException>(() => task);
        Check(vm.ModelItemShadow!.Name == "Edited" && vm.WasOperationCanceled && !vm.IsBusy, "cancel preserves shadow");
        Console.WriteLine("PASS F06 publication boundary and cancellation");
    }

    private sealed class GatedRepository : IPartialUpdateRepository<Customer>
    {
        public TaskCompletionSource Gate { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<IReadOnlyList<Customer>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Customer>>([new() { Id = 1, Name = "Original" }]);
        public Task ApplyAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public async Task<IReadOnlyList<Customer>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<Customer>> changes,
            CancellationToken cancellationToken = default)
        {
            await Gate.Task.WaitAsync(cancellationToken);
            return changes.Select(c => c.Item).ToArray();
        }
    }
}
