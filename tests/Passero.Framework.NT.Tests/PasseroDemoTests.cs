using Passero.Framework.NT;
using Passero.Framework.NT.PasseroDemo;
using Passero.Framework.NT.PasseroDemo.Fixtures;

internal static class PasseroDemoTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("F19.2.3: " + message);
    }

    private static async Task Read<T>(DemoEditors editors) where T : class, new()
    {
        var vm = editors.Create<T>();
        await vm.LoadAsync();
        Check(vm.LastOutcome == OperationOutcome.Succeeded && vm.Count > 0, typeof(T).Name + " fixture mapping");
    }

    public static async Task RunAsync()
    {
        foreach (var engine in Enum.GetValues<OrmEngine>())
        {
            await using var db = await DemoDatabase.CreateAsync();
            await using var session = db.OpenSession(engine);
            var editors = new DemoEditors(session);
            await Read<Publisher>(editors);
            await Read<Author>(editors);
            await Read<Title>(editors);
            await Read<Titleauthor>(editors);
            await Read<Roysched>(editors);
            await Read<Store>(editors);
            await Read<Salesmaster>(editors);
            await Read<Salesdetail>(editors);
            await Read<Pub_Info>(editors);
            await Read<Discount>(editors);
            await Read<Job>(editors);
            await Read<Employee>(editors);

            var lookup = editors.Lookups();
            Check((await lookup.AuthorAsync("100-10-0001")).Item?.au_fullname == "Anna Rossi", "author lookup");
            Check((await lookup.PublisherAsync("P001")).Outcome == LookupOutcome.Found, "publisher lookup");
            Check((await lookup.StoreAsync("missing")).Outcome == LookupOutcome.NotFound, "missing store");
            Check((await lookup.JobAsync(1)).Outcome == LookupOutcome.Found, "job lookup");
            Check((await lookup.TitleAsync(null)).Outcome == LookupOutcome.EmptyKey, "empty title lookup");

            using (var titles = editors.TitleAuthors())
            {
                await titles.Master.LoadAsync();
                Check(await titles.RefreshDetailAsync() == OperationOutcome.Succeeded &&
                    titles.Detail.ModelItem?.title_id == "T00001", "title-author initial scope");
                titles.Master.MoveNext();
                Check(!titles.Coordinator.IsSynchronized, "scope invalidated");
                await titles.RefreshDetailAsync();
                Check(titles.Detail.Count == 1 && titles.Detail.ModelItem?.title_id == "T00002", "title-author next scope");
                titles.Detail.AddNew();
                Check(titles.Detail.ModelItem?.title_id == "T00002", "new author link FK");
                titles.Detail.Undo();
            }

            using (var royalty = editors.TitleRoyalties())
            {
                await royalty.Master.LoadAsync();
                await royalty.RefreshDetailAsync();
                Check(royalty.Detail.ModelItem?.royalty == 10, "royalty scope");
            }

            using (var sales = editors.Sales())
            {
                var master = (SalesMasterViewModel)sales.Master;
                await master.LoadOrdersAsync("S001");
                Check(master.Count == 1, "typed store filter");
                await sales.RefreshDetailAsync();
                Check(sales.Detail.Count == 1, "initial order detail");

                master.AddNew();
                Check(master.AddNewState, "new order");
                master.ModelItem!.stor_id = "S001";
                master.ModelItem.ord_date = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
                await master.SaveAsync();
                Check(master.LastOutcome == OperationOutcome.Committed && master.ModelItem!.ord_num > 2, "generated order key");
                int key = master.ModelItem!.ord_num;
                await sales.RefreshDetailAsync();
                Check(sales.Detail.Count == 0 && sales.Coordinator.IsSynchronized, "new order scope");
                sales.Detail.AddNew();
                Check(sales.Detail.ModelItem?.ord_num == key, "propagated order key");
                var title = (await lookup.TitleAsync("T00002")).Item!;
                DemoLookups.ApplyTitle(sales.Detail, sales.Detail.ModelItem!, title);
                sales.Detail.ModelItem!.qty = 3;
                sales.Detail.NotifyEdited();
                await sales.Detail.SaveAsync();
                Check(sales.Detail.LastOutcome == OperationOutcome.Committed, "detail persisted");
                var verify = await session.CreateRepository<Salesdetail>().QueryAsync(
                    new QuerySpec(Filters: [new(nameof(Salesdetail.ord_num), key)]));
                Check(verify.Count == 1 && verify[0].title_id == "T00002" && verify[0].price == 25m && verify[0].qty == 3,
                    "lookup mapping and committed FK");
            }

            // Explicit atomic order path: both records commit or neither does.
            var atomic = await editors.CreateOrderWithLineAsync(
                new Salesmaster { stor_id = "S001", ord_date = new DateTime(2026, 4, 2), stor_ord_num = "ATOMIC" },
                new Salesdetail { title_id = "T00001", qty = 2, price = 19.50m });
            Check(atomic.Header.ord_num > 2 && atomic.Line.ord_num == atomic.Header.ord_num, "atomic generated FK");
            var orders = session.CreateRepository<Salesmaster>();
            var lines = session.CreateRepository<Salesdetail>();
            Check((await lines.QueryAsync(new QuerySpec(Filters: [new(nameof(Salesdetail.ord_num), atomic.Header.ord_num)]))).Count == 1,
                "atomic line persisted");
            bool rolledBack = false;
            try
            {
                await editors.CreateOrderWithLineAsync(
                    new Salesmaster { stor_id = "S001", ord_date = new DateTime(2026, 4, 3), stor_ord_num = "ROLLBACK" },
                    new Salesdetail { title_id = "MISSING", qty = 1, price = 1m });
            }
            catch (Exception) { rolledBack = true; }
            Check(rolledBack && (await orders.QueryAsync(new QuerySpec(Filters: [new(nameof(Salesmaster.stor_ord_num), "ROLLBACK")]))).Count == 0,
                "atomic rollback of generated header after detail FK failure");

            await using var reader = db.OpenSession(engine, readOnly: true);
            var readOnly = new DemoEditors(reader).Create<Publisher>();
            await readOnly.LoadAsync();
            Check(readOnly.Count == 2 && !readOnly.CanExecute(ViewModelCommand.AddNew), "reader scope");
            Console.WriteLine($"PASS F19.2.3 PasseroDemo ({engine})");
        }
    }
}
