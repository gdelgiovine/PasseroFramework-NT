using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Platform.Headless;

// The shared assertions run on the thread that owns the real WinForms-NT controls.
// Reuse the headless/message-pump pattern of F18 RuntimeSmoke; a console await alone
// cannot service a UI SynchronizationContext installed during control construction.
internal static class BindingSmokeHost
{
    private static int _ownerThread;

    internal static void AssertOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThread)
            throw new InvalidOperationException("Binding smoke continuation left the owning UI thread.");
    }

    internal static void Run(Func<Task> suite)
    {
        Application.SetPlatform(new HeadlessPlatform(new Size(1200, 800)));
        using var host = new Form();
        host.Show();
        _ownerThread = Environment.CurrentManagedThreadId;
        var previous = SynchronizationContext.Current;
        var context = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var timer = Stopwatch.StartNew();
            var task = ExerciseAsync(suite);
            while (!task.IsCompleted && timer.Elapsed < TimeSpan.FromMinutes(5))
            {
                Application.DoEvents();
                context.Drain();
                Thread.Sleep(10);
            }
            if (!task.IsCompleted)
                throw new TimeoutException("WinForms-NT binding smoke timed out; inspect the last START/cancellation marker.");
            task.GetAwaiter().GetResult();
            Console.WriteLine("PASS WinForms-NT binding smoke owner-thread message pump");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            host.Close();
        }
    }

    private static async Task ExerciseAsync(Func<Task> suite)
    {
        // Prove a genuinely asynchronous continuation can return to the owning thread.
        await Task.Yield();
        AssertOwnerThread();
        await suite();
        AssertOwnerThread();
    }

    private sealed class PumpContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback callback, object? state) =>
            _queue.Enqueue((callback, state));

        public override SynchronizationContext CreateCopy() => this;

        public void Drain()
        {
            while (_queue.TryDequeue(out var work)) work.Callback(work.State);
        }
    }
}
