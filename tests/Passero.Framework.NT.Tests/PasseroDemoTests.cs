using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.PasseroDemo;
using Passero.Framework.NT.PasseroDemo.Fixtures;

internal static class PasseroDemoTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("PasseroDemo: " + message);
    }

    private static async Task CrudAsync<T>(ViewModel<T> vm, Action<T> fill, Func<T, bool> matches,
        Action<T> update, Func<T, bool> updated) where T : class, new()
    {
        await vm.LoadAsync();
        int count = vm.Count;
        vm.AddNew(); fill(vm.ModelItem!);
        await vm.SaveAsync();
        Check(vm.LastOutcome == OperationOutcome.Committed, typeof(T).Name + " insert");
        await vm.LoadAsync();
        int index = vm.ModelItems.ToList().FindIndex(row => matches(row));
        Check(vm.Count == count + 1 && index >= 0, typeof(T).Name + " persisted insert");
        vm.MoveAt(index); update(vm.ModelItem!);
        await vm.SaveAsync();
        Check(vm.LastOutcome == OperationOutcome.Committed, typeof(T).Name + " update");
        await vm.LoadAsync();
        index = vm.ModelItems.ToList().FindIndex(row => matches(row) && updated(row));
        Check(index >= 0, typeof(T).Name + " persisted update");
        vm.MoveAt(index); await vm.DeleteAsync();
        Check(vm.LastOutcome == OperationOutcome.Committed, typeof(T).Name + " delete");
        await vm.LoadAsync();
        Check(vm.Count == count && !vm.ModelItems.Any(matches), typeof(T).Name + " persisted delete");
    }

    private static async Task Read<T>(DemoEditors editors) where T : class, new()
    {
        var vm = editors.Create<T>();
        await vm.LoadAsync();
        Check(vm.LastOutcome == OperationOutcome.Succeeded && vm.Count > 0, typeof(T).Name + " fixture mapping");
    }

    public static async Task RunAsync()
    {
        foreach (var engine in Enum.GetValues<DemoOrmMode>())
        {
            await using var db = await DemoDatabase.CreateAsync();
            await ExerciseAsync(db.Options, engine);
        }
    }

    public static Task RunLiveAsync(string providerName, string engineName)
    {
        if (Environment.GetEnvironmentVariable("PASSERO_DEMO_LIVE_DISPOSABLE") != "1" ||
            !Enum.TryParse<DatabaseProvider>(providerName, out var provider) ||
            provider == DatabaseProvider.Sqlite || !Enum.IsDefined(provider) ||
            !Enum.TryParse<DemoOrmMode>(engineName, out var engine) || !Enum.IsDefined(engine))
            throw new InvalidOperationException("A fresh disposable PasseroDemo database and valid provider/ORM are required.");
        var connection = Environment.GetEnvironmentVariable("PASSERO_DEMO_LIVE_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Missing demo connection.");
        return ExerciseAsync(new DatabaseOptions(provider, connection, 60), engine);
    }

    private static async Task ExerciseAsync(DatabaseOptions options, DemoOrmMode engine)
    {
            await using var session = DemoDatabase.OpenSession(options, engine);
            if (engine == DemoOrmMode.Hybrid)
                Check(session.CreateRepository<Publisher>() is DapperRepository<Publisher> &&
                    session.CreateRepository<Author>() is EfRepository<Author> &&
                    session.CreateRepository<Title>() is EfRepository<Title> &&
                    session.CreateRepository<Titleauthor>() is DapperRepository<Titleauthor> &&
                    session.CreateRepository<Salesmaster>() is DapperRepository<Salesmaster> &&
                    session.CreateRepository<Salesdetail>() is EfRepository<Salesdetail>, "actual hybrid model routing");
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

            await CrudAsync(editors.Create<Publisher>(), p => { p.pub_id = "F196"; p.pub_name = "F196 publisher"; },
                p => p.pub_id == "F196", p => p.city = "Rome", p => p.city == "Rome");
            await CrudAsync(editors.Create<Author>(), a => { a.au_id = "999-99-0196"; a.au_fname = "Demo"; a.au_lname = "Author"; a.phone = "555-0196"; },
                a => a.au_id == "999-99-0196", a => a.contract = true, a => a.contract);
            var query = QbeQuery<Title>.ForEntity(fixedQuery: new QuerySpec(Filters: [new(nameof(Title.pub_id), "P001")]));
            var qbe = new QbeSession<Title>(query, session.CreateRepository<Title>());
            var scoped = await qbe.PreviewAsync(query.Build([new QbeInput(nameof(Title.price), FilterOperator.GreaterOrEqual, "19", null)], culture: System.Globalization.CultureInfo.InvariantCulture));
            Check(scoped.Count == 1 && scoped[0].title_id == "T00001", "QBE typed criterion AND publisher scope");
            Check(qbe.SelectRows(scoped, [0], QbeSelectionMode.Single).Single().title_id == "T00001", "QBE selection");
            var report = DemoReports.Create(session.CreateRepository<Title>(), new QuerySpec(Filters: [new(nameof(Title.pub_id), "P001")]));
            var output = await report.RenderAsync(report.Session.Definition.Build([]), DemoReports.Html);
            var html = System.Text.Encoding.UTF8.GetString(output.Bytes);
            Check(output.Request.DataSets["Items"].Count == 1 && html.Contains("Database systems") && !html.Contains("Software design"), "scoped report");

            using (var lookupSession = new LookupSession<Title>(session.CreateRepository<Title>()))
            {
                var found = await lookupSession.FindAsync([new(nameof(Title.title_id), "T00001"), new(nameof(Title.pub_id), "P001")]);
                Check(found.Success && found.Value?.Item?.title_id == "T00001", "F21.4.3 composite lookup");
                var selected = await lookupSession.SelectAsync(_ => Task.FromResult<Title?>(new() { title_id = "T00001" }),
                    row => [new(nameof(Title.title_id), row.title_id)]);
                Check(selected.Value?.Item?.title == found.Value?.Item?.title && selected.Value?.Item is not null, "F21.4.3 picker revalidation");
            }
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
                sales.Detail.ModelItem!.qty = 4;
                await sales.Detail.SaveAsync();
                Check(sales.Detail.LastOutcome == OperationOutcome.Committed, "detail update");
                await sales.Detail.DeleteAsync();
                Check(sales.Detail.LastOutcome == OperationOutcome.Committed && sales.Detail.Count == 0, "detail delete");
                await master.DeleteAsync();
                Check(master.LastOutcome == OperationOutcome.Committed, "master delete");
            }

            // Explicit atomic order path: both records commit or neither does.
            var atomic = await editors.CreateOrderWithLineAsync(
                new Salesmaster { stor_id = "S001", ord_date = new DateTime(2026, 4, 2, 0, 0, 0, DateTimeKind.Utc), stor_ord_num = "ATOMIC" },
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
                    new Salesmaster { stor_id = "S001", ord_date = new DateTime(2026, 4, 3, 0, 0, 0, DateTimeKind.Utc), stor_ord_num = "ROLLBACK" },
                    new Salesdetail { title_id = "MISSING", qty = 1, price = 1m });
            }
            catch (Exception) { rolledBack = true; }
            Check(rolledBack && (await orders.QueryAsync(new QuerySpec(Filters: [new(nameof(Salesmaster.stor_ord_num), "ROLLBACK")]))).Count == 0,
                "atomic rollback of generated header after detail FK failure");

            await using var reader = DemoDatabase.OpenSession(options, engine, readOnly: true);
            var readOnly = new DemoEditors(reader).Create<Publisher>();
            await readOnly.LoadAsync();
            Check(readOnly.Count == 2 && !readOnly.CanExecute(ViewModelCommand.AddNew), "reader scope");
            Console.WriteLine($"PASS F19.2.6 PasseroDemo {options.Provider}/{engine}");
    }
}
