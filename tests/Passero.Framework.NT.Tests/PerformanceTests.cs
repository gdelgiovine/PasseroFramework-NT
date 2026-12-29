using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Data;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;

internal static class PerformanceTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("F20: " + message);
    }
    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new Exception($"F20 expected {typeof(T).Name}");
    }

    internal static async Task RunAsync()
    {
        var runtime = new CountingRuntime(EntityRuntime<PerfRow>.Resolve());
        foreach (var size in new[] { 100, 1000, 10000 })
        {
            var repo = new MemoryRepo(size);
            await using var vm = new ViewModel<PerfRow>(repo, runtime);
            var events = new List<RowsChangedEventArgs>();
            var commands = 0;
            vm.RowsChanged += (_, e) => events.Add(e);
            vm.CommandsChanged += (_, _) => commands++;
            runtime.Clones = 0;
            await vm.LoadAsync();
            Check(runtime.Clones == size + 1, "one committed clone per row plus one editable clone");
            Check(events.Count == 1 && events[0].Kind == RowsChangeKind.Reset && events[0].Count == size && vm.RowsRevision == 1, "reset");
            runtime.Clones = 0;
            var window = vm.GetModelItems(size - 10, 10);
            Check(runtime.Clones == 10 && window[0].Id == size - 9, "window does not clone full collection");
            window[0].Name = "modified outside";
            window[0].Bytes[0] = 77;
            var shadow = vm.GetModelItemsShadow(size - 10, 1).Single();
            Check(shadow.Name == "row" && shadow.Bytes[0] == 1, "window and binary copy isolation");
            runtime.Clones = 0;
            _ = vm.ModelItems;
            Check(runtime.Clones == size, "legacy full snapshot remains detached");
            await Expect<ArgumentOutOfRangeException>(() => Task.FromResult(vm.GetModelItems(size - 1, 2)));
            Check(vm.GetModelItems(size, 0).Count == 0, "empty end window");
            runtime.Clones = 0;
            var single = vm.GetModelItem(0);
            Check(runtime.Clones == 1 && single.Id == 1, "single detached row clone");
            single.Bytes[0] = 81;
            var currentShadow = vm.ModelItemShadow!;
            currentShadow.Bytes[0] = 83;
            Check(vm.GetModelItem(0).Bytes[0] == 1 && vm.ModelItemShadow!.Bytes[0] == 1 && !vm.IsDirty, "single and shadow snapshots isolated");
            await Expect<ArgumentOutOfRangeException>(() => Task.FromResult(vm.GetModelItem(-1)));
            await Expect<ArgumentOutOfRangeException>(() => Task.FromResult(vm.GetModelItem(size)));

            var oldCurrent = vm.ModelItem;
            runtime.FailAtClone = runtime.Clones + 2;
            await Expect<InvalidOperationException>(() => vm.ReloadAsync());
            runtime.FailAtClone = -1;
            Check(ReferenceEquals(oldCurrent, vm.ModelItem) && vm.Count == size && vm.RowsRevision == 1 && events.Count == 1, "clone failure preserves published collection");
            using (var midLoad = new CancellationTokenSource())
            {
                runtime.OnClone = midLoad.Cancel;
                await Expect<OperationCanceledException>(() => vm.ReloadAsync(midLoad.Token));
                Check(ReferenceEquals(oldCurrent, vm.ModelItem) && vm.Count == size && vm.RowsRevision == 1 && events.Count == 1, "cancellation during clone preserves published collection");
            }

            runtime.Clones = 0;
            vm.MoveNext();
            Check(runtime.Clones == 1, "movement clones only editable buffer");
            vm.ModelItem!.Bytes[0] = 91;
            Check(vm.IsDirty && vm.GetModelItem(1).Bytes[0] == 1 && vm.ModelItemShadow!.Bytes[0] == 1, "current binary edit isolated from committed shadow");
            vm.Undo();
            Check(!vm.IsDirty && vm.ModelItem!.Bytes[0] == 1, "undo restores independently cloned committed row");
            vm.AddNew();
            vm.Undo();
            Check(events.Count == 1 && vm.RowsRevision == 1, "movement and unsaved buffers are not committed deltas");
            vm.ModelItem!.Name = "edited";
            commands = 0;
            vm.NotifyEdited();
            Check(commands == 1, "one command notification per explicit edit");
            runtime.Clones = 0;
            await vm.SaveAsync();
            Check(runtime.Clones == 4 && !vm.IsDirty, "save clones submission, original, committed row and editable buffer only");
            Check(events.Count == 2 && events[^1].Kind == RowsChangeKind.Replace && events[^1].Positions.SequenceEqual([1]), "replace delta");
            var a = vm.CreateBatchEdit(0);
            var b = vm.CreateBatchEdit(size - 1);
            a.Item.Name = "batch a"; b.Item.Name = "batch b";
            runtime.Clones = 0;
            Check(await vm.SaveBatchAsync([b, a]) == 2 && runtime.Clones <= 8, "batch clones only changed rows, not total collection");
            Check(events.Count == 3 && events[^1].Kind == RowsChangeKind.Replace && events[^1].Positions.SequenceEqual([size - 1, 0]), "one batch delta");
            vm.AddNew(); vm.ModelItem!.Id = size + 1; vm.ModelItem.Name = "new";
            await vm.SaveAsync();
            Check(events.Count == 4 && events[^1].Kind == RowsChangeKind.Insert && events[^1].Positions.SequenceEqual([size]), "insert delta");
            await vm.DeleteAsync();
            Check(events.Count == 5 && events[^1].Kind == RowsChangeKind.Remove && events[^1].Positions.SequenceEqual([size]), "remove delta");
            var revision = vm.RowsRevision;
            repo.FailWrite = true;
            vm.ModelItem!.Name = "failure";
            await Expect<InvalidOperationException>(() => vm.SaveAsync());
            Check(vm.RowsRevision == revision, "write failure publishes no committed delta");
            vm.Undo();
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            await Expect<OperationCanceledException>(() => vm.LoadAsync(ct: canceled.Token));
            Check(vm.RowsRevision == revision && vm.LastOutcome == OperationOutcome.Canceled, "cancel has no delta");
            repo.FailWrite = false;
            vm.RowsChanged += (_, _) => throw new InvalidOperationException("observer failed");
            vm.ModelItem!.Name = "commit";
            await vm.SaveAsync();
            Check(vm.LastOutcome == OperationOutcome.Committed && vm.LastObserverError is not null && vm.RowsRevision == revision + 1, "delta observer isolated");
        }
        Console.WriteLine("PASS F20 bounded cloning, deltas, notification coalescing, cancellation and observer isolation");
        Console.WriteLine("PASS F20.1 single-row/shadow isolation, exact clone counts and atomic reload staging");
    }

    private sealed class CountingRuntime(IEntityRuntime<PerfRow> inner) : IEntityRuntime<PerfRow>
    {
        public int Clones;
        public int FailAtClone = -1;
        public Action? OnClone;
        public string Table => inner.Table;
        public string? Schema => inner.Schema;
        public IReadOnlyList<IEntityMember<PerfRow>> Members => inner.Members;
        public IReadOnlyList<IEntityMember<PerfRow>> KeyMembers => inner.KeyMembers;
        public IEntityMember<PerfRow> Member(string name) => inner.Member(name);
        public PerfRow Clone(PerfRow row)
        {
            if (++Clones == FailAtClone) throw new InvalidOperationException("synthetic clone failure");
            var callback = OnClone; OnClone = null; callback?.Invoke();
            return inner.Clone(row);
        }
        public bool Equal(PerfRow a, PerfRow b) => inner.Equal(a,b);
        public IReadOnlyList<string> ChangedMembers(PerfRow a, PerfRow b) => inner.ChangedMembers(a,b);
        public IReadOnlyList<ValidationResult> ValidateModel(PerfRow model) => inner.ValidateModel(model);
    }
    private sealed class MemoryRepo(int size) : IPartialUpdateRepository<PerfRow>
    {
        private readonly PerfRow[] _rows = Enumerable.Range(1, size).Select(i => new PerfRow { Id = i, Name = "row", Bytes = [1] }).ToArray();
        public bool FailWrite;
        public Task<IReadOnlyList<PerfRow>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<PerfRow>>(_rows); }
        public Task ApplyAsync(IReadOnlyList<Change<PerfRow>> changes, CancellationToken cancellationToken = default) =>
            ApplyAndReturnAsync(changes, cancellationToken);
        public Task<IReadOnlyList<PerfRow>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<PerfRow>> changes, CancellationToken cancellationToken = default) =>
            ApplyAndReturnAsync(changes, cancellationToken);
        public Task<IReadOnlyList<PerfRow>> ApplyAndReturnAsync(IReadOnlyList<Change<PerfRow>> changes, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (FailWrite) throw new InvalidOperationException("write failed");
            return Task.FromResult<IReadOnlyList<PerfRow>>(changes.Select(c => c.Item).ToArray());
        }
    }

    private sealed record Captured(string Name, ActivityTraceId Trace, Dictionary<string, object?> Tags);
    internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine)
    {
        var activities = new ConcurrentQueue<Captured>();
        var metrics = new ConcurrentQueue<(string Name, long Value, string Tags)>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PasseroTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => activities.Enqueue(new(activity.OperationName, activity.TraceId, activity.TagObjects.ToDictionary(x => x.Key, x => x.Value)))
        };
        ActivitySource.AddActivityListener(listener);
        using var meter = new MeterListener();
        meter.InstrumentPublished = (instrument, l) => { if (instrument.Meter.Name == PasseroTelemetry.MeterName) l.EnableMeasurementEvents(instrument); };
        meter.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) => metrics.Enqueue((instrument.Name, measurement, string.Join(";", tags.ToArray().Select(t => $"{t.Key}={t.Value}")))));
        meter.SetMeasurementEventCallback<double>((instrument, measurement, tags, _) => metrics.Enqueue((instrument.Name, (long)measurement, "")));
        meter.Start();

        IUnitOfWorkFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
        var repo = factory.Create<Customer>();
        await using var vm = new ViewModel<Customer>(repo);
        const int id = 200001;
        const string sentinel = "F20_PRIVATE_VALUE";
        var query = new QuerySpec(Filters: [new(nameof(Customer.Id), id)]);
        await vm.LoadAsync(query);
        vm.AddNew(); vm.ModelItem!.Id = id; vm.ModelItem.Name = sentinel;
        await vm.SaveAsync();
        var ownActivity = activities.Last(a => a.Name == "passero.viewmodel.Save");
        var write = activities.Last(a => a.Name == "passero.persistence.write");
        Check(ownActivity.Trace == write.Trace && write.Tags.ContainsKey("passero.persistence.id"), "VM/write trace correlation");
        Check(write.Tags["passero.outcome"]?.ToString() == "Committed" && Convert.ToInt64(write.Tags["passero.rows"]) == 1, "committed count");
        Check(activities.Any(a => a.Name == "passero.repository.query"), "direct repository query instrumented");
        await Expect<DBConcurrencyException>(() => repo.ApplyAsync([new(ChangeKind.Delete, new Customer { Id = id + 99 })]));
        Check(activities.Last(a => a.Name == "passero.persistence.write").Tags["passero.outcome"]?.ToString() == "RolledBack", "failed write outcome");
        using (var ct = new CancellationTokenSource())
        {
            ct.Cancel();
            await Expect<OperationCanceledException>(() => vm.ReloadAsync(ct.Token));
        }
        Check(activities.Last(a => a.Name == "passero.viewmodel.Reload").Tags["passero.outcome"]?.ToString() == "Canceled", "canceled VM trace");
        await using (var uow = factory.CreateUnitOfWork())
        {
            var committed = uow.Enqueue<Customer>([new(ChangeKind.Insert, new() { Id = id + 1, Name = sentinel })]);
            await uow.CommitAsync();
            Check(committed.IsCommitted && Convert.ToInt64(activities.Last(a => a.Name == "passero.persistence.unit-of-work").Tags["passero.rows"]) == 1, "UoW count and commit");
        }
        var dialect = new SqlDialect(options.Provider);
        var sql = new SqlQuerySpec($"SELECT {dialect.Quote("ID")} AS {dialect.Quote("Id")}, {dialect.Quote("DISPLAY_NAME")} AS {dialect.Quote("Name")}, {dialect.Quote("CITY")} AS {dialect.Quote("City")} FROM {dialect.Quote("PASSERO_CUSTOMERS")} WHERE {dialect.Quote("ID")} = {dialect.Parameter("key")}", [new("key", id, DbType.Int32)]);
        Check((await ((ISqlQueryRepository<Customer>)repo).QuerySqlAsync(sql)).Count == 1 && activities.Any(a => a.Name == "passero.repository.sql-query"), "SQL projection instrumented");
        Check(activities.All(a => a.Tags.Values.All(v => !v!.ToString()!.Contains(sentinel))) && metrics.All(m => !m.Tags.Contains(sentinel)), "no entity payload in telemetry");
        Check(metrics.Any(m => m.Name == "passero.operations") && metrics.Any(m => m.Name == "passero.operation.duration") &&
            metrics.Any(m => m.Name == "passero.operation.rows" && m.Value == 1), "metrics emitted");

        // Deliberately broken listeners must not turn a committed operation into failure.
        using (var faulty = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PasseroTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _ => throw new InvalidOperationException("sink")
        })
        using (var faultyMeter = new MeterListener())
        {
            ActivitySource.AddActivityListener(faulty);
            faultyMeter.InstrumentPublished = (instrument, l) => { if (instrument.Meter.Name == PasseroTelemetry.MeterName) l.EnableMeasurementEvents(instrument); };
            faultyMeter.SetMeasurementEventCallback<long>((_, _, _, _) => throw new InvalidOperationException("sink"));
            faultyMeter.SetMeasurementEventCallback<double>((_, _, _, _) => throw new InvalidOperationException("sink"));
            faultyMeter.Start();
            vm.ModelItem!.Name = "updated";
            await vm.SaveAsync();
            Check(vm.LastOutcome == OperationOutcome.Committed && (await repo.QueryAsync(query)).Single().Name == "updated", "throwing telemetry sink cannot change persistence");
        }
        using (var faultyStart = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PasseroTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => throw new InvalidOperationException("sampler")
        })
        {
            ActivitySource.AddActivityListener(faultyStart);
            using var parent = new Activity("host-parent").Start();
            await vm.DeleteAsync();
            Check(ReferenceEquals(Activity.Current, parent) && vm.LastOutcome == OperationOutcome.Committed, "throwing sampler preserves parent and commit");
        }
        await repo.ApplyAsync([new(ChangeKind.Delete, new Customer { Id = id + 1 })]);
        Console.WriteLine($"PASS F20 provider observability, trace correlation, redaction and failing sinks: {options.Provider}/{engine}");
    }
}

[GenerateEntityMetadata]
public sealed class PerfRow
{
    [Key] public int Id { get; set; }
    public string Name { get; set; } = "";
    public byte[] Bytes { get; set; } = [];
}
