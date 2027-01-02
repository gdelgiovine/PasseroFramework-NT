using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;
using Microsoft.EntityFrameworkCore;

var engine = args.Contains("--ef") ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
var path = Path.Combine(Path.GetTempPath(), $"passero-demo-{Guid.NewGuid():N}.db");
try
{
    var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
    await using (var context = new PasseroDbContext<Customer>(EfRepositoryFactory.CreateOptions<Customer>(options)))
        await context.Database.EnsureCreatedAsync();

    IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
    var vm = new ViewModel<Customer>(factory.Create<Customer>());
    (await vm.LoadWithResultAsync()).ThrowIfFailed();
    vm.AddNew();
    vm.ModelItem!.Id = 1;
    vm.ModelItem.Name = "Sample customer";
    vm.ModelItem.City = "Teramo";
    var saved = await vm.SaveWithResultAsync();
    saved.ThrowIfFailed();
    if (!saved.IsCommitted) throw new InvalidOperationException(saved.ResultMessage);
    if (saved.Warning) Console.WriteLine(saved.ResultMessage);
    (await vm.LoadWithResultAsync(new QuerySpec(Filters: [new(nameof(Customer.City), "Teramo")]))).ThrowIfFailed();
    Console.WriteLine($"{engine}: {vm.ModelItem?.Name} ({vm.Count} rows)");
}
finally { File.Delete(path); }
