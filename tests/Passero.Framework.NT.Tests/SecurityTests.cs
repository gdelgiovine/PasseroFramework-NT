using System.Data;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class SecurityTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("F16: " + name);
    }
    private static async Task Expect<T>(Func<Task> run) where T : Exception
    {
        try { await run(); }
        catch (T) { return; }
        throw new Exception($"F16 expected {typeof(T).Name}");
    }
    private sealed class Policy : IDataAuthorizationPolicy
    {
        public bool Revoked, DenyDelete, DenyMemberRead;
        public SqlQuerySpec? Approved;
        public DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation)
        {
            if (Revoked || operation == DataOperation.Delete && DenyDelete) return null;
            var tenant = int.Parse(identity.TenantId!);
            if (model == typeof(CompositeRecord))
                return new(false, [new(nameof(CompositeRecord.Tenant), tenant)],
                    operation == DataOperation.Update || operation == DataOperation.Read && DenyMemberRead ? [nameof(CompositeRecord.Label)] : null);
            if (model == typeof(F08Master)) return new(false, [new(nameof(F08Master.Mark), tenant)]);
            // Caller supplies -1, but actual FK from generated parent is different.
            if (model == typeof(F08Detail)) return new(false, [new(nameof(F08Detail.MasterId), -1)]);
            return null;
        }
        public IReadOnlyList<SqlQuerySpec> GetApprovedSql(PasseroSessionContext identity, Type projection) =>
            !Revoked && projection == typeof(SecurityProjection) && Approved is not null ? [Approved] : [];
    }
    private sealed class Revoke(Policy policy) : IPersistenceInterceptor
    {
        public ValueTask BeforeCommitAsync(PersistenceOperation operation, CancellationToken ct)
        { policy.Revoked = true; return ValueTask.CompletedTask; }
    }

    internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine)
    {
        IUnitOfWorkFactory Factory(DatabaseOptions o) => engine == OrmEngine.Dapper ? new DapperRepositoryFactory(o) : new EfRepositoryFactory(o);
        var open = Factory(options);
        const int a = 16001, b = 16002;
        var idA = new PasseroSessionContext(Guid.NewGuid(), "Alice", a.ToString());
        var idB = new PasseroSessionContext(Guid.NewGuid(), "Bob", b.ToString());
        var policyA = new Policy();
        var policyB = new Policy();
        var optsA = options with { Authorization = new(idA, policyA) };
        var fa = Factory(optsA);
        var fb = Factory(options with { Authorization = new(idB, policyB) });
        await Expect<PasseroAuthorizationException>(() => Task.FromResult(new PasseroSession(idB, fa)));
        await using var sa = new PasseroSession(idA, fa);
        await using var sb = new PasseroSession(idB, fb);
        var raw = open.Create<CompositeRecord>();
        var ra = sa.CreateRepository<CompositeRecord>();
        var rb = sb.CreateRepository<CompositeRecord>();
        await ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = a, Code = 1, Label = "A1" }),
            new(ChangeKind.Insert, new() { Tenant = a, Code = 2, Label = "A2" })]);
        await rb.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = b, Code = 1, Label = "B" })]);
        Check((await ra.QueryAsync(new())).Count == 2 && (await rb.QueryAsync(new())).Single().Tenant == b, "two identities");
        await HostAuthenticationTests.RunProviderAsync(options, engine, a, b);
        var or = new QuerySpec(Filters: [new(nameof(CompositeRecord.Tenant), b), new(nameof(CompositeRecord.Code), 2)], Match: FilterMatch.Any)
        { Criteria = Criterion.Any(Criterion.Where(nameof(CompositeRecord.Tenant), b), Criterion.Where(nameof(CompositeRecord.Code), 2)) };
        Check((await ra.QueryAsync(or)).Single().Tenant == a, "mandatory AND with caller OR and criteria");
        Check((await ra.QueryAsync(new(1, 1))).Single().Code == 2, "scope before paging");
        var seek = new QueryBuilder<CompositeRecord>().OrderBy(nameof(CompositeRecord.Tenant)).OrderBy(nameof(CompositeRecord.Code)).Seek(1).Build();
        var page = (await ra.QueryAsync(seek)).Single();
        Check((await ra.QueryAsync(seek with { Keyset = QueryBuilder<CompositeRecord>.Cursor(page, seek) })).Single().Code == 2, "scope before keyset");
        await Expect<PasseroAuthorizationException>(() => sa.CreateRepository<Customer>().QueryAsync(new()));
        policyA.DenyMemberRead = true;
        await Expect<PasseroAuthorizationException>(() => ra.QueryAsync(new()));
        policyA.DenyMemberRead = false;
        var original = (await ra.QueryAsync(new())).First();
        var map = EntityMap<CompositeRecord>.Instance;
        var edit = map.Clone(original);
        edit.Label = "A modified";
        var partial = (IPartialUpdateRepository<CompositeRecord>)ra;
        await partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, edit, original)]);
        var moved = map.Clone(edit);
        moved.Tenant = b;
        await Expect<PasseroAuthorizationException>(() => partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, moved, edit)]));
        moved = map.Clone(edit);
        moved.Code = 3;
        await Expect<PasseroAuthorizationException>(() => partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, moved, edit)]));
        await Expect<PasseroAuthorizationException>(() => ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = b, Code = 9 })]));
        await Expect<PasseroAuthorizationException>(() => ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = a, Code = 9 }),
            new(ChangeKind.Insert, new() { Tenant = b, Code = 9 })]));
        Check((await ra.QueryAsync(new())).Count == 2, "mixed batch rollback");

        // Unauthorized stored row cannot be selected by a forged original and forged target.
        var masters = open.Create<F08Master>();
        var foreign = (await masters.ApplyAndReturnAsync([new(ChangeKind.Insert, new() { Mark = b })])).Single();
        var protectedMaster = sa.CreateRepository<F08Master>();
        var forged = new F08Master { Id = foreign.Id, Mark = a };
        await Expect<DBConcurrencyException>(() => protectedMaster.ApplyAsync([new(ChangeKind.Update, forged, forged)]));
        await Expect<DBConcurrencyException>(() => protectedMaster.ApplyAsync([new(ChangeKind.Delete, forged, forged)]));
        Check((await masters.QueryAsync(new(Filters: [new(nameof(F08Master.Id), foreign.Id)]))).Single().Mark == b, "stored scope in UPDATE and DELETE, not client snapshot");
        var local = (await protectedMaster.ApplyAndReturnAsync([new(ChangeKind.Insert, new() { Mark = a })])).Single();
        Check(local.Id > 0 && (await protectedMaster.QueryAsync(new())).Single().Id == local.Id, "protected generated identity");
        await using (var uow = sa.CreateUnitOfWork())
        {
            var parent = uow.Enqueue<F08Master>([new(ChangeKind.Insert, new() { Mark = a })]);
            var child = uow.EnqueueDependent<F08Master, F08Detail>(parent, 0,
                [new(ChangeKind.Insert, new() { MasterId = -1 })], new ForeignKeyBinding(nameof(F08Master.Id), nameof(F08Detail.MasterId)));
            await Expect<PasseroAuthorizationException>(() => uow.CommitAsync());
            Check(uow.State == UnitOfWorkState.RolledBack && !parent.IsCommitted && !child.IsCommitted, "FK resolved before authorization and full UoW rollback");
        }
        Check((await protectedMaster.QueryAsync(new())).Count == 1, "no committed parent prefix");

        await using (var uow = sa.CreateUnitOfWork())
        {
            var c = uow.Enqueue<CompositeRecord>([new(ChangeKind.Insert, new() { Tenant = a, Code = 7, Label = "unit" })]);
            await uow.CommitAsync();
            Check(c.IsCommitted && c.Values.Single().Code == 7, "authorized unit commit");
            await ra.ApplyAsync([new(ChangeKind.Delete, c.Values.Single(), c.Values.Single())]);
        }

        // Authorization revocation in F13 precommit callback must not commit or produce unknown outcome.
        var revoking = Factory(optsA with { PersistenceInterceptor = new Revoke(policyA) });
        await Expect<PasseroAuthorizationException>(() => revoking.Create<CompositeRecord>().ApplyAsync(
            [new(ChangeKind.Insert, new() { Tenant = a, Code = 8 })]));
        policyA.Revoked = false;
        await using (var uow = revoking.CreateUnitOfWork())
        {
            var change = uow.Enqueue<CompositeRecord>([new(ChangeKind.Insert, new() { Tenant = a, Code = 8 })]);
            await Expect<PasseroAuthorizationException>(() => uow.CommitAsync());
            Check(uow.State == UnitOfWorkState.RolledBack && !change.IsCommitted, "UoW precommit revocation");
        }
        policyA.Revoked = false;
        Check((await ra.QueryAsync(new())).Count == 2, "revocation rolls back standalone and UoW");

        var vm = sa.CreateViewModel<CompositeRecord>();
        await vm.LoadAsync();
        Check(vm.CanEditMember(nameof(CompositeRecord.Label)) &&
            !vm.CanEditMember(nameof(CompositeRecord.Code), allowExistingKeyEdit: true), "RAD member grant hint");
        policyA.Revoked = true;
        Check(!vm.CanEditMember(nameof(CompositeRecord.Label)), "RAD revoked member grant");
        policyA.Revoked = false;
        policyA.DenyDelete = true;
        Check(!vm.CanExecute(ViewModelCommand.Delete), "UI hint reflects policy");
        await Expect<PasseroAuthorizationException>(() => vm.DeleteAsync());
        policyA.DenyDelete = false;

        // Host registers an already-scoped SQL projection. A text-identical client instance is not approved.
        var d = new SqlDialect(options.Provider);
        var approved = new SqlQuerySpec($"SELECT {d.Quote("CODE")} AS {d.Quote(nameof(SecurityProjection.Code))} FROM {d.Quote("COMPOSITE_RECORD")} WHERE {d.Quote("TENANT")} = {d.Parameter("tenant")}",
            [new("tenant", a, DbType.Int32)]);
        policyA.Approved = approved;
        var sql = sa.CreateSqlQuery<SecurityProjection>();
        Check((await sql.QuerySqlAsync(approved)).Count == 2, "approved scoped SQL");
        await Expect<PasseroAuthorizationException>(() => sql.QuerySqlAsync(new(approved.CommandText, approved.Parameters)));
        await Expect<PasseroAuthorizationException>(() => sb.CreateSqlQuery<SecurityProjection>().QuerySqlAsync(approved));
        await Expect<PasseroAuthorizationException>(() => ((ISqlQueryRepository<CompositeRecord>)ra).QuerySqlAsync(approved));

        await protectedMaster.ApplyAsync([new(ChangeKind.Delete, local, local)]);
        await masters.ApplyAsync([new(ChangeKind.Delete, foreign, foreign)]);
        foreach (var t in new[] { a, b })
        {
            var rows = await raw.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Tenant), t)]));
            await raw.ApplyAsync(rows.Select(r => new Change<CompositeRecord>(ChangeKind.Delete, r, r)).ToArray());
        }
        Console.WriteLine($"PASS F16 authorization, row scopes, SQL, member restrictions, generated identity, rollback: {options.Provider}/{engine}");
    }
}

public sealed class SecurityProjection
{
    public int Code { get; set; }
}
