using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

internal static class GeneratedColumnTests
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
            var path = Path.Combine(Path.GetTempPath(), $"passero-generated-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
                await using (var ctx = new PasseroDbContext<GeneratedLine>(EfRepositoryFactory.CreateOptions<GeneratedLine>(options)))
                {
                    // The database owns computed columns and version generation. No production schema is modified.
                    await ctx.Database.ExecuteSqlRawAsync("""
                        CREATE TABLE GENERATED_LINE (
                            ID INTEGER PRIMARY KEY AUTOINCREMENT,
                            QTY INTEGER NOT NULL,
                            PRICE INTEGER NOT NULL,
                            TOTAL INTEGER GENERATED ALWAYS AS (QTY * PRICE) STORED,
                            LABEL TEXT GENERATED ALWAYS AS ('Line ' || ID) STORED,
                            TOKEN BLOB NOT NULL DEFAULT (randomblob(8))
                        )
                        """);
                    await ctx.Database.ExecuteSqlRawAsync("""
                        CREATE TRIGGER GENERATED_LINE_VERSION AFTER UPDATE OF QTY, PRICE ON GENERATED_LINE
                        BEGIN
                            UPDATE GENERATED_LINE SET TOKEN = randomblob(8) WHERE ID = NEW.ID;
                        END
                        """);
                }

                IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                IRepositoryFactory other = engine == OrmEngine.Dapper ? new EfRepositoryFactory(options) : new DapperRepositoryFactory(options);
                var repo = factory.Create<GeneratedLine>();
                var otherRepo = other.Create<GeneratedLine>();
                var vm = new ViewModel<GeneratedLine>(repo);
                await vm.LoadAsync();
                vm.AddNew();
                vm.ModelItem!.Qty = 2;
                vm.ModelItem.Price = 15;
                Check(vm.ValidateCurrent().Count == 0, "Generated required fields must not fail pre-write validation.");
                await vm.SaveAsync();
                var current = vm.ModelItem!;
                Check(current.Id > 0 && current.Total == 30 && current.Label == $"Line {current.Id}" &&
                    current.Token is { Length: 8 } && !vm.IsDirty, "Generated values refreshed after insert.");
                var firstToken = current.Token.ToArray();
                var stale = (await otherRepo.QueryAsync(new())).Single();
                var original = EntityMap<GeneratedLine>.Instance.Clone(stale);
                current.Qty = 3;
                await vm.SaveAsync();
                Check(vm.ModelItem!.Total == 45 && !vm.ModelItem.Token.SequenceEqual(firstToken), "After-trigger token refreshed after update.");
                var dbItem = (await otherRepo.QueryAsync(new())).Single();
                Check(dbItem.Total == 45 && dbItem.Token.SequenceEqual(vm.ModelItem.Token), "Committed token matches database.");
                stale.Price = 20;
                await Expect<DBConcurrencyException>(() => otherRepo.ApplyAsync([new(ChangeKind.Update, stale, original)]));
                await Expect<DBConcurrencyException>(() => otherRepo.ApplyAsync([new(ChangeKind.Delete, original, original)]));
                vm.ModelItem.Total = 99;
                await Expect<InvalidOperationException>(() => vm.SaveAsync());
                vm.Undo();
                vm.ModelItem!.Token[0] ^= 0xFF;
                await Expect<InvalidOperationException>(() => vm.SaveAsync());
                vm.Undo();
                Check(vm.ModelItem!.Token.SequenceEqual(dbItem.Token), "Undo restores independent binary snapshot.");
                var input = new GeneratedLine { Qty = 1, Price = 1 };
                await Expect<DBConcurrencyException>(() => repo.ApplyAndReturnAsync([new(ChangeKind.Insert, input),
                    new(ChangeKind.Delete, original, original)]));
                Check(input.Id == 0 && input.Token.Length == 0 && input.Label is null &&
                    (await repo.QueryAsync(new())).Count == 1, "Rollback does not leak generated values.");
                var partial = vm.CreateBatchEdit(0);
                partial.Item.Price = 16;
                Check(await vm.SaveBatchAsync([partial]) == 1 && vm.ModelItemShadow!.Total == 48 &&
                    !vm.ModelItemShadow.Token.SequenceEqual(partial.Original.Token) &&
                    partial.Item.Token.SequenceEqual(partial.Original.Token), "F06 timestamp and computed refresh");
                // A missing trigger must fail closed rather than silently accepting a stale token.
                await using (var ctx = new PasseroDbContext<GeneratedLine>(EfRepositoryFactory.CreateOptions<GeneratedLine>(options)))
                    await ctx.Database.ExecuteSqlRawAsync("DROP TRIGGER GENERATED_LINE_VERSION");
                vm.ModelItem!.Qty = 4;
                await Expect<InvalidOperationException>(() => vm.SaveAsync());
                Check((await repo.QueryAsync(new())).Single().Qty == 3 && vm.IsDirty, "Unchanged token aborts the transaction.");
                vm.Undo();
                await vm.DeleteAsync();
                Check((await repo.QueryAsync(new())).Count == 0, "Delete with current timestamp succeeds.");
                Console.WriteLine($"PASS computed values, database timestamps and transactional refresh: {engine}");
            }
            finally { File.Delete(path); }
        }
    }
}

[GenerateEntityMetadata]
[Table("GENERATED_LINE")]
public sealed class GeneratedLine
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity), Column("ID")]
    public int Id { get; set; }
    [Range(1, 100), Column("QTY")] public int Qty { get; set; }
    [Range(1, 100), Column("PRICE")] public int Price { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.Computed), Column("TOTAL")]
    public int Total { get; set; }
    [Required, DatabaseGenerated(DatabaseGeneratedOption.Computed), Column("LABEL")]
    public string? Label { get; set; }
    [Timestamp, Column("TOKEN")] public byte[] Token { get; set; } = [];
}
