using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

internal static class AnnotationTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    public static async Task RunAsync()
    {
        var map = EntityMap<AnnotatedModel>.Instance;
        Check(map.Fields.Single(f => f.Property.Name == nameof(AnnotatedModel.Code)).MaxLength == 4, "Shared max length.");
        Check(map.Fields.Single(f => f.Property.Name == nameof(AnnotatedModel.Amount)).Scale == 2, "Shared scale.");
        Check(map.Fields.Single(f => f.Property.Name == nameof(AnnotatedModel.Mandatory)).Required, "NRT required.");
        Check(!map.Fields.Single(f => f.Property.Name == nameof(AnnotatedModel.Optional)).Required, "NRT optional.");
        Check(map.Key.Name == nameof(AnnotatedModel.Id), "EF conventional key.");
        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            var path = Path.Combine(Path.GetTempPath(), $"passero-annotations-{Guid.NewGuid():N}.db");
            try
            {
                var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
                await using (var ctx = new PasseroDbContext<AnnotatedModel>(EfRepositoryFactory.CreateOptions<AnnotatedModel>(options)))
                    await ctx.Database.EnsureCreatedAsync();
                IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
                var repo = factory.Create<AnnotatedModel>();
                var vm = new ViewModel<AnnotatedModel>(repo);
                await vm.LoadAsync();
                vm.AddNew();
                var item = vm.ModelItem!;
                item.Id = 1;
                item.Code = "ABCDE";
                item.Mandatory = null!;
                item.Amount = 1000.001m;
                item.Quantity = 0;
                item.Confirmation = "bad";
                var errors = vm.ValidateCurrent();
                foreach (var member in new[] { nameof(AnnotatedModel.Code), nameof(AnnotatedModel.Mandatory), nameof(AnnotatedModel.Amount), nameof(AnnotatedModel.Quantity), nameof(AnnotatedModel.Confirmation) })
                    Check(errors.Any(e => e.MemberNames.Contains(member)), $"Missing validation for {member}.");
                try { await vm.SaveAsync(); throw new InvalidOperationException("Invalid save accepted."); }
                catch (ModelValidationException e) { Check(e.Errors.Count >= 5, "Aggregated errors."); }
                Check(vm.IsDirty && (await repo.QueryAsync(new())).Count == 0, "Invalid write rejected and edit preserved.");
                item.Code = "AB12";
                item.Mandatory = "Value";
                item.Amount = 999.9900m;
                item.Quantity = 1;
                item.Confirmation = "AB12";
                await vm.SaveAsync();
                Check((await repo.QueryAsync(new())).Single().Amount == 999.99m, "Scale boundary persisted.");
                Console.WriteLine($"PASS shared EF/DataAnnotations validation and precision: {engine}");
            }
            finally { File.Delete(path); }
        }
    }
}

[GenerateEntityMetadata]
[Table("ANNOTATED_MODEL"), Index(nameof(Code), IsUnique = true)]
public sealed class AnnotatedModel
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }
    [Required, StringLength(6, MinimumLength = 2), MaxLength(4), Unicode(false)]
    public string Code { get; set; } = "";
    public string Mandatory { get; set; } = "";
    public string? Optional { get; set; }
    [Precision(5, 2)] public decimal Amount { get; set; }
    [Range(1, 100)] public int Quantity { get; set; }
    [NotMapped, Compare(nameof(Code))] public string? Confirmation { get; set; }
}
