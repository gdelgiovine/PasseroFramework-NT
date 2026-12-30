using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class UnitOfWorkTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException($"F07: {message}");
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"F07: expected {typeof(T).Name}");
    }

    private static Task Read<T>(UnitOfWorkResult<T> result) where T : class, new() =>
        Task.FromResult(result.Values);

    public static async Task RunSqliteAsync()
    {
        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            var path = Path.Combine(Path.GetTempPath(), $"passero-uow-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False;Foreign Keys=True");
                await using (var ctx = new PasseroDbContext<Customer>(EfRepositoryFactory.CreateOptions<Customer>(options)))
                {
                    await ctx.Database.EnsureCreatedAsync();
                    await ctx.Database.ExecuteSqlRawAsync(
                        "CREATE TABLE VERSIONED_RECORD (ID INTEGER PRIMARY KEY AUTOINCREMENT, VERSION INTEGER NOT NULL, NAME TEXT NOT NULL)");
                    await ctx.Database.ExecuteSqlRawAsync(
                        "CREATE TABLE COMPOSITE_RECORD (TENANT INTEGER NOT NULL, CODE INTEGER NOT NULL, LABEL TEXT NULL, PRIMARY KEY (TENANT,CODE))");
                    foreach (var ddl in MasterDetailTests.Schema(DatabaseProvider.Sqlite))
                        await ctx.Database.ExecuteSqlRawAsync(ddl);
                }
                IUnitOfWorkFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                IRepositoryFactory other = engine == OrmEngine.Dapper ? new EfRepositoryFactory(options) : new DapperRepositoryFactory(options);
                await RunAsync(factory, other);
                await MasterDetailTests.RunAsync(factory, other);
                await HybridTests.RunAsync(options, engine);
                await SecurityTests.RunProviderAsync(options, engine);
            }
            finally { File.Delete(path); }
        }
    }

    public static async Task RunAsync(IUnitOfWorkFactory factory, IRepositoryFactory other)
    {
        var customerRepo = other.Create<Customer>();
        var versionRepo = other.Create<VersionedRecord>();
        var compositeRepo = other.Create<CompositeRecord>();
        var customer = new Customer { Id = 6001, Name = "F07 customer", City = "Rome" };
        var version = new VersionedRecord { Name = "F07 generated" };
        var composite = new CompositeRecord { Tenant = 6001, Code = 1, Label = "F07 composite" };
        Customer committedCustomer;
        VersionedRecord committedVersion;
        CompositeRecord committedComposite;
        await using (var uow = factory.CreateUnitOfWork())
        {
            var a = uow.Enqueue<Customer>([new(ChangeKind.Insert, customer)]);
            var b = uow.Enqueue<VersionedRecord>([new(ChangeKind.Insert, version)]);
            var c = uow.Enqueue<CompositeRecord>([new(ChangeKind.Insert, composite)]);
            Check(!a.IsCommitted && !b.IsCommitted && uow.State == UnitOfWorkState.Pending, "pending results hidden");
            await Expect<InvalidOperationException>(() => Read(a));
            customer.Name = "Caller mutation";
            await uow.CommitAsync();
            Check(uow.State == UnitOfWorkState.Committed && a.IsCommitted && b.IsCommitted && c.IsCommitted, "all results published");
            committedCustomer = a.Values.Single();
            committedVersion = b.Values.Single();
            committedComposite = c.Values.Single();
            Check(committedCustomer.Name == "F07 customer" && committedVersion.Id > 0 && committedVersion.Version == 1 &&
                version.Id == 0 && version.Version == 0, "input snapshot and generated propagation");
            var copy = b.Values.Single();
            copy.Name = "Mutation";
            Check(b.Values.Single().Name == "F07 generated", "results are detached");
            await Expect<InvalidOperationException>(() => uow.CommitAsync());
        }
        Check((await customerRepo.QueryAsync(new(Filters: [new(nameof(Customer.Id), 6001)]))).Single().Name == committedCustomer.Name &&
            (await versionRepo.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Id), committedVersion.Id)]))).Single().Version == 1 &&
            (await compositeRepo.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Tenant), 6001)]))).Single().Code == 1,
            "cross-ORM committed multi-model visibility");

        // Update queued customer, then force a stale-version failure in a different model.
        var edit = EntityMap<Customer>.Instance.Clone(committedCustomer);
        edit.Name = "Must rollback";
        var stale = EntityMap<VersionedRecord>.Instance.Clone(committedVersion);
        stale.Name = "Stale";
        var winner = EntityMap<VersionedRecord>.Instance.Clone(committedVersion);
        winner.Name = "Winner";
        await versionRepo.ApplyAsync([new(ChangeKind.Update, winner, committedVersion)]);
        var currentVersion = (await versionRepo.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Id), committedVersion.Id)]))).Single();
        await using (var uow = factory.CreateUnitOfWork())
        {
            var a = uow.Enqueue<Customer>([new(ChangeKind.Update, edit, committedCustomer) { UpdateMode = UpdateMode.ChangedColumns }]);
            var generated = new VersionedRecord { Name = "Rollback generated" };
            var b = uow.Enqueue<VersionedRecord>([new(ChangeKind.Insert, generated), new(ChangeKind.Update, stale, committedVersion)]);
            await Expect<DBConcurrencyException>(() => uow.CommitAsync());
            Check(uow.State == UnitOfWorkState.RolledBack && !a.IsCommitted && !b.IsCommitted &&
                generated.Id == 0 && generated.Version == 0, "cross-model rollback and hidden generated values");
            await Expect<InvalidOperationException>(() => Read(b));
            await Expect<InvalidOperationException>(() => uow.CommitAsync());
        }
        Check((await customerRepo.QueryAsync(new(Filters: [new(nameof(Customer.Id), 6001)]))).Single().Name == committedCustomer.Name &&
            (await versionRepo.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Name), "Rollback generated")]))).Count == 0,
            "all writes reverted");

        // Partial update and mutable composite key on the same connection/transaction.
        edit.Name = "F07 updated";
        var compositeEdit = EntityMap<CompositeRecord>.Instance.Clone(committedComposite);
        compositeEdit.Code = 2;
        await using (var uow = factory.CreateUnitOfWork())
        {
            var a = uow.Enqueue<Customer>([new(ChangeKind.Update, edit, committedCustomer) { UpdateMode = UpdateMode.ChangedColumns }]);
            var b = uow.Enqueue<CompositeRecord>([new(ChangeKind.Update, compositeEdit, committedComposite) { UpdateMode = UpdateMode.ChangedColumns }]);
            await uow.CommitAsync();
            committedCustomer = a.Values.Single();
            committedComposite = b.Values.Single();
            Check(committedCustomer.City == "Rome" && committedComposite.Code == 2, "F06 semantics preserved inside F07");
        }

        await using (var uow = factory.CreateUnitOfWork())
        {
            var a = uow.Enqueue<Customer>([new(ChangeKind.Delete, committedCustomer, committedCustomer)]);
            uow.Enqueue<CompositeRecord>([new(ChangeKind.Delete, committedComposite, committedComposite)]);
            uow.Enqueue<VersionedRecord>([new(ChangeKind.Delete, currentVersion, currentVersion)]);
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            await Expect<OperationCanceledException>(() => uow.CommitAsync(cts.Token));
            Check(uow.State == UnitOfWorkState.RolledBack && !a.IsCommitted, "pre-cancelled unit cannot publish");
        }

        await using (var uow = factory.CreateUnitOfWork())
        {
            uow.Enqueue<Customer>([new(ChangeKind.Delete, committedCustomer, committedCustomer)]);
            uow.Enqueue<CompositeRecord>([new(ChangeKind.Delete, committedComposite, committedComposite)]);
            uow.Enqueue<VersionedRecord>([new(ChangeKind.Delete, currentVersion, currentVersion)]);
            await uow.CommitAsync();
        }
        Check((await customerRepo.QueryAsync(new(Filters: [new(nameof(Customer.Id), 6001)]))).Count == 0 &&
            (await compositeRepo.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Tenant), 6001)]))).Count == 0 &&
            (await versionRepo.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Id), currentVersion.Id)]))).Count == 0,
            "multi-model delete committed");
        Console.WriteLine($"PASS F07 shared transaction, rollback, generated results and partial updates: {factory.GetType().Name}");
    }

    public static async Task RunStateTestsAsync()
    {
        await using (var uow = new FakeUnit())
        {
            var result = uow.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = 1, Name = "Deferred" })]);
            var committing = uow.CommitAsync();
            Check(uow.State == UnitOfWorkState.Committing && !result.IsCommitted && uow.CommitCalls == 1, "commit in flight");
            await Expect<InvalidOperationException>(() => Read(result));
            await Expect<InvalidOperationException>(() => uow.CommitAsync());
            uow.Gate.SetResult();
            await committing;
            Check(result.Values.Single().Name == "Deferred" && uow.State == UnitOfWorkState.Committed, "publication after commit");
        }
        await using (var uow = new FakeUnit { FailCommit = true })
        {
            var result = uow.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = 1, Name = "Unknown" })]);
            uow.Gate.SetResult();
            await Expect<InvalidOperationException>(() => uow.CommitAsync());
            Check(uow.State == UnitOfWorkState.CommitOutcomeUnknown && !result.IsCommitted && uow.RollbackCalls == 1, "ambiguous commit");
            await Expect<InvalidOperationException>(() => uow.CommitAsync());
            Check(uow.CommitCalls == 1, "never retry ambiguous commit");
        }
        await using (var uow = new FakeUnit { FailWrite = true, FailRollback = true })
        {
            var result = uow.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = 1, Name = "Failure" })]);
            await Expect<InvalidOperationException>(() => uow.CommitAsync());
            Check(uow.State == UnitOfWorkState.Failed && uow.CleanupError is not null &&
                uow.Failure?.Message == "Write failed" && !result.IsCommitted && uow.CommitCalls == 0,
                "rollback failure cannot hide primary error");
        }
        await using (var uow = new FakeUnit())
        {
            var result = uow.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = 1, Name = "Discard" })]);
            uow.Rollback();
            Check(uow.State == UnitOfWorkState.RolledBack && uow.CommitCalls == 0 && !result.IsCommitted, "manual discard without transaction");
        }
        Console.WriteLine("PASS F07 publication boundary, single use and ambiguous commit policy");
    }

    private sealed class FakeUnit : UnitOfWork
    {
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int CommitCalls { get; private set; }
        public int RollbackCalls { get; private set; }
        public bool FailCommit { get; init; }
        public bool FailWrite { get; init; }
        public bool FailRollback { get; init; }

        protected override Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) =>
            Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(this));

        private sealed class FakeTransaction(FakeUnit owner) : IUnitOfWorkTransaction
        {
            public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new() =>
                owner.FailWrite ? Task.FromException<IReadOnlyList<T>>(new InvalidOperationException("Write failed")) :
                    Task.FromResult<IReadOnlyList<T>>(changes.Select(c => c.Item).ToArray());
            public async Task CommitAsync(CancellationToken ct)
            {
                owner.CommitCalls++;
                await owner.Gate.Task;
                if (owner.FailCommit) throw new InvalidOperationException("Commit response lost");
            }
            public Task RollbackAsync(CancellationToken ct)
            {
                owner.RollbackCalls++;
                return owner.FailRollback ? Task.FromException(new InvalidOperationException("Rollback failed")) : Task.CompletedTask;
            }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
