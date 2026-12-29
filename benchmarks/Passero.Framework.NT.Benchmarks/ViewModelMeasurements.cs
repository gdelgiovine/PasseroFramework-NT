using System.Diagnostics;
using System.Globalization;
using Passero.Framework.NT;

// Deterministic work/notification counters plus same-run micro-measurements.
// This deliberately uses an in-memory repository that completes synchronously;
// it measures presentation-side Core work, not provider/server or UI latency.
internal static class ViewModelMeasurements
{
    internal static void Run()
    {
        Console.WriteLine("F20CSV,rows,operation,iterations,ns_per_op,bytes_per_op,property_notifications,commands_notifications,row_deltas");
        foreach (var size in new[] { 100, 1000, 10000 })
        {
            var vm = new ViewModel<BenchModel>(new MemoryRepo(size), EntityRuntime<BenchModel>.GetGenerated());
            int properties = 0, commands = 0, deltas = 0;
            vm.PropertyChanged += (_, _) => properties++;
            vm.CommandsChanged += (_, _) => commands++;
            vm.RowsChanged += (_, _) => deltas++;
            void Run(Task task) => task.GetAwaiter().GetResult();
            Run(vm.LoadAsync());
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            int revision = 0;

            void Measure(string name, Action operation, int iterations = 100)
            {
                for (int i = 0; i < 5; i++) operation();
                properties = commands = deltas = 0;
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < iterations; i++) operation();
                double ns = Stopwatch.GetElapsedTime(start).TotalNanoseconds / iterations;
                double alloc = (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)iterations;
                Console.WriteLine(FormattableString.Invariant($"F20CSV,{size},{name},{iterations},{ns:F0},{alloc:F0},{properties/(double)iterations:F1},{commands/(double)iterations:F1},{deltas/(double)iterations:F1}"));
            }

            var offset = size / 2;
            Measure("FullSnapshots", () => { GC.KeepAlive(vm.ModelItems); GC.KeepAlive(vm.ModelItemsShadow); }, 30);
            Measure("LegacyWindow10", () => GC.KeepAlive(vm.ModelItems.Skip(offset).Take(10).ToArray()), 30);
            Measure("Window10", () => GC.KeepAlive(vm.GetModelItems(offset, 10)), 30);
            Measure("Load", () => Run(vm.LoadAsync()), 30);
            Measure("Move", () => vm.MoveAt((vm.Position + 1) % size));
            Measure("AddNewUndo", () => { vm.AddNew(); vm.Undo(); });
            Measure("Save", () => { vm.ModelItem!.Name = (++revision).ToString(CultureInfo.InvariantCulture); Run(vm.SaveAsync()); });
            Measure("Batch10", () =>
            {
                var edits = Enumerable.Range(0, 10).Select(vm.CreateBatchEdit).ToArray();
                foreach (var e in edits) e.Item.Count++;
                Run(vm.SaveBatchAsync(edits));
            });
            Measure("CanceledReload", () =>
            {
                try { Run(vm.ReloadAsync(canceled.Token)); }
                catch (OperationCanceledException) { }
            });
            vm.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        Console.WriteLine("PASS F20 measurement harness");
        RunBindingMeasurements();
    }

    // Same-runtime comparison of the previous binding snapshot paths and their
    // replacements. Includes 100k loaded rows, without rendering a UI grid.
    private static void RunBindingMeasurements()
    {
        Console.WriteLine("F201CSV,rows,operation,iterations,ns_per_op,bytes_per_op");
        foreach (int size in new[] { 100, 1000, 10000, 100000 })
        {
            var vm = new ViewModel<BenchModel>(new MemoryRepo(size), EntityRuntime<BenchModel>.GetGenerated());
            vm.LoadAsync().GetAwaiter().GetResult();
            int position = size / 2;
            void Measure(string name, Action operation, int iterations)
            {
                for (int i = 0; i < 3; i++) operation();
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < iterations; i++) operation();
                double ns = Stopwatch.GetElapsedTime(start).TotalNanoseconds / iterations;
                double alloc = (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)iterations;
                Console.WriteLine(FormattableString.Invariant($"F201CSV,{size},{name},{iterations},{ns:F0},{alloc:F0}"));
            }
            Measure("SingleLegacy", () => GC.KeepAlive(vm.GetModelItems(position, 1)[0]), 1000);
            Measure("SingleDirect", () => GC.KeepAlive(vm.GetModelItem(position)), 1000);
            int resets = size >= 100000 ? 5 : 20;
            Measure("ResetLegacy", () => GC.KeepAlive(vm.GetModelItems(0, vm.Count).ToList()), resets);
            Measure("ResetDirect", () =>
            {
                var snapshots = new List<BenchModel>(vm.Count);
                for (int i = 0; i < vm.Count; i++) snapshots.Add(vm.GetModelItem(i));
                GC.KeepAlive(snapshots);
            }, resets);
            vm.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        Console.WriteLine("PASS F20.1 binding snapshot measurement harness");
    }

    private sealed class MemoryRepo(int size) : IPartialUpdateRepository<BenchModel>
    {
        private readonly BenchModel[] _rows = Enumerable.Range(1, size).Select(i => new BenchModel
        { Id = i, Name = "row", Count = 2, Amount = 2.5m, Bytes = new byte[32] }).ToArray();
        public Task<IReadOnlyList<BenchModel>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<BenchModel>>(_rows); }
        public Task ApplyAsync(IReadOnlyList<Change<BenchModel>> changes, CancellationToken cancellationToken = default) =>
            ApplyAndReturnAsync(changes, cancellationToken);
        public Task<IReadOnlyList<BenchModel>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<BenchModel>> changes, CancellationToken cancellationToken = default) =>
            ApplyAndReturnAsync(changes, cancellationToken);
        public Task<IReadOnlyList<BenchModel>> ApplyAndReturnAsync(IReadOnlyList<Change<BenchModel>> changes, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<BenchModel>>(changes.Select(c => c.Item).ToArray());
        }
    }
}
