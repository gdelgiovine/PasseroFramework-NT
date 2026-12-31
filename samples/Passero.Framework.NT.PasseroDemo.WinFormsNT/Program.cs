using Passero.Framework.NT.PasseroDemo.Fixtures;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Platform.Headless;

namespace Passero.Framework.NT.PasseroDemo.WinFormsNTHost;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Match the Pubs host: use the managed NT report text/PDF backend off Windows.
        if (!OperatingSystem.IsWindows()) AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
        bool smoke = args.Contains("--smoke"), reader = args.Contains("--reader");
        if (args.Contains("--ef") && args.Contains("--hybrid"))
            throw new ArgumentException("Select only one demo ORM mode.");
        var engine = args.Contains("--hybrid") ? DemoOrmMode.Hybrid
            : args.Contains("--ef") ? DemoOrmMode.EntityFrameworkCore : DemoOrmMode.Dapper;
        if (smoke) Application.SetPlatform(new HeadlessPlatform(new Size(1400, 900)));
        using var launcher = new LauncherForm(engine, reader, smoke);
        if (!smoke) { Application.Run(launcher); return; }

        launcher.Show();
        var previous = SynchronizationContext.Current;
        var pump = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(pump);
        try
        {
            var task = ExerciseAsync(engine, reader);
            var timer = Stopwatch.StartNew();
            while (!task.IsCompleted && timer.Elapsed < TimeSpan.FromMinutes(3))
            {
                Application.DoEvents(); pump.Drain(); Thread.Sleep(10);
            }
            if (!task.IsCompleted) throw new TimeoutException("PasseroDemo runtime smoke timed out.");
            task.GetAwaiter().GetResult();
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); launcher.Close(); }
    }

    private static async Task ExerciseAsync(DemoOrmMode engine, bool reader)
    {
        using (var form = await PublisherForm.OpenAsync(engine, reader, true))
        {
            bool closed = false;
            form.FormClosed += (_, _) => closed = true;
            await form.RunSmokeAsync();
            await form.RequestCloseAsync(false);
            if (!closed) throw new InvalidOperationException("Publisher editor did not close.");
            Console.WriteLine("PASS Publishers");
        }
        using (var form = await AuthorForm.OpenAsync(engine, reader, true))
        {
            bool closed = false;
            form.FormClosed += (_, _) => closed = true;
            await form.RunSmokeAsync();
            await form.RequestCloseAsync(false);
            if (!closed) throw new InvalidOperationException("Author editor did not close.");
            Console.WriteLine("PASS Authors");
        }
        using (var form = await TitleAuthorsForm.OpenAsync(engine, reader, true))
        {
            bool closed = false;
            form.FormClosed += (_, _) => closed = true;
            await form.RunSmokeAsync();
            await form.RequestCloseAsync(false);
            if (!closed) throw new InvalidOperationException("TitleAuthorsForm did not close.");
            Console.WriteLine("PASS Titles and Authors");
        }
        using (var form = await RoyaltyForm.OpenAsync(engine, reader, true))
        {
            bool closed = false;
            form.FormClosed += (_, _) => closed = true;
            await form.RunSmokeAsync();
            await form.RequestCloseAsync(false);
            if (!closed) throw new InvalidOperationException("RoyaltyForm did not close.");
            Console.WriteLine("PASS Titles and Royalties");
        }
        using (var form = await SalesForm.OpenAsync(engine, reader, true))
        {
            bool closed = false;
            form.FormClosed += (_, _) => closed = true;
            await form.RunSmokeAsync();
            await form.RequestCloseAsync(false);
            if (!closed) throw new InvalidOperationException("SalesForm did not close.");
            Console.WriteLine("PASS Sales Orders");
        }
        await using (var db = await DemoDatabase.CreateAsync())
        await using (var session = db.OpenSession(engine, reader))
        using (var form = new Generated.StoreForm())
        {
            form.Show();
            await ScaffoldStoreSmoke.ExerciseAsync(form, session, reader);
            form.Close();
            Console.WriteLine("PASS F21.4.6 generated Store editor");
        }
        Console.WriteLine($"PASS PasseroDemo WinForms-NT {engine} reader={reader}");
    }

    private sealed class PumpContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();
        public override void Post(SendOrPostCallback callback, object? state) => _queue.Enqueue((callback, state));
        public void Drain() { while (_queue.TryDequeue(out var work)) work.Callback(work.State); }
    }
}
