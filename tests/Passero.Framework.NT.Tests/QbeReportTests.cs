using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class QbeReportTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("F12: " + message);
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"F12 expected {typeof(T).Name}");
    }

    private sealed class Renderer : IQbeReportRenderer
    {
        public IReadOnlyList<QbeReportFormat> Formats => [QbeReportFormat.Pdf, QbeReportFormat.Excel];
        public int Calls;
        public bool Fail;
        public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            if (Fail) throw new InvalidOperationException("Renderer failure");
            // Transport probe: deliberately not a real PDF or Excel renderer.
            return Task.FromResult(new byte[] { 1, 2, 3 });
        }
    }

    public static async Task RunAsync(IPasseroRepository<Customer> repository)
    {
        var definition = QbeQuery<Customer>.ForEntity(fixedQuery: new QuerySpec
        {
            Criteria = Criterion.Between(nameof(Customer.Id), 911, 915)
        });
        var primary = new QbeSession<Customer>(definition, repository);
        var secondary = new QbeSession<Customer>(definition, repository);
        var secondaryQuery = definition.Build([new(nameof(Customer.Id), FilterOperator.Equal, "915")]);
        var renderer = new Renderer();
        var report = new QbeReport<Customer>("Sales", "Test report", "test.rdl", "Main", primary, renderer,
            [QbeReportDataSet.Create("Other", secondary, secondaryQuery)]);
        using var cts = new CancellationTokenSource();
        int before = 0, after = 0;
        bool veto = false;
        report.ReportRenderRequest += (_, e) => { before++; e.Cancel = veto; };
        report.ReportAfterRender += (_, e) => { after++; Check(e.Success == (e.Error is null), "after event"); };
        var query = definition.Build([new(nameof(Customer.Id), FilterOperator.Between, "911", "914")],
            sorts: [new(nameof(Customer.Name)), new(nameof(Customer.Id), true)]);
        var result = await report.RenderAsync(query, QbeReportFormat.Pdf);
        Check(result.Bytes.Length == 3 && result.Request.Template == "test.rdl" &&
            ((IReadOnlyList<Customer>)result.Request.DataSets["Main"].Rows).Select(c => c.Id)
                .SequenceEqual(new[] { 912, 911, 913, 914 }) &&
            ((IReadOnlyList<Customer>)result.Request.DataSets["Other"].Rows).Single().Id == 915,
            "primary filter, multi-column sort, independent secondary");
        var export = await report.RenderAsync(query, QbeReportFormat.Excel);
        Check(export.Request.Format == QbeReportFormat.Excel && before == 2 && after == 2, "export and lifecycle");
        veto = true;
        await Expect<OperationCanceledException>(() => report.RenderAsync(query, QbeReportFormat.Pdf));
        Check(renderer.Calls == 2 && !report.IsBusy, "veto prevents render and releases state");
        veto = false;
        renderer.Fail = true;
        await Expect<InvalidOperationException>(() => report.RenderAsync(query, QbeReportFormat.Pdf));
        Check(!report.IsBusy, "render failure releases state");
        cts.Cancel();
        await Expect<OperationCanceledException>(() => report.RenderAsync(query, QbeReportFormat.Pdf, cts.Token));
        Check(!report.IsBusy && before == 4 && after == 5, "cancellation and event counts");
        renderer.Fail = false;
        int nativeCalls = 0;
        var native = await report.PresentNativeAsync(query, QbeReportFormat.Pdf, (request, token) =>
        {
            token.ThrowIfCancellationRequested();
            nativeCalls++;
            Check(request.DataSets["Main"].Count == 4 && request.DataSets["Other"].Count == 1, "native snapshot");
            return Task.CompletedTask;
        });
        Check(native.Name == "Sales" && nativeCalls == 1 && renderer.Calls == 3 && before == 5 && after == 6,
            "native viewer does not render an intermediate PDF");
        await Expect<ArgumentException>(() => Task.FromResult(new QbeReport<Customer>("X", "", "x", "Main", primary, renderer,
            [QbeReportDataSet.Create("main", secondary, secondaryQuery)])));
        Console.WriteLine("PASS F12 report datasets, sorts, renderer dispatch, veto/failure/cancellation");
    }

    public static async Task RunProjectionAsync(ISqlQueryRepository<QbeProjection> repository, SqlQuerySpec source, DatabaseProvider provider)
    {
        var definition = QbeQuery<QbeProjection>.ForProjection([
            QbeField<QbeProjection>.Create(nameof(QbeProjection.Id), x => x.Id),
            QbeField<QbeProjection>.Create(nameof(QbeProjection.Name), x => x.Name)]);
        var session = new QbeSession<QbeProjection>(definition, repository, source, provider);
        var report = new QbeReport<QbeProjection>("Projection", "", "test.frx", "Main", session, new Renderer());
        var result = await report.RenderAsync(definition.Build([new(nameof(QbeProjection.Name), FilterOperator.Contains, "%_![")],
            sorts: [new(nameof(QbeProjection.Id))]), QbeReportFormat.Pdf);
        Check(((IReadOnlyList<QbeProjection>)result.Request.DataSets["Main"].Rows).Single().Id == 915, "custom SELECT report");
        Console.WriteLine("PASS F12 parameterized projection report");
    }
}
