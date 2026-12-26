using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

internal static class MutableKeyTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    public static async Task RunSqliteAsync()
    {
        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            var path = Path.Combine(Path.GetTempPath(), $"passero-mutable-key-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
                await using (var ctx = new PasseroDbContext<MutableKeyRecord>(EfRepositoryFactory.CreateOptions<MutableKeyRecord>(options)))
                    await ctx.Database.ExecuteSqlRawAsync("""
                        CREATE TABLE MUTABLE_KEY_RECORD (
                          TENANT INTEGER NOT NULL, CODE INTEGER NOT NULL, AMOUNT INTEGER NOT NULL,
                          VERSION INTEGER NOT NULL, TOTAL INTEGER GENERATED ALWAYS AS (AMOUNT*2) STORED,
                          PRIMARY KEY(TENANT,CODE))
                        """);
                IRepositoryFactory dapper = new DapperRepositoryFactory(options);
                IRepositoryFactory ef = new EfRepositoryFactory(options);
                await RunAsync(engine == OrmEngine.Dapper ? dapper : ef, engine == OrmEngine.Dapper ? ef : dapper);
                Console.WriteLine($"PASS shadow and mutable primary keys: {engine}");
            }
            finally { File.Delete(path); }
        }
    }

    public static async Task RunAsync(IRepositoryFactory factory, IRepositoryFactory other)
    {
        var repo = factory.Create<MutableKeyRecord>();
        var reader = other.Create<MutableKeyRecord>();
        await repo.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = 1, Code = 1, Amount = 10 }),
            new(ChangeKind.Insert, new() { Tenant = 1, Code = 2, Amount = 20 })]);
        var vm = new ViewModel<MutableKeyRecord>(repo);
        await vm.LoadAsync();
        var original = vm.ModelItemShadow!;
        var shadowCopy = vm.ModelItemsShadow[0];
        shadowCopy.Tenant = 99;
        Check(vm.ModelItemShadow!.Tenant == 1 && vm.ModelItemsShadow[0].Tenant == 1, "Shadow snapshots cannot be mutated externally");
        vm.MoveNext();
        Check(vm.ModelItemShadow!.Code == 2, "Shadow tracks selected row");
        vm.MoveFirst();
        vm.ModelItem!.Tenant = 3;
        vm.ModelItem.Code = 4;
        vm.ModelItem.Amount = 15;
        Check(vm.IsDirty && vm.ModelItemShadow!.Code == 1 && vm.ModelItemShadow.Tenant == 1, "Original composite key preserved");
        vm.Undo();
        Check(vm.ModelItem!.Tenant == 1 && vm.ModelItem.Code == 1 && !vm.IsDirty, "Undo restores original keys");
        vm.ModelItem.Tenant = 3;
        vm.ModelItem.Code = 4;
        vm.ModelItem.Amount = 15;
        await vm.SaveAsync();
        Check(vm.ModelItemShadow!.Tenant == 3 && vm.ModelItemShadow.Code == 4 &&
            vm.ModelItemShadow.Version == 2 && vm.ModelItemShadow.Total == 30 && !vm.IsDirty, "Shadow advances after commit with generated values");
        var rows = await reader.QueryAsync(new());
        Check(rows.Count == 2 && rows.Any(x => x.Tenant == 1 && x.Code == 2 && x.Amount == 20) &&
            rows.Any(x => x.Tenant == 3 && x.Code == 4 && x.Total == 30), "Only original composite row updated");
        var stale = EntityMap<MutableKeyRecord>.Instance.Clone(original);
        stale.Amount = 99;
        await Expect<DBConcurrencyException>(() => reader.ApplyAsync([new(ChangeKind.Update, stale, original)]));
        vm.ModelItem!.Tenant = 1;
        vm.ModelItem.Code = 2;
        await Expect<DbException>(() => vm.SaveAsync()); // EF relational key update surfaces provider error.
        Check(vm.IsDirty && !vm.IsBusy && vm.ModelItemShadow!.Tenant == 3 && vm.ModelItemShadow.Code == 4, "Duplicate key failure preserves shadow and edit");
        vm.Undo();
        var a = rows.Single(x => x.Tenant == 3);
        var b = rows.Single(x => x.Tenant == 1);
        var aEdit = EntityMap<MutableKeyRecord>.Instance.Clone(a);
        aEdit.Code = 5;
        var bEdit = EntityMap<MutableKeyRecord>.Instance.Clone(b);
        bEdit.Code = 6;
        // Reordered batch uses each explicit shadow, not the current selection or list index.
        await repo.ApplyAsync([new(ChangeKind.Update, bEdit, b), new(ChangeKind.Update, aEdit, a)]);
        var committed = await reader.QueryAsync(new());
        Check(committed.Any(x => x.Tenant == 1 && x.Code == 6 && x.Version == 2) &&
            committed.Any(x => x.Tenant == 3 && x.Code == 5 && x.Version == 3), "Reordered batch uses each original key");
        var rollback = EntityMap<MutableKeyRecord>.Instance.Clone(committed[0]);
        rollback.Code = 8;
        var conflict = EntityMap<MutableKeyRecord>.Instance.Clone(a);
        conflict.Amount = 99;
        await Expect<DBConcurrencyException>(() => repo.ApplyAsync([new(ChangeKind.Update, rollback, committed[0]),
            new(ChangeKind.Update, conflict, a)]));
        Check((await reader.QueryAsync(new())).All(x => x.Code != 8) && rollback.Version == committed[0].Version, "Rollback retains input and original database keys");
    }
}

[Table("MUTABLE_KEY_RECORD"), PrimaryKey(nameof(Tenant), nameof(Code))]
public sealed class MutableKeyRecord
{
    [Column("TENANT")] public int Tenant { get; set; }
    [Column("CODE")] public int Code { get; set; }
    [Column("AMOUNT")] public int Amount { get; set; }
    [ConcurrencyCheck, Column("VERSION")] public long Version { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.Computed), Column("TOTAL")] public int Total { get; set; }
}
