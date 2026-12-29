using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Platform.Headless;

namespace Passero.Framework.NT.Pubs;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        bool smoke = args.Contains("--smoke"), readOnly = args.Contains("--reader");
#if !F19_RDL
        if (args.Contains("--require-report")) throw new InvalidOperationException("Build with EnableRdl=true for report smoke.");
#endif
        var engine = args.Contains("--ef") ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
        if (!OperatingSystem.IsWindows()) AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
        if (smoke) Application.SetPlatform(new HeadlessPlatform(new Size(1200, 800)));
        var db = PubsDatabase.CreateAsync().GetAwaiter().GetResult();
        using var form = new PubsForm(db, engine, readOnly);
        if (!smoke)
        {
            form.Shown += async (_, _) =>
            {
                try { await form.InitializeAsync(); }
                catch (Exception ex) { Console.Error.WriteLine(ex); await form.ShutdownAsync(); form.Close(); }
            };
            Application.Run(form);
            return;
        }
        form.Show();
        var previous = SynchronizationContext.Current;
        var pump = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(pump);
        try
        {
            var task = ExerciseAsync(form);
            var timer = Stopwatch.StartNew();
            while (!task.IsCompleted && timer.Elapsed < TimeSpan.FromMinutes(3))
            {
                Application.DoEvents(); pump.Drain(); Thread.Sleep(10);
            }
            if (!task.IsCompleted) throw new TimeoutException("F19 runtime smoke timed out.");
            task.GetAwaiter().GetResult();
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); form.Close(); }
    }
    private static async Task ExerciseAsync(PubsForm form)
    {
        try { await form.InitializeAsync(); await form.RunSmokeAsync(); }
        finally { await form.ShutdownAsync(); }
    }
    private sealed class PumpContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();
        public override void Post(SendOrPostCallback callback, object? state) => _queue.Enqueue((callback, state));
        public void Drain() { while (_queue.TryDequeue(out var work)) work.Callback(work.State); }
    }
}
