using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class LifecycleTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception($"F13: {message}");
    }
    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new Exception($"F13: expected {typeof(T).Name}");
    }

    internal static async Task RunStateAsync()
    {
        var repo = new MemoryRepository();
        var vm = new ViewModel<Customer>(repo);
        var events = new List<string>();
        bool veto = false;
        vm.TransitionRequested += (_, e) =>
        {
            events.Add($"request:{e.Transition}");
            if (veto) e.Veto();
            // Re-entry must fail before changing the edit session.
            try { vm.AddNew(); throw new Exception("F13 re-entry permitted"); }
            catch (InvalidOperationException) { }
        };
        vm.TransitionRequested += (_, e) => { if (veto) Check(e.IsVetoed, "monotone veto"); };
        vm.TransitionFinished += (_, e) => events.Add($"finish:{e.Transition}:{e.Outcome}");
        await vm.LoadAsync();
        veto = true;
        await vm.ExecuteAsync(ViewModelCommand.Next);
        Check(vm.Position == 0 && vm.LastOutcome == OperationOutcome.Vetoed, "canceled move");
        vm.AddNew();
        Check(vm.ModelItem!.Id == 1 && !vm.AddNewState, "vetoed AddNew");
        veto = false;
        vm.AddNew();
        Check(vm.ModelItem!.Id == 0 && vm.ModelItemShadow is null, "new buffer not old record");
        vm.Undo();
        var validation = new List<string>();
        vm.ValidationStarted += (_, _) => validation.Add("start");
        vm.ValidationCompleted += (_, _) => validation.Add("complete");
        vm.NotifyEdited();
        Check(validation.SequenceEqual(["start", "complete"]), "validation events");
        vm.ModelItem!.Name = "Changed";
        veto = true;
        await vm.SaveAsync();
        Check(repo.Writes == 0 && vm.IsDirty && vm.LastOutcome == OperationOutcome.Vetoed, "vetoed save");
        veto = false;
        vm.PropertyChanging += (_, _) => throw new InvalidOperationException("observer changing");
        vm.PropertyChanged += (_, _) => throw new InvalidOperationException("observer changed");
        vm.TransitionFinished += (_, _) => throw new InvalidOperationException("observer finished");
        await vm.SaveAsync();
        Check(repo.Writes == 1 && vm.LastOutcome == OperationOutcome.Committed && !vm.IsDirty &&
            vm.ModelItemShadow!.Name == "Changed" && vm.LastObserverError is not null, "observer errors cannot break committed publication");
        Check(events.Count(x => x == "finish:Save:Committed") == 1, "one completion");
        vm.ModelItem!.Name = "Unknown";
        repo.Unknown = true;
        await Expect<CommitOutcomeUnknownException>(() => vm.SaveAsync());
        Check(vm.RequiresReconciliation && vm.LastOutcome == OperationOutcome.CommitOutcomeUnknown && vm.IsDirty &&
            !vm.CanExecute(ViewModelCommand.Save), "unknown commit needs reconciliation");
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        repo.Unknown = false;
        await vm.ReconcileAsync();
        Check(!vm.RequiresReconciliation && !vm.IsDirty && vm.ModelItem!.Name == "Changed", "explicit reconciliation");
        vm.ModelItem.Name = "Committed wrong response";
        repo.BadResponse = true;
        await Expect<CommittedPublicationException>(() => vm.SaveAsync());
        Check(vm.RequiresReconciliation && vm.LastOutcome == OperationOutcome.CommittedNeedsReload, "committed but invalid projection");
        repo.BadResponse = false;
        await vm.ReconcileAsync();
        Check(vm.ModelItem!.Name == "Committed wrong response", "reload committed result");
        Console.WriteLine("PASS F13 ViewModel lifecycle, veto, observer faults and reconciliation");
    }

    internal static async Task RunBoundaryAsync()
    {
        var hooks = new Recorder();
        IReadOnlyList<Change<Customer>> changes = [new(ChangeKind.Insert, new Customer { Id = 1, Name = "Boundary" })];
        var rollbacks = 0;
        var commits = 0;
        using var cts = new CancellationTokenSource();
        await StandalonePersistence.ExecuteAsync<Customer>(hooks, changes, rows => rows.ToArray(), (batch, ct) =>
            Task.FromResult(new StandaloneTransaction<Customer>(
                _ => Task.FromResult<IReadOnlyList<Customer>>([batch[0].Item]),
                token => { commits++; Check(!token.CanBeCanceled, "commit ignores late cancellation"); cts.Cancel(); return Task.CompletedTask; },
                _ => { rollbacks++; return Task.CompletedTask; },
                () => ValueTask.FromException(new InvalidOperationException("cleanup after commit")))), cts.Token);
        Check(commits == 1 && rollbacks == 0 && hooks.LastCompletion?.Outcome == OperationOutcome.Committed &&
            hooks.LastCompletion.CleanupError is not null, "late cancellation and cleanup preserve known commit");
        await Expect<CommitOutcomeUnknownException>(() =>
            StandalonePersistence.ExecuteAsync<Customer>(hooks, changes, rows => rows.ToArray(), (batch, ct) =>
                Task.FromResult(new StandaloneTransaction<Customer>(
                    _ => Task.FromResult<IReadOnlyList<Customer>>([batch[0].Item]),
                    _ => Task.FromException(new InvalidOperationException("commit response")),
                    _ => { rollbacks++; return Task.CompletedTask; }, () => ValueTask.CompletedTask)), default));
        Check(rollbacks == 1 && hooks.LastCompletion?.Outcome == OperationOutcome.CommitOutcomeUnknown, "ambiguous standalone commit");
        await Expect<RollbackFailedException>(() =>
            StandalonePersistence.ExecuteAsync<Customer>(hooks, changes, rows => rows.ToArray(), (batch, ct) =>
                Task.FromResult(new StandaloneTransaction<Customer>(
                    _ => Task.FromException<IReadOnlyList<Customer>>(new InvalidOperationException("write failed")),
                    _ => Task.CompletedTask, _ => Task.FromException(new InvalidOperationException("rollback failed")),
                    () => ValueTask.CompletedTask)), default));
        Check(hooks.LastCompletion?.Outcome == OperationOutcome.RollbackFailed, "uncertain rollback");
        Console.WriteLine("PASS F13 standalone transaction outcome and cancellation boundary");
    }

    internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine)
    {
        var hooks = new Recorder();
        var configured = options with { PersistenceInterceptor = hooks };
        IUnitOfWorkFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(configured) : new EfRepositoryFactory(configured);
        var repo = factory.Create<Customer>();
        QuerySpec Query(int id) => new(Filters: [new(nameof(Customer.Id), id)]);
        const int id = 130001;
        var item = new Customer { Id = id, Name = "F13 standalone" };
        await repo.ApplyAsync([new(ChangeKind.Insert, item)]);
        Check(hooks.Events.SequenceEqual(["write", "validated", "commit", "Committed"]) && hooks.ObserverFailures == 1 &&
            (await repo.QueryAsync(Query(id))).Single().Name == item.Name, "standalone hook order and isolated snapshots/observer");
        hooks.Events.Clear();
        hooks.RejectCommit = true;
        await Expect<InvalidOperationException>(() => repo.ApplyAsync([new(ChangeKind.Insert, new Customer { Id = id + 1, Name = "Rollback" })]));
        Check(hooks.Events.SequenceEqual(["write", "validated", "commit", "RolledBack"]) &&
            (await repo.QueryAsync(Query(id + 1))).Count == 0, "precommit failure rolls back");
        hooks.Events.Clear();
        hooks.RejectCommit = false;
        await using (var unit = factory.CreateUnitOfWork())
        {
            var a = unit.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = id + 1, Name = "Parent" })]);
            var b = unit.EnqueueDependent<Customer, Customer>(a, 0,
                [new(ChangeKind.Update, new Customer { Id = id, Name = "Child changed" }, item)],
                new ForeignKeyBinding(nameof(Customer.Id), nameof(Customer.Id)));
            // Child attempts to change its key to an existing parent key: atomic rollback.
            await Expect<Exception>(() => unit.CommitAsync());
            Check(!a.IsCommitted && !b.IsCommitted && hooks.Events.SequenceEqual(["write", "validated", "write", "validated", "RolledBack"]) &&
                (await repo.QueryAsync(Query(id + 1))).Count == 0, "dependent hook observes each entry and rollback");
        }
        hooks.Events.Clear();
        await using (var unit = factory.CreateUnitOfWork())
        {
            var result = unit.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = id + 1, Name = "UoW" })]);
            await unit.CommitAsync();
            Check(result.IsCommitted && hooks.Events.SequenceEqual(["write", "validated", "commit", "Committed"]), "single UoW commit event");
        }
        hooks.Events.Clear();
        var rows = new[] { (await repo.QueryAsync(Query(id))).Single(), (await repo.QueryAsync(Query(id + 1))).Single() };
        await repo.ApplyAsync(rows.Select(x => new Change<Customer>(ChangeKind.Delete, x, x)).ToArray());
        Console.WriteLine($"PASS F13 lifecycle/interceptor {options.Provider}/{engine}");
    }

    private sealed class Recorder : IPersistenceInterceptor
    {
        public List<string> Events { get; } = [];
        public bool RejectCommit { get; set; }
        public int ObserverFailures { get; private set; }
        public PersistenceCompletion? LastCompletion { get; private set; }
        public ValueTask BeforeWriteAsync<T>(PersistenceOperation operation, IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new()
        {
            Events.Add("write");
            foreach (var change in changes)
                if (change.Item is Customer c) c.Name = "Hook must not mutate persisted row";
            return ValueTask.CompletedTask;
        }
        public ValueTask AfterValidationAsync<T>(PersistenceOperation operation, int changeCount, CancellationToken ct) where T : class, new()
        {
            Events.Add("validated");
            return ValueTask.CompletedTask;
        }
        public ValueTask BeforeCommitAsync(PersistenceOperation operation, CancellationToken ct)
        {
            Events.Add("commit");
            if (RejectCommit) throw new InvalidOperationException("Veto commit");
            return ValueTask.CompletedTask;
        }
        public void Completed(PersistenceCompletion completion)
        {
            LastCompletion = completion;
            Events.Add(completion.Outcome.ToString());
            throw new InvalidOperationException("Post-commit observer");
        }
        public void ObserverFailed(PersistenceCompletion completion, Exception error) => ObserverFailures++;
    }

    private sealed class MemoryRepository : IPasseroRepository<Customer>
    {
        private Customer _row = new() { Id = 1, Name = "First" };
        public int Writes { get; private set; }
        public bool Unknown { get; set; }
        public bool BadResponse { get; set; }
        public Task<IReadOnlyList<Customer>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Customer>>([EntityRuntime<Customer>.Resolve().Clone(_row), new Customer { Id = 2, Name = "Second" }]);
        public async Task ApplyAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default) =>
            _ = await ApplyAndReturnAsync(changes, cancellationToken);
        public Task<IReadOnlyList<Customer>> ApplyAndReturnAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default)
        {
            if (Unknown) throw new CommitOutcomeUnknownException(new Exception("lost response"));
            Writes++;
            _row = EntityRuntime<Customer>.Resolve().Clone(changes.Single().Item);
            return Task.FromResult<IReadOnlyList<Customer>>(BadResponse ? [] : [EntityRuntime<Customer>.Resolve().Clone(_row)]);
        }
    }
}
