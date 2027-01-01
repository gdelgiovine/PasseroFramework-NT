using System.IO.Ports;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Passero.Framework.NT.Barcode.WinFormsNT;

public sealed record SerialScanOptions(string PortName, int BaudRate = 9600,
    Parity Parity = Parity.None, int DataBits = 8, StopBits StopBits = StopBits.One,
    Handshake Handshake = Handshake.None, int IdleMilliseconds = 300,
    bool Utf8 = false, bool AssumeGs1 = false);

/// <summary>Desktop scanner, one explicit port per enumeration; caller owns cancellation.
/// Uses a dedicated worker with finite read timeouts instead of UI-thread serial callbacks.</summary>
public sealed class SerialBarcodeReader
{
    private int active;

    public static string[] GetPortNames()
    {
        EnsureDesktop();
        return SerialPort.GetPortNames();
    }

    private static void EnsureDesktop()
    {
        if (!(OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()))
            throw new PlatformNotSupportedException("Use the Web Serial provider in a browser.");
    }

    public async IAsyncEnumerable<BarcodeScan> ReadScansAsync(SerialScanOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnsureDesktop();
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.PortName) || options.BaudRate <= 0 ||
            options.IdleMilliseconds is < 0 or > 5000)
            throw new ArgumentException("Invalid serial options.",nameof(options));
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.Exchange(ref active,1) != 0)
            throw new InvalidOperationException("Reader already active.");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var channel = Channel.CreateBounded<BarcodeScan>(new BoundedChannelOptions(64)
        { SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.Wait });
        var worker = Task.Run(() => ReadWorker(options,channel.Writer,stop.Token));
        try
        {
            await foreach (var scan in channel.Reader.ReadAllAsync(cancellationToken))
                yield return scan;
        }
        finally
        {
            stop.Cancel();
            try { await worker.ConfigureAwait(false); }
            finally { Volatile.Write(ref active,0); }
        }
    }

    private static void ReadWorker(SerialScanOptions options, ChannelWriter<BarcodeScan> writer,
        CancellationToken stop)
    {
        Exception? error = null;
        try
        {
            using var port = new SerialPort(options.PortName,options.BaudRate,options.Parity,
                options.DataBits,options.StopBits)
            { Handshake = options.Handshake, ReadTimeout = 50 };
            stop.ThrowIfCancellationRequested();
            port.Open();
            var framer = new SerialFrameBuffer();
            var chunk = new byte[512];
            long last = Environment.TickCount64;
            void Emit(byte[] bytes)
            {
                stop.ThrowIfCancellationRequested();
                var scan = SerialFrameDecoder.Decode(bytes,options.Utf8,options.AssumeGs1);
                // No silent loss: a consumer that cannot keep up must restart explicitly.
                if (!writer.TryWrite(scan)) throw new IOException("Serial scan queue full.");
            }
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    int read = port.Read(chunk,0,chunk.Length);
                    if (read > 0)
                    {
                        last = Environment.TickCount64;
                        framer.Append(chunk.AsSpan(0,read),Emit,
                            () => throw new IOException("Serial frame exceeds limit."));
                    }
                }
                catch (TimeoutException)
                {
                    if (options.IdleMilliseconds > 0 && framer.HasPending &&
                        Environment.TickCount64-last >= options.IdleMilliseconds)
                        framer.Flush(Emit);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception e) { error = e; }
        finally { writer.TryComplete(error); }
    }
}
