using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Hybrid;
using Passero.Framework.NT.Sample;

internal static class HybridTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("F21.3.1: " + message);
    }

    private static async Task RejectAuthorization(Func<Task> action)
    {
        try { await action(); }
        catch (PasseroAuthorizationException) { return; }
        throw new InvalidOperationException("F21.3.1: authorization rejection expected");
    }

    internal static async Task RunAsync(DatabaseOptions options, OrmEngine masterEngine)
    {
        var detailEngine = masterEngine == OrmEngine.Dapper ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
        Dictionary<Type, OrmEngine> routes = new()
        {
            [typeof(Customer)] = masterEngine,
            [typeof(VersionedRecord)] = detailEngine,
            [typeof(F08Detail)] = detailEngine,
            [typeof(F08Leaf)] = detailEngine,
            [typeof(F08Master)] = masterEngine
        };
        var factory = new HybridRepositoryFactory(options, routes, masterEngine);
        routes[typeof(F08Master)] = detailEngine; // factory snapshot, not mutable host state
        Check(factory.GetEngine<F08Master>() == masterEngine &&
            factory.GetEngine<F08Detail>() == detailEngine &&
            factory.GetEngine<CompositeRecord>() == masterEngine, "explicit and fallback routing");
        Check((factory.Create<F08Master>() is DapperRepository<F08Master>) == (masterEngine == OrmEngine.Dapper) &&
            (factory.Create<F08Detail>() is EfRepository<F08Detail>) == (detailEngine == OrmEngine.EntityFrameworkCore),
            "actual repositories (not an enum-only switch)");
        Check(factory.CreateSqlQuery<F08Master>() is not null, "SQL factory capability");

        // Reuse full regression suites inside one genuinely mixed transaction, in both
        // engine directions. Read back through the independent other engine.
        IRepositoryFactory reader = masterEngine == OrmEngine.Dapper
            ? new EfRepositoryFactory(options) : new DapperRepositoryFactory(options);
        await UnitOfWorkTests.RunAsync(factory, reader);
        await MasterDetailTests.RunAsync(factory, reader);

        // A single session owns differently routed repositories and a master/detail editor.
        var context = new PasseroSessionContext(Guid.NewGuid());
        await using var session = new PasseroSession(context, factory);
        var master = session.CreateViewModel<F08Master>();
        var detail = session.CreateViewModel<F08Detail>();
        Check(master.SessionContext == detail.SessionContext &&
            master.Repository.GetType() != detail.Repository.GetType() &&
            (master.Repository is DapperRepository<F08Master>) == (masterEngine == OrmEngine.Dapper) &&
            (detail.Repository is DapperRepository<F08Detail>) == (detailEngine == OrmEngine.Dapper) &&
            session.SupportsSqlQueries && session.SupportsUnitOfWork, "one session owns both engines");
        var key = new ForeignKeyBinding(nameof(F08Master.Id), nameof(F08Detail.MasterId));
        using var coordinator = new MasterDetailCoordinator<F08Master, F08Detail>(master, detail,
            item => new QuerySpec(Filters: [new(nameof(F08Detail.MasterId), item.Id)]), [key]);
        await master.LoadAsync();
        master.AddNew();
        master.ModelItem!.Mark = 100;
        await master.SaveAsync();
        Check(master.LastOutcome == OperationOutcome.Committed, "master saved");
        await coordinator.RefreshAsync();
        Check(coordinator.IsSynchronized && detail.Count == 0, "detail scope");
        detail.AddNew();
        Check(detail.ModelItem!.MasterId == master.ModelItem!.Id, "master key mapped");
        detail.ModelItem.Mark = 101;
        await detail.SaveAsync();
        Check(detail.LastOutcome == OperationOutcome.Committed, "detail saved");
        var qbe = QbeQuery<F08Detail>.ForEntity(fixedQuery: new QuerySpec(
            Filters: [new(nameof(F08Detail.MasterId), master.ModelItem.Id)]));
        var lookup = new QbeSession<F08Detail>(qbe, detail.Repository);
        var preview = await lookup.PreviewAsync(qbe.Build([]));
        Check(preview.Single().Mark == 101, "mixed detail QBE");
        await using var mappedMaster = new ViewModel<F08Master>(master.Repository);
        var mapping = new QbeTargetMapping<F08Detail, F08Master>(
            QbePropertyMapping<F08Detail, F08Master>.Create(x => x.MasterId, x => x.Id));
        var mappedResult = await lookup.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, preview, [0],
            target: QbeResultTarget<F08Detail>.ForQuery(mappedMaster, mapping));
        Check(mappedResult.Success && mappedMaster.ModelItem!.Id == master.ModelItem.Id,
            "cross-model QBE result through both Hybrid engine directions");
        // A linked detail may stage many edits, but cannot write a row under another master.
        master.BeginCollectionEdit();
        Check(master.LastOutcome == OperationOutcome.Vetoed && !master.IsCollectionEditing, "linked master remains single-record");
        detail.BeginCollectionEdit();
        Check(detail.IsCollectionEditing, "scoped detail collection");
        detail.ModelItems[0].MasterId = master.ModelItem!.Id + 1000;
        bool scopeRejected = false;
        try { await detail.SaveCollectionAsync(); }
        catch (InvalidOperationException) { scopeRejected = true; }
        Check(scopeRejected && detail.IsDirty &&
            (await reader.Create<F08Detail>().QueryAsync(new())).Single().MasterId == master.ModelItem.Id,
            "collection write cannot escape committed parent scope");
        master.MoveAt(0);
        Check(master.LastOutcome == OperationOutcome.Vetoed, "dirty detail blocks master transition");
        detail.Undo();
        detail.AddNew();
        Check(detail.ModelItem!.MasterId == master.ModelItem.Id, "collection New inherits parent key");
        detail.ModelItem.Mark = 102;
        Check(await detail.SaveCollectionAsync() == 1 && detail.Count == 2, "scoped detail insert commits");
        await detail.DeleteAsync();
        Check(detail.LastOutcome == OperationOutcome.Succeeded && detail.CommittedCount == 2, "scoped deletion staged");
        Check(await detail.SaveCollectionAsync() == 1 && detail.Count == 1, "scoped deletion commits");
        detail.EndCollectionEdit();
        await using (var unit = session.CreateUnitOfWork())
        {
            unit.Enqueue<F08Detail>([new(ChangeKind.Delete, detail.ModelItemShadow!, detail.ModelItemShadow!)]);
            unit.Enqueue<F08Master>([new(ChangeKind.Delete, master.ModelItemShadow!, master.ModelItemShadow!)]);
            await unit.CommitAsync();
        }
        Check((await reader.Create<F08Master>().QueryAsync(new())).Count == 0 &&
            (await reader.Create<F08Detail>().QueryAsync(new())).Count == 0, "atomic child-first deletion");

        // Revoke access to the first model at the commit boundary, after both engines
        // have executed their writes. Both operations must roll back and results stay hidden.
        routes[typeof(F08Master)] = masterEngine;
        var policy = new RevocablePolicy();
        var protectedFactory = new HybridRepositoryFactory(options with
        {
            Authorization = new(context, policy),
            PersistenceInterceptor = new RevokeBeforeCommit(policy)
        }, routes, masterEngine);
        await using var protectedSession = new PasseroSession(context, protectedFactory);
        await RejectAuthorization(async () =>
        {
            await using var wrong = new PasseroSession(new(Guid.NewGuid()), protectedFactory);
        });
        await using (var unit = protectedSession.CreateUnitOfWork())
        {
            var a = unit.Enqueue<F08Master>([new(ChangeKind.Insert, new() { Mark = 102 })]);
            var b = unit.EnqueueDependent<F08Master, F08Detail>(a, 0,
                [new(ChangeKind.Insert, new() { Mark = 103 })], key);
            await RejectAuthorization(() => unit.CommitAsync());
            Check(unit.State == UnitOfWorkState.RolledBack && !a.IsCommitted && !b.IsCommitted,
                "authorization recheck rolls back both engines");
        }
        Check((await reader.Create<F08Master>().QueryAsync(new())).Count == 0 &&
            (await reader.Create<F08Detail>().QueryAsync(new())).Count == 0, "no authorized prefix leaked");
        Console.WriteLine($"PASS F21.3.1 Hybrid ORM {options.Provider}: {masterEngine} -> {detailEngine}");
    }

    private sealed class RevocablePolicy : IDataAuthorizationPolicy
    {
        internal bool Revoked { get; set; }
        public DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation) =>
            Revoked && model == typeof(F08Master) ? null : DataGrant.All();
    }

    private sealed class RevokeBeforeCommit(RevocablePolicy policy) : IPersistenceInterceptor
    {
        public ValueTask BeforeCommitAsync(PersistenceOperation operation, CancellationToken ct)
        {
            policy.Revoked = true;
            return ValueTask.CompletedTask;
        }
    }
}

