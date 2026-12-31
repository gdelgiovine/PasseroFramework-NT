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
        TestRadDateAndCode();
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
        // A shared legacy-compatible JSON preset must retain the full tree, not
        // just the subset supported by the native WinForms control.
        var preset = new QbeGroupInput(FilterMatch.All,
            [new(nameof(Customer.Id), FilterOperator.Between, "911", "915")],
            [new(FilterMatch.Any,
                [new(nameof(Customer.Id), FilterOperator.In, Values: ["912", "914"]),
                 new(nameof(Customer.Name), FilterOperator.EndsWith, "%_![")], [])]);
        var json = QbeRuleSetJson.Serialize(preset);
        var restored = QbeRuleSetJson.Deserialize(json);
        Check(json == QbeRuleSetJson.Serialize(restored), "shared JSON lossless round trip");
        var expectedPresetRows = await session.PreviewAsync(definition.BuildTree(preset, [new(nameof(Customer.Id))]));
        var restoredRows = await session.PreviewAsync(definition.BuildTree(restored, [new(nameof(Customer.Id))]));
        Check(expectedPresetRows.Select(x => x.Id).SequenceEqual(restoredRows.Select(x => x.Id)), "preset preserves execution");
        var legacy = QbeRuleSetJson.Deserialize("""
            {"condition":"and","rules":[{"field":"Id","type":"number","operator":"in","value":"912,915"}]}
            """);
        Check(legacy.Rules.Single().Values!.SequenceEqual(new[] { "912", "915" }), "Dev IN preset import");
        var escaped = new QbeGroupInput(FilterMatch.All,
            [new(nameof(Customer.Name), FilterOperator.In, Values: ["a,b", "x\ny", "", "é"])], []);
        Check(QbeRuleSetJson.Deserialize(QbeRuleSetJson.Serialize(escaped)).Rules[0].Values!
            .SequenceEqual(escaped.Rules[0].Values!), "IN values retain commas, newline and empty strings");
        await Expect<FormatException>(() => Task.FromResult(QbeRuleSetJson.Deserialize(
            """{"condition":"and","rules":[{"field":"Id","operator":"notbetween","value":1,"value2":2}]}""")));
        await Expect<QbeValidationException>(() => Task.FromResult(definition.BuildTree(QbeRuleSetJson.Deserialize(
            """{"condition":"and","rules":[{"field":"Unknown","operator":"equal","value":"1"}]}"""))));
        var lookup = QbeField<Customer>.Create(nameof(Customer.Id), x => x.Id,
            lookupItems: [new("911", "Customer 911"), new("912", "Customer 912")]);
        Check(lookup.LookupItems[0].Caption == "Customer 911" && lookup.LookupItems[0].Value == "911",
            "lookup label is separate from invariant value");
        await Expect<FormatException>(() => Task.FromResult(QbeField<Customer>.Create(nameof(Customer.Id), x => x.Id,
            lookupItems: [new("invalid", "Invalid")])));
        var oversized = new QbeGroupInput(FilterMatch.All,
            Enumerable.Repeat(new QbeInput(nameof(Customer.Id), FilterOperator.Equal, "911"), 100).ToArray(), []);
        await Expect<FormatException>(() => Task.FromResult(QbeRuleSetJson.Serialize(oversized)));
        foreach (var op in Enum.GetValues<FilterOperator>())
        {
            var rule = op switch
            {
                FilterOperator.IsNull or FilterOperator.IsNotNull => new QbeInput(nameof(Customer.City), op),
                FilterOperator.In => new QbeInput(nameof(Customer.Id), op, Values: ["911", "912"]),
                FilterOperator.Between => new QbeInput(nameof(Customer.Id), op, "911", "915"),
                _ => new QbeInput(nameof(Customer.Name), op, "literal")
            };
            var portable = new QbeGroupInput(FilterMatch.All, [rule], []);
            Check(QbeRuleSetJson.Deserialize(QbeRuleSetJson.Serialize(portable)).Rules[0].Operator == op,
                "operator JSON parity: " + op);
        }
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
        await RunResultModesAsync(repo);
        target.TransitionRequested += (_, e) => { if (e.Transition == ViewModelTransition.Load) e.Veto(); };
        Check(await session.ApplyAsync(query) == OperationOutcome.Vetoed && target.Count == 3, "veto preserved");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Expect<OperationCanceledException>(() => session.PreviewAsync(query, cts.Token));
        Check(!session.IsBusy, "cancellation releases busy state");
        Console.WriteLine("PASS F11 QBE entity grid/tree, typed filters, preview and guarded apply");
    }

    private static void TestRadDateAndCode()
    {
        var date = new DateOnly(2026, 12, 27); // Sunday: CW is the preceding Monday.
        var calls = 0;
        var definition = QbeQuery<RadQueryRow>.ForProjection([
            QbeField<RadQueryRow>.Create(nameof(RadQueryRow.Day), r => r.Day),
            QbeField<RadQueryRow>.Create(nameof(RadQueryRow.Stamp), r => r.Stamp),
            QbeField<RadQueryRow>.CreateCode(nameof(RadQueryRow.Code), r => r.Code),
            QbeField<RadQueryRow>.Create(nameof(RadQueryRow.Amount), r => r.Amount)
        ], new QuerySpec { Criteria = Criterion.Where(nameof(RadQueryRow.Code), "FIXED") });
        definition.WorkDateProvider = () => { calls++; return date; };
        var culture = CultureInfo.GetCultureInfo("it-IT");
        var query = definition.Build([
            new(nameof(RadQueryRow.Day), FilterOperator.Between, "CW", "T"),
            new(nameof(RadQueryRow.Stamp), FilterOperator.Equal, "CM"),
            new(nameof(RadQueryRow.Code), FilterOperator.Equal, "ab-01"),
            new(nameof(RadQueryRow.Amount), FilterOperator.Equal, "12,50")
        ], FilterMatch.Any, culture: culture);
        var root = (CriterionGroup)query.Criteria!;
        var user = (CriterionGroup)root.Children[1];
        object? Value(int i) => ((FilterCriterion)user.Children[i]).Filter.Value;
        Check(calls == 1 && root.Match == FilterMatch.All && user.Match == FilterMatch.Any,
            "relative date build snapshots work date once and retains fixed AND scope");
        Check(((IEnumerable<object>)Value(0)!).SequenceEqual(new object[] { new DateOnly(2026,12,21), date }),
            "Sunday week boundary and typed range");
        Check(Equals(Value(1), new DateTime(2026, 12, 1)) && Equals(Value(2), "AB-01") && Equals(Value(3), 12.50m),
            "typed month, uppercase code and culture");
        var nested = new QbeGroupInput(FilterMatch.All,
            [new(nameof(RadQueryRow.Day), FilterOperator.Equal, "CY")], []);
        var tree = (CriterionGroup)definition.BuildTree(QbeRuleSetJson.Deserialize(QbeRuleSetJson.Serialize(nested))).Criteria!;
        Check(Equals(((FilterCriterion)((CriterionGroup)tree.Children[1]).Children[0]).Filter.Value, new DateOnly(2026, 1, 1)),
            "relative preset remains symbolic and resolves in query tree");
        definition.WorkDateProvider = null;
        try { definition.Build([new(nameof(RadQueryRow.Day), FilterOperator.Equal, "CY")], culture: culture); }
        catch (QbeValidationException) { return; }
        throw new InvalidOperationException("Relative date tokens must be opt-in.");
    }

    private sealed class RadQueryRow
    {
        public RadQueryRow() { }
        public DateOnly Day { get; set; }
        public DateTime Stamp { get; set; }
        public string Code { get; set; } = "";
        public decimal Amount { get; set; }
    }

    private static async Task RunResultModesAsync(IPasseroRepository<Customer> repo)
    {
        var definition = QbeQuery<Customer>.ForEntity(fixedQuery: new QuerySpec
        { Criteria = Criterion.Between(nameof(Customer.Id), 911, 915) });
        await using var target = new ViewModel<Customer>(repo);
        var session = new QbeSession<Customer>(definition, repo, target);
        var query = definition.Build([]);
        var preview = await session.PreviewAsync(query);
        var mapping = new QbeTargetMapping<Customer, Customer>(
            QbePropertyMapping<Customer, Customer>.Create(x => x.Id, x => x.Id),
            QbePropertyMapping<Customer, Customer>.Create(x => x.City, x => x.City));
        var destination = QbeResultTarget<Customer>.ForQuery(target, mapping,
            new QuerySpec { Criteria = Criterion.Between(nameof(Customer.Id), 912, 915) });
        int callbacks = 0;
        async Task Observe(QbeResult<Customer> result, CancellationToken token)
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            callbacks++;
        }
        var single = await session.CompleteResultAsync(QbeResultMode.SingleRowItem, preview, [2], callback: Observe);
        var multiple = await session.CompleteResultAsync(QbeResultMode.MultipleRowsItems, preview, [4, 1], callback: Observe);
        var all = await session.CompleteResultAsync(QbeResultMode.AllRowsItems, preview, callback: Observe);
        Check(single.Value!.Rows.Single().Id == 913 && multiple.Value!.Rows.Select(r => r.Id).SequenceEqual([912, 915]) &&
            all.Value!.Rows.Count == 5 && callbacks == 3 && target.Count == 0, "item result modes are read-only and ordered");
        var bad = await session.CompleteResultAsync(QbeResultMode.SingleRowItem, preview, [0, 1], callback: Observe);
        Check(bad.Failed && !bad.HasValue && callbacks == 3, "invalid count must not invoke observer");
        var selected = await session.CompleteResultAsync(QbeResultMode.MultipleRowsSQLQuery, preview, [0, 1, 4], target: destination);
        Check(selected.Success && selected.Value!.TargetApplied && selected.Value.Query is not null &&
            target.ModelItems.Select(x => x.Id).SequenceEqual([912, 915]), "mapped SQL AND/OR and fixed scope");
        selected = await session.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, preview, [4], target: destination);
        Check(selected.Success && target.ModelItem!.Id == 915, "single mapped SQL");
        selected = await session.CompleteResultAsync(QbeResultMode.AllRowsSQLQuery, preview, target: destination);
        Check(selected.Success && target.Count == 4, "all mapped preview rows");
        selected = await session.CompleteResultAsync(QbeResultMode.AllRowsSQLQuery, query: query);
        Check(selected.Success && target.Count == 5, "all SQL current query");
        var edit = new QbeTargetMapping<Customer, Customer>(
            QbePropertyMapping<Customer, Customer>.Create(x => x.Name, x => x.Name));
        var bound = QbeResultTarget<Customer>.ForEdit(target, target.ModelItem!, edit);
        var result = await session.CompleteResultAsync(QbeResultMode.BoundControls, preview, [4], target: bound);
        Check(result.Success && target.IsDirty && target.ModelItem!.Name == preview[4].Name &&
            (await repo.QueryAsync(new QuerySpec { Criteria = Criterion.Where(nameof(Customer.Id), 911) })).Single().Name == "Alpha",
            "bound edit stages without saving");
        result = await session.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, preview, [4], target: destination);
        Check(result.Failed && target.IsDirty, "dirty destination is preserved");
        target.Undo();
        int controlValue = 0;
        result = await session.CompleteResultAsync(QbeResultMode.BoundControls, preview, [1],
            target: QbeResultTarget<Customer>.ForControls(r => controlValue = r.Id));
        Check(result.Success && controlValue == 912, "explicit control callback");
        var next = await session.PreviewAsync(query);
        Check((await session.CompleteResultAsync(QbeResultMode.AllRowsItems, preview)).Failed, "stale preview");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Check((await session.CompleteResultAsync(QbeResultMode.AllRowsItems, next, ct: cancel.Token)).IsCanceled &&
            !session.IsBusy, "cancellation releases result operation");
        result = await session.CompleteResultAsync(QbeResultMode.AllRowsItems, next,
            callback: (_, _) => Task.FromException(new InvalidOperationException("observer")));
        Check(result.Warning && result.HasValue && result.Value!.CallbackError is not null, "observer failure preserves completion");
        target.TransitionRequested += (_, e) => { if (e.Transition == ViewModelTransition.Load) e.Veto(); };
        result = await session.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, next, [0], target: destination, callback: Observe);
        Check(result.Outcome == OperationOutcome.Vetoed && callbacks == 3 && !result.HasValue, "veto prevents callback");
        var noRows = await session.PreviewAsync(definition.Build([new(nameof(Customer.Id), FilterOperator.Equal, "0")]));
        Check((await session.CompleteResultAsync(QbeResultMode.AllRowsItems, noRows)).Value!.Rows.Count == 0 &&
            (await session.CompleteResultAsync(QbeResultMode.AllRowsSQLQuery, noRows, target: destination)).Failed,
            "empty rows cannot produce unfiltered reload");
        Console.WriteLine("PASS F21.3.5 seven QBE modes, typed mapping, guarded target, asynchronous observer and cancellation");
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
