using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

internal static class AdvancedTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static async Task Expect<TException>(Func<Task> action) where TException : Exception
    {
        try { await action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}");
    }

    public static async Task RunAsync()
    {
        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            var path = Path.Combine(Path.GetTempPath(), $"passero-advanced-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
                await using (var ctx = new PasseroDbContext<VersionedRecord>(EfRepositoryFactory.CreateOptions<VersionedRecord>(options)))
                    await ctx.Database.EnsureCreatedAsync();
                IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                IRepositoryFactory other = engine == OrmEngine.Dapper ? new EfRepositoryFactory(options) : new DapperRepositoryFactory(options);
                var repo = factory.Create<VersionedRecord>();
                var vm = new ViewModel<VersionedRecord>(repo);
                await vm.LoadAsync();
                vm.AddNew();
                vm.ModelItem!.Name = "First";
                await vm.SaveAsync();
                int key = vm.ModelItem!.Id;
                Check(key > 0 && vm.ModelItem.Version == 1 && !vm.IsDirty, "Identity and initial version propagated to VM.");
                var otherRepo = other.Create<VersionedRecord>();
                var stale = (await otherRepo.QueryAsync(new())).Single();
                var staleOriginal = EntityMap<VersionedRecord>.Instance.Clone(stale);
                vm.ModelItem.Name = "Winner";
                await vm.SaveAsync();
                Check(vm.ModelItem!.Version == 2, "Version incremented.");
                vm.ModelItem.Id = key + 100;
                await Expect<InvalidOperationException>(() => vm.SaveAsync());
                vm.Undo();
                Check(vm.ModelItem!.Id == key, "Generated identity remains immutable.");
                stale.Name = "Loser";
                await Expect<DBConcurrencyException>(() => otherRepo.ApplyAsync([new(ChangeKind.Update, stale, staleOriginal)]));
                await Expect<DBConcurrencyException>(() => otherRepo.ApplyAsync([new(ChangeKind.Delete, staleOriginal, staleOriginal)]));
                Check((await otherRepo.QueryAsync(new())).Single().Name == "Winner", "Stale edits rejected across ORMs.");
                vm.ModelItem.Version = 99;
                await Expect<InvalidOperationException>(() => vm.SaveAsync());
                vm.Undo();
                Check(vm.ModelItem!.Version == 2 && !vm.IsDirty, "Managed version mutation refused.");
                vm.AddNew();
                vm.ModelItem!.Name = "Second";
                await vm.SaveAsync();
                var query = new QuerySpec(Filters: [new(nameof(VersionedRecord.Id), key, FilterOperator.GreaterThan),
                    new(nameof(VersionedRecord.Name), "Winner")], Sorts: [new(nameof(VersionedRecord.Id), true)], Match: FilterMatch.Any);
                var rows = await otherRepo.QueryAsync(query);
                Check(rows.Count == 2 && rows[0].Id > rows[1].Id, "OR, comparison and descending sorting.");
                var input = new VersionedRecord { Name = "Rolled back" };
                await Expect<DBConcurrencyException>(() => repo.ApplyAsync([new(ChangeKind.Insert, input),
                    new(ChangeKind.Delete, staleOriginal, staleOriginal)]));
                Check(input.Id == 0 && input.Version == 0 && (await repo.QueryAsync(new())).Count == 2,
                    "No generated values leak on rollback.");
                await vm.DeleteAsync();
                Check((await repo.QueryAsync(new())).Count == 1, "Versioned delete.");
                Console.WriteLine($"PASS generated identity and cross-engine optimistic concurrency: {engine}");
            }
            finally { File.Delete(path); }

            var compositePath = Path.Combine(Path.GetTempPath(), $"passero-composite-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={compositePath};Pooling=False");
                await using (var ctx = new PasseroDbContext<CompositeRecord>(EfRepositoryFactory.CreateOptions<CompositeRecord>(options)))
                    await ctx.Database.EnsureCreatedAsync();
                IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                var repo = factory.Create<CompositeRecord>();
                await repo.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = 1, Code = 1, Label = "A" }),
                    new(ChangeKind.Insert, new() { Tenant = 2, Code = 1, Label = "B" }),
                    new(ChangeKind.Insert, new() { Tenant = 1, Code = 2, Label = null })]);
                var first = (await repo.QueryAsync(new())).First();
                var original = EntityMap<CompositeRecord>.Instance.Clone(first);
                first.Label = "Updated";
                await repo.ApplyAsync([new(ChangeKind.Update, first, original)]);
                var filtered = await repo.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Label), "Updated", FilterOperator.NotEqual)]));
                Check(filtered.Count == 2 && filtered.Any(x => x.Label is null), "Nullable not-equal includes null.");
                var updated = EntityMap<CompositeRecord>.Instance.Clone(first);
                first.Tenant = 3;
                await repo.ApplyAsync([new(ChangeKind.Update, first, updated)]);
                Check((await repo.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Tenant), 3)]))).Single().Label == "Updated", "Composite key component updated.");
                await repo.ApplyAsync([new(ChangeKind.Delete, first)]);
                Check((await repo.QueryAsync(new())).Count == 2, "Delete scoped to both key columns.");
                Console.WriteLine($"PASS composite keys and query semantics: {engine}");
            }
            finally { File.Delete(compositePath); }
        }
    }
}

[GenerateEntityMetadata]
[Table("VERSIONED_RECORD")]
public sealed class VersionedRecord
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity), Column("ID")]
    public int Id { get; set; }
    [ConcurrencyCheck, Column("VERSION")]
    public long Version { get; set; }
    [Required, MaxLength(120), Column("NAME")]
    public string Name { get; set; } = "";
}

[GenerateEntityMetadata]
[Table("COMPOSITE_RECORD"), PrimaryKey(nameof(Tenant), nameof(Code))]
public sealed class CompositeRecord
{
    [Column("TENANT", Order = 0)] public int Tenant { get; set; }
    [Column("CODE", Order = 1)] public int Code { get; set; }
    [MaxLength(120), Column("LABEL")] public string? Label { get; set; }
}
