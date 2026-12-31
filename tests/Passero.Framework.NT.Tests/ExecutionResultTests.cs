using System.Data;
using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class ExecutionResultTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("F21.3.4: " + message);
    }

    public static async Task RunAsync(IUnitOfWorkFactory factory)
    {
        var repo = factory.Create<Customer>();
        Check(repo is IExecutionResultRepository<Customer>, "native capability retained by factory");
        const int id = 8201, nextId = 8202;
        var scope = new QuerySpec(Filters: [new(nameof(Customer.Id), id, FilterOperator.GreaterOrEqual),
            new(nameof(Customer.Id), nextId, FilterOperator.LessOrEqual)]);
        try
        {
            var empty = await repo.QueryWithResultAsync(scope);
            Check(empty is { Success: true, HasValue: true } && empty.Value!.Count == 0, "empty query is successful");
            var noOp = await repo.ApplyAndReturnWithResultAsync([]);
            Check(noOp is { Warning: true, Success: true, IsCommitted: false, Outcome: OperationOutcome.NoOp }, "empty write is not a commit");
            var inserted = await repo.ApplyAndReturnWithResultAsync([new(ChangeKind.Insert, new() { Id = id, Name = "F234" })]);
            Check(inserted is { Success: true, IsCommitted: true, HasValue: true } && inserted.Value!.Single().Id == id &&
                ReferenceEquals(inserted.Value, inserted.ToExecutionResult().Value), "typed and untyped committed values");
            var before = inserted.Value!.Single();
            var invalid = await repo.ApplyAndReturnWithResultAsync([new(ChangeKind.Insert, new() { Id = nextId, Name = "" })]);
            Check(invalid is { Failed: true, HasValue: false, ErrorKind: ExecutionErrorKind.Validation }, "validation classified");
            var stale = await repo.ApplyAndReturnWithResultAsync([new(ChangeKind.Delete, new() { Id = nextId, Name = "Absent" })]);
            Check(stale is { Failed: true, Outcome: OperationOutcome.RolledBack, ErrorKind: ExecutionErrorKind.Concurrency, Exception: DBConcurrencyException }, "native rollback and concurrency");
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            var canceled = await repo.ApplyAndReturnWithResultAsync([new(ChangeKind.Update, new() { Id = id, Name = "Canceled" }, before)], cancel.Token);
            Check(canceled is { Failed: true, IsCanceled: true, IsCommitted: false }, "pre-commit cancellation");
            await using var vm = new ViewModel<Customer>(repo);
            var loaded = await vm.LoadWithResultAsync(scope);
            Check(loaded.Success && vm.Count == 1 && ReferenceEquals(loaded, vm.LastExecutionResult), "VM publishes terminal result");
            Check((await vm.SaveWithResultAsync()).Outcome == OperationOutcome.NoOp, "VM clean save");
            vm.BeginCollectionEdit();
            vm.ModelItem!.Name = "F234 Edited";
            var saved = await vm.SaveCollectionWithResultAsync();
            Check(saved is { Success: true, HasValue: true, IsCommitted: true } && saved.Value == 1 && !vm.IsDirty, "collection result count");
            vm.EndCollectionEdit();
            await using var unit = factory.CreateUnitOfWork();
            var handle = unit.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = nextId, Name = "F234 Unit" })]);
            var commit = await unit.CommitWithResultAsync();
            Check(commit is { Success: true, IsCommitted: true } && handle.Values.Single().Id == nextId &&
                ReferenceEquals(commit, unit.LastExecutionResult), "unit commit publishes handle only after commit");
            Check((await unit.CommitWithResultAsync()).Failed && unit.LastExecutionResult!.IsCommitted, "repeated commit does not reuse result");
            await using var rollback = factory.CreateUnitOfWork();
            rollback.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = nextId, Name = "Duplicate" })]);
            var failed = await rollback.CommitWithResultAsync();
            Check(failed is { Failed: true, Outcome: OperationOutcome.RolledBack, IsCommitted: false }, "unit rollback");
        }
        finally
        {
            var rows = await repo.QueryAsync(scope);
            if (rows.Count != 0) await repo.ApplyAsync(rows.Select(row => new Change<Customer>(ChangeKind.Delete, row, row)).ToArray());
        }
        Console.WriteLine("PASS F21.3.4 native execution results, typed values, validation, rollback, cancellation, VM and UoW");
    }

    public static async Task RunStateAsync()
    {
        var error = new InvalidOperationException("sensitive diagnostic");
        var repo = new FakeRepository(error);
        var failure = await repo.QueryWithResultAsync(new());
        Check(failure.Failed && !failure.HasValue && failure.Value is null && ReferenceEquals(error, failure.Exception)
            && !failure.ResultMessage.Contains("sensitive"), "safe summary and original exception");
        try { failure.ThrowIfFailed(); throw new Exception("missing throw"); }
        catch (InvalidOperationException ex) { Check(ReferenceEquals(error, ex), "rethrow original"); }
        await using var vm = new ViewModel<Customer>(repo);
        ExecutionResult? notifiedResult = null, eventResult = null;
        int extraNotifications = 0;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.LastOutcome)) notifiedResult = vm.LastExecutionResult;
            if (e.PropertyName == nameof(vm.LastExecutionResult)) extraNotifications++;
        };
        vm.TransitionFinished += (_, e) => eventResult = e.ExecutionResult;
        var load = await vm.LoadWithResultAsync();
        Check(load.Failed && ReferenceEquals(error, vm.LastExecutionResult!.Exception), "VM failed query");
        Check(extraNotifications == 0 && ReferenceEquals(load, notifiedResult) &&
            ReferenceEquals(load, eventResult), "result available through unchanged lifecycle notifications");
        var result = ExecutionResult.FromOutcome("test", OperationOutcome.Committed, cleanupError: error);
        Check(result is { Warning: true, Success: true, IsCommitted: true }, "cleanup warning does not hide commit");
        Check(ExecutionResult.FromException("test", new CommittedPublicationException(error)) is { Failed: true, IsCommitted: true, RequiresReconciliation: true }, "committed but unpublished");
        Check(ExecutionResult.FromException("test", new RollbackFailedException(error, error)) is { Failed: true, RequiresReconciliation: true, CleanupError: not null }, "rollback failure");
        Console.WriteLine("PASS F21.3.4 result contract, original exception and safe messages");
    }

    private sealed class FakeRepository(Exception error) : IPasseroRepository<Customer>
    {
        public Task<IReadOnlyList<Customer>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default) => throw error;
        public Task ApplyAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default) => throw error;
    }
}
