using System.Globalization;
using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class QbeFormTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("F11: " + message);
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"F11 expected {typeof(T).Name}");
    }

    public static async Task RunEntityAsync(IPasseroRepository<Customer> repo)
    {
        var definition = QbeQuery<Customer>.ForEntity(fixedQuery: new QuerySpec
        {
            Criteria = Criterion.Between(nameof(Customer.Id), 911, 915)
        });
        var query = definition.Build([
            new(nameof(Customer.Id), FilterOperator.In, Values: ["912", "915"]),
            new(nameof(Customer.City), FilterOperator.IsNull)
        ], FilterMatch.All);
        await using var target = new ViewModel<Customer>(repo);
        await target.LoadAsync(new QuerySpec { Criteria = Criterion.Where(nameof(Customer.Id), 911) });
        var session = new QbeSession<Customer>(definition, repo, target);
        var before = target.RowsRevision;
        Check((await session.PreviewAsync(query)).Single().Id == 912 &&
            target.RowsRevision == before && target.ModelItem!.Id == 911, "preview isolated from target");
        var nested = definition.BuildTree(new(FilterMatch.All,
            [new(nameof(Customer.Id), FilterOperator.Between, "911", "915")],
            [new(FilterMatch.Any,
                [new(nameof(Customer.Name), FilterOperator.Contains, "%_!["),
                 new(nameof(Customer.City), FilterOperator.IsNull)], [])]),
            [new(nameof(Customer.Id), true)]);
        Check((await session.PreviewAsync(nested)).Select(x => x.Id).SequenceEqual(new[] { 915, 914, 912 }),
            "nested native/compatibility builder conversion");
        var empty = definition.BuildTree(new(FilterMatch.Any, [], [new(FilterMatch.All, [], [])]));
        Check((await session.PreviewAsync(empty)).Count == 5, "empty tree retains fixed predicate");
        var lie = definition.Build([new(nameof(Customer.Name), FilterOperator.Equal, "x' OR 1=1 --")]);
        Check((await session.PreviewAsync(lie)).Count == 0, "input is a parameter");
        await Expect<QbeValidationException>(() => Task.FromResult(definition.Build([new("bad", FilterOperator.Equal, "1")])));
        await Expect<QbeValidationException>(() => Task.FromResult(definition.Build([new(nameof(Customer.Id), FilterOperator.Equal, "not an integer")])));
        await Expect<QbeValidationException>(() => Task.FromResult(definition.Build([new(nameof(Customer.Id), FilterOperator.Contains, "9")])));
        Check((await session.ApplyAsync(nested)) == OperationOutcome.Succeeded && target.Count == 3 &&
            target.ModelItem!.Id == 915 && target.RowsRevision != before, "explicit apply");
        target.ModelItem!.Name = "dirty";
        await Expect<InvalidOperationException>(() => session.ApplyAsync(query));
        Check(target.IsDirty && target.ModelItem.Name == "dirty", "dirty target not overwritten");
        target.Undo();
        var blocked = new QbeSession<Customer>(definition, repo, target, canApply: () => false);
        await Expect<InvalidOperationException>(() => blocked.ApplyAsync(query));
        target.TransitionRequested += (_, e) => { if (e.Transition == ViewModelTransition.Load) e.Veto(); };
        Check(await session.ApplyAsync(query) == OperationOutcome.Vetoed && target.Count == 3, "veto preserved");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Expect<OperationCanceledException>(() => session.PreviewAsync(query, cts.Token));
        Check(!session.IsBusy, "cancellation releases busy state");
        Console.WriteLine("PASS F11 QBE entity grid/tree, typed filters, preview and guarded apply");
    }

    public static async Task RunProjectionAsync(ISqlQueryRepository<QbeProjection> repo, SqlQuerySpec source,
        DatabaseProvider provider)
    {
        var definition = QbeQuery<QbeProjection>.ForProjection([
            QbeField<QbeProjection>.Create(nameof(QbeProjection.Id), x => x.Id),
            QbeField<QbeProjection>.Create(nameof(QbeProjection.Name), x => x.Name)
        ]);
        var query = definition.BuildTree(new(FilterMatch.All,
            [new(nameof(QbeProjection.Name), FilterOperator.Contains, "%_![")], []),
            [new(nameof(QbeProjection.Id))], culture: CultureInfo.InvariantCulture);
        var composed = definition.Compose(source, query, provider);
        Check(composed.Parameters.Count > source.Parameters.Count &&
            source.Parameters.All(p => composed.Parameters.Any(q => q.Name == p.Name && Equals(q.Value, p.Value))),
            "base parameter preservation");
        var session = new QbeSession<QbeProjection>(definition, repo, source, provider);
        Check((await session.PreviewAsync(query)).Single().Id == 915, "QBE projection preview");
        await Expect<InvalidOperationException>(() => session.ApplyAsync(query));
        Console.WriteLine("PASS F11 QBE SELECT composition with typed rule tree");
    }
}
