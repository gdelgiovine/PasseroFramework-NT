using Microsoft.Extensions.DependencyInjection;
using Passero.Framework.NT;
using Passero.Framework.NT.DependencyInjection;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class SessionTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("F14: " + message);
    }
    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new Exception("F14: expected " + typeof(T).Name);
    }

    internal static async Task RunAsync()
    {
        var services = new ServiceCollection();
        services.AddPasseroSession(_ => new(Guid.NewGuid(), "subject", "tenant"),
            sp => new FakeFactory(sp.GetRequiredService<PasseroSessionContext>()))
            .AddPasseroViewModel<Customer>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        { ValidateScopes = true, ValidateOnBuild = true });
        await Expect<InvalidOperationException>(() => Task.FromResult(provider.GetRequiredService<PasseroSession>()));
        var a = provider.CreateAsyncScope();
        await using var b = provider.CreateAsyncScope();
        var sa = a.ServiceProvider.GetRequiredService<PasseroSession>();
        var sb = b.ServiceProvider.GetRequiredService<PasseroSession>();
        var fa = (FakeFactory)a.ServiceProvider.GetRequiredService<IRepositoryFactory>();
        var fb = (FakeFactory)b.ServiceProvider.GetRequiredService<IRepositoryFactory>();
        var va = a.ServiceProvider.GetRequiredService<ViewModel<Customer>>();
        var va2 = a.ServiceProvider.GetRequiredService<ViewModel<Customer>>();
        Check(sa != sb && sa.Context.SessionId != sb.Context.SessionId && fa != fb &&
            ReferenceEquals(sa.Context, fa.Context) && ReferenceEquals(sa.Context, va.SessionContext) &&
            va != va2 && ReferenceEquals(sa, a.ServiceProvider.GetRequiredService<PasseroSession>()), "scope identity and transient editors");
        va.AddNew();
        va.ModelItem!.Name = "isolated";
        Check(va2.ModelItem is null, "independent edit buffers");
        Check(sa.CreateRepository<Customer>() is IPartialUpdateRepository<Customer>, "raw repository capability preserved");
        _ = sa.CreateSqlQuery<Customer>();
        var discarded = sa.CreateUnitOfWork();
        var pending = discarded.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = 1, Name = "Pending" })]);
        await a.DisposeAsync();
        Check(sa.IsClosing && sa.LifetimeToken.IsCancellationRequested && va.IsDisposed && va2.IsDisposed &&
            discarded.State == UnitOfWorkState.RolledBack && !pending.IsCommitted &&
            fa.RepositoryDisposals == 4 && fa.Disposals == 1 && !sb.IsClosing && fb.Disposals == 0,
            "async scope disposal, pending unit and independent scope");
        await Expect<ObjectDisposedException>(() => Task.FromResult(sa.CreateRepository<Customer>()));
        await Expect<ObjectDisposedException>(() => va.LoadAsync());

        var factory = new FakeFactory(new(Guid.NewGuid())) { BlockQuery = true };
        var session = new PasseroSession(factory.Context, factory);
        var vm = session.CreateViewModel<Customer>();
        var querying = vm.LoadAsync();
        await factory.QueryEntered.Task;
        var close = session.DisposeAsync().AsTask();
        await Expect<OperationCanceledException>(() => querying);
        await close;
        await session.DisposeAsync();
        Check(vm.IsDisposed && vm.WasOperationCanceled && factory.QueryExited &&
            !factory.DisposedDuringQuery && factory.RepositoryDisposals == 1 && factory.Disposals == 0,
            "cancellation, quiescence, idempotent disposal, borrowed factory");

        var f = new FakeFactory(new(Guid.NewGuid()));
        var s = new PasseroSession(f.Context, f);
        _ = s.CreateRepository<Customer>();
        var unit = (FakeUnit)s.CreateUnitOfWork();
        var result = unit.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = 1, Name = "Commit" })]);
        var write = unit.CommitAsync();
        await unit.Entered.Task;
        var closing = s.DisposeAsync().AsTask();
        Check(!closing.IsCompleted && f.RepositoryDisposals == 0 && !result.IsCommitted, "wait for commit boundary");
        unit.Release.SetResult();
        await write;
        await closing;
        Check(unit.State == UnitOfWorkState.Committed && result.IsCommitted && unit.TransactionDisposed &&
            f.RepositoryDisposals == 1, "commit remains authoritative and disposal follows cleanup");
        var borrowed = f.Create<Customer>();
        var standalone = new ViewModel<Customer>(borrowed);
        await standalone.DisposeAsync();
        Check(f.RepositoryDisposals == 1, "direct editor borrows repository");
        await ((IAsyncDisposable)borrowed).DisposeAsync();
        Console.WriteLine("PASS F14 scope isolation, capabilities, cancellation, ownership and commit boundary");
    }

    internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine)
    {
        var context = new PasseroSessionContext(Guid.NewGuid());
        IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
        await using var session = new PasseroSession(context, factory);
        var vm = session.CreateViewModel<Customer>();
        var repo = session.CreateRepository<Customer>();
        Check(repo is IPartialUpdateRepository<Customer> && session.SupportsSqlQueries && session.SupportsUnitOfWork &&
            vm.SessionContext == context, "provider capabilities");
        _ = session.CreateSqlQuery<Customer>();
        const int id = 140001;
        QuerySpec Query(int key) => new(Filters: [new(nameof(Customer.Id), key)]);
        await vm.LoadAsync(Query(id));
        vm.AddNew();
        vm.ModelItem!.Id = id;
        vm.ModelItem.Name = "F14";
        await vm.SaveAsync();
        var edit = vm.CreateBatchEdit(0);
        edit.Item.Name = "F14 edited";
        Check(await vm.SaveBatchAsync([edit]) == 1, "batch via session");
        var unit = session.CreateUnitOfWork();
        var result = unit.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = id + 1, Name = "F14 UoW" })]);
        await unit.CommitAsync();
        Check(unit.SessionContext == context && result.IsCommitted &&
            (await repo.QueryAsync(Query(id))).Single().Name == "F14 edited", "provider committed data");
        await repo.ApplyAsync([new(ChangeKind.Delete, new Customer { Id = id }), new(ChangeKind.Delete, new Customer { Id = id + 1 })]);
        Console.WriteLine($"PASS F14 session provider: {options.Provider}/{engine}");
    }

    private sealed class FakeFactory(PasseroSessionContext context) : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAsyncDisposable
    {
        public PasseroSessionContext Context { get; } = context;
        public bool BlockQuery { get; init; }
        public TaskCompletionSource QueryEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool QueryExited, DisposedDuringQuery;
        public int RepositoryDisposals, Disposals;
        public IPasseroRepository<T> Create<T>() where T : class, new() => new FakeRepo<T>(this);
        public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new() => new FakeRepo<T>(this);
        public UnitOfWork CreateUnitOfWork() => new FakeUnit();
        public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; }
    }

    private sealed class FakeRepo<T>(FakeFactory owner) : IPartialUpdateRepository<T>, ISqlQueryRepository<T>, IAsyncDisposable where T : class, new()
    {
        public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
        {
            if (owner.BlockQuery)
            {
                owner.QueryEntered.SetResult();
                try { await Task.Delay(Timeout.Infinite, cancellationToken); }
                finally { owner.QueryExited = true; }
            }
            return [];
        }
        public Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<T>>([]);
        public Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<T>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<T>>(changes.Select(c => c.Item).ToArray());
        public ValueTask DisposeAsync()
        {
            owner.RepositoryDisposals++;
            if (owner.BlockQuery && !owner.QueryExited) owner.DisposedDuringQuery = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeUnit : UnitOfWork
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool TransactionDisposed;
        protected override Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) =>
            Task.FromResult<IUnitOfWorkTransaction>(new Transaction(this));
        private sealed class Transaction(FakeUnit owner) : IUnitOfWorkTransaction
        {
            public Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new() =>
                Task.FromResult<IReadOnlyList<T>>(changes.Select(c => c.Item).ToArray());
            public async Task CommitAsync(CancellationToken ct) { owner.Entered.SetResult(); await owner.Release.Task; }
            public Task RollbackAsync(CancellationToken ct) => Task.CompletedTask;
            public ValueTask DisposeAsync() { owner.TransactionDisposed = true; return ValueTask.CompletedTask; }
        }
    }
}
