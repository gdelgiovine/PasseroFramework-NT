using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO.Ports;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Passero.Framework.NT.Barcode.WinFormsNT;

public sealed record SerialScanOptions(string PortName, int BaudRate = 9600,
    Parity Parity = Parity.None, int DataBits = 8, StopBits StopBits = StopBits.One,
    Handshake Handshake = Handshake.None, int IdleMilliseconds = 300,
    bool Utf8 = false, bool AssumeGs1 = false);

/// <summary>Desktop serial scanner. One worker and one exclusive port per active session.
/// No port is opened by the designer or the constructor.</summary>
[ToolboxItem(true), DefaultProperty(nameof(PortName)), DefaultEvent(nameof(OnBarcodeScanned))]
public sealed class SerialBarcodeReader : Component
{
    private static readonly ConcurrentDictionary<string, byte> Ports = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly object gate = new();
    private readonly Func<SerialScanOptions, ISerialScanPort> createPort;
    private Session? current;
    private bool disposed;
    private Exception? lastError;

    public SerialBarcodeReader() : this(options => new DesktopSerialScanPort(options)) { }
    public SerialBarcodeReader(IContainer container) : this()
    {
        ArgumentNullException.ThrowIfNull(container);
        container.Add(this);
    }
    internal SerialBarcodeReader(Func<SerialScanOptions, ISerialScanPort> createPort)
        => this.createPort = createPort;

    [Category("Serial Port"), DefaultValue(""), TypeConverter(typeof(SerialPortNameConverter))]
    [Description("Desktop serial port. Select an available port or enter its name.")]
    public string PortName { get; set; } = "";
    [Category("Serial Port"), DefaultValue(9600)]
    public int BaudRate { get; set; } = 9600;
    [Category("Serial Port"), DefaultValue(8)]
    public int DataBits { get; set; } = 8;
    [Category("Serial Port"), DefaultValue(Parity.None)]
    public Parity Parity { get; set; } = Parity.None;
    [Category("Serial Port"), DefaultValue(StopBits.One)]
    public StopBits StopBits { get; set; } = StopBits.One;
    [Category("Serial Port"), DefaultValue(Handshake.None)]
    public Handshake Handshake { get; set; } = Handshake.None;
    [Category("Barcode Reader"), DefaultValue(300)]
    public int IdleMilliseconds { get; set; } = 300;
    [Category("Barcode Reader"), DefaultValue(false)]
    public bool Utf8 { get; set; }
    [Category("Barcode Reader"), DefaultValue(false)]
    public bool AssumeGs1 { get; set; }

    [Category("Serial Port"), ReadOnly(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsConnected { get { lock (gate) return current is { } s && Volatile.Read(ref s.Connected) != 0; } }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Exception? LastError { get { lock (gate) return lastError; } }

    [Category("Barcode Reader")] public event EventHandler<BarcodeScanEventArgs>? OnBarcodeScanned;
    [Category("Barcode Reader")] public event EventHandler? OnConnect;
    [Category("Barcode Reader")] public event EventHandler? OnDisconnect;
    [Category("Barcode Reader")] public event EventHandler? ScanError;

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

    private static string PortKey(string name)
    {
        if (OperatingSystem.IsWindows())
            return name.StartsWith(@"\\.\", StringComparison.Ordinal) ? name[4..] : name;
        string path = Path.GetFullPath(name);
        try { return File.ResolveLinkTarget(path, true)?.FullName ?? path; }
        catch (IOException) { return path; }
        catch (UnauthorizedAccessException) { return path; }
    }

    private sealed class Session(string key, CancellationToken token, bool eventMode)
    {
        public readonly string Key = key;
        public readonly CancellationTokenSource Stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        public readonly Channel<BarcodeScan> Channel = System.Threading.Channels.Channel.CreateBounded<BarcodeScan>(
            new BoundedChannelOptions(64) { SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.Wait });
        public readonly TaskCompletionSource<bool> Opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly bool EventMode = eventMode;
        public Task Worker = Task.CompletedTask;
        public int Connected;
    }

    private Session Start(SerialScanOptions options, CancellationToken token, bool eventMode)
    {
        EnsureDesktop();
        ArgumentNullException.ThrowIfNull(options);
        if (DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime)
            throw new InvalidOperationException("Serial connections are unavailable at design time.");
        if (string.IsNullOrWhiteSpace(options.PortName) || options.BaudRate <= 0 ||
            options.IdleMilliseconds is < 0 or > 5000 || options.DataBits is < 5 or > 8 ||
            !Enum.IsDefined(options.Parity) || !Enum.IsDefined(options.StopBits) ||
            options.StopBits == StopBits.None || !Enum.IsDefined(options.Handshake))
            throw new ArgumentException("Invalid serial options.", nameof(options));
        token.ThrowIfCancellationRequested();
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (current != null) throw new InvalidOperationException("Reader already active.");
            var key = PortKey(options.PortName);
            if (!Ports.TryAdd(key, 0))
                throw new InvalidOperationException("Serial port already reserved: " + options.PortName);
            try
            {
                var s = new Session(key, token, eventMode);
                current = s;
                lastError = null;
                s.Worker = Task.Run(() => ReadWorker(s, options));
                return s;
            }
            catch { Ports.TryRemove(key, out _); current = null; throw; }
        }
    }

    /// <summary>Connect with the current property values. Events run on the caller's
    /// synchronization context if available. Await completion; never block the UI thread.</summary>
    public Task Connect() => ConnectAsync();
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        Session s;
        try
        {
            s = Start(new(PortName, BaudRate, Parity, DataBits, StopBits, Handshake,
                IdleMilliseconds, Utf8, AssumeGs1), cancellationToken, true);
        }
        catch (Exception e) when (e is not OperationCanceledException and not ObjectDisposedException)
        {
            lock (gate)
            {
                if (!disposed && current == null && !DesignMode)
                {
                    lastError = e;
                    try { Notify(ScanError); } catch { }
                }
            }
            throw;
        }
        _ = PumpAsync(s);
        await s.Ready.Task;
    }

    public Task Disconnect() => DisconnectAsync();
    public Task DisconnectAsync()
    {
        lock (gate)
        {
            if (current is not { } s) return Task.CompletedTask;
            s.Stop.Cancel();
            // The async enumeration owns its own lifetime; do not wait for its consumer.
            return s.EventMode ? s.Finished.Task : s.Worker;
        }
    }

    private void Cancel(Session s)
    {
        lock (gate) { if (ReferenceEquals(current, s)) s.Stop.Cancel(); }
    }

    private void Release(Session s)
    {
        lock (gate)
        {
            if (ReferenceEquals(current, s)) current = null;
            s.Stop.Dispose();
        }
    }

    private void Notify(EventHandler? handler)
    {
        lock (gate) { if (!disposed) handler?.Invoke(this, EventArgs.Empty); }
    }

    private async Task PumpAsync(Session s)
    {
        bool announced = false;
        Exception? failure = null;
        bool canceled = false;
        var token = s.Stop.Token;
        try
        {
            if (!await s.Opened.Task)
            {
                await s.Channel.Reader.Completion;
                token.ThrowIfCancellationRequested();
                throw new IOException("Serial port did not open.");
            }
            token.ThrowIfCancellationRequested();
            lock (gate)
            {
                if (disposed) throw new OperationCanceledException(token);
                announced = true;
                OnConnect?.Invoke(this, EventArgs.Empty);
            }
            s.Ready.TrySetResult();
            await foreach (var scan in s.Channel.Reader.ReadAllAsync(token))
            {
                lock (gate)
                {
                    if (!disposed && !token.IsCancellationRequested)
                        OnBarcodeScanned?.Invoke(this, new BarcodeScanEventArgs(scan));
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { canceled = true; }
        catch (Exception e)
        {
            failure = e;
            lock (gate) lastError = e;
            try { Notify(ScanError); } catch { /* Do not strand the worker if a subscriber throws. */ }
        }
        finally
        {
            Cancel(s);
            await s.Worker;
            // Publish disconnect with the old session no longer active; subscribers may reconnect.
            lock (gate)
            {
                Release(s);
                try { if (announced) Notify(OnDisconnect); }
                catch (Exception e) { lastError = e; }
                finally
                {
                    if (failure != null) s.Ready.TrySetException(failure);
                    else if (canceled) s.Ready.TrySetCanceled(token);
                    s.Finished.TrySetResult();
                }
            }
        }
    }

    /// <summary>Existing pull-based API. Dispose the enumeration to release the instance.
    /// Unlike ConnectAsync, this API does not publish component events.</summary>
    public async IAsyncEnumerable<BarcodeScan> ReadScansAsync(SerialScanOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var s = Start(options, cancellationToken, false);
        try
        {
            await foreach (var scan in s.Channel.Reader.ReadAllAsync(s.Stop.Token))
                yield return scan;
        }
        finally
        {
            Cancel(s);
            try { await s.Worker.ConfigureAwait(false); }
            finally { Release(s); s.Finished.TrySetResult(); }
        }
    }

    private void ReadWorker(Session s, SerialScanOptions options)
    {
        Exception? error = null;
        var writer = s.Channel.Writer;
        var stop = s.Stop.Token;
        try
        {
            using var port = createPort(options);
            stop.ThrowIfCancellationRequested();
            port.Open();
            Volatile.Write(ref s.Connected, 1);
            s.Opened.TrySetResult(true);
            var framer = new SerialFrameBuffer();
            var chunk = new byte[512];
            long last = Environment.TickCount64;
            void Emit(byte[] bytes)
            {
                stop.ThrowIfCancellationRequested();
                var scan = SerialFrameDecoder.Decode(bytes, options.Utf8, options.AssumeGs1);
                if (!writer.TryWrite(scan)) throw new IOException("Serial scan queue full.");
            }
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    int read = port.Read(chunk, 0, chunk.Length);
                    if (read > 0)
                    {
                        last = Environment.TickCount64;
                        framer.Append(chunk.AsSpan(0, read), Emit,
                            () => throw new IOException("Serial frame exceeds limit."));
                    }
                }
                catch (TimeoutException)
                {
                    if (options.IdleMilliseconds > 0 && framer.HasPending &&
                        Environment.TickCount64 - last >= options.IdleMilliseconds)
                        framer.Flush(Emit);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception e) { error = e; }
        finally
        {
            Volatile.Write(ref s.Connected, 0);
            Ports.TryRemove(s.Key, out _);
            writer.TryComplete(error);
            s.Opened.TrySetResult(false);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (gate)
            {
                disposed = true;
                current?.Stop.Cancel();
            }
        }
        base.Dispose(disposing);
    }
}

/// <summary>Non-exclusive list: a developer may enter a port on a different deployment machine.</summary>
public sealed class SerialPortNameConverter : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => false;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context)
    {
        try { return new StandardValuesCollection(SerialBarcodeReader.GetPortNames().Distinct()
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or
            NotSupportedException or System.Security.SecurityException)
        { return new StandardValuesCollection(Array.Empty<string>()); }
    }
}

internal interface ISerialScanPort : IDisposable
{
    void Open();
    int Read(byte[] buffer, int offset, int count);
}

internal sealed class DesktopSerialScanPort(SerialScanOptions options) : ISerialScanPort
{
    private readonly SerialPort port = new(options.PortName, options.BaudRate, options.Parity,
        options.DataBits, options.StopBits) { Handshake = options.Handshake, ReadTimeout = 50 };
    public void Open() => port.Open();
    public int Read(byte[] buffer, int offset, int count) => port.Read(buffer, offset, count);
    public void Dispose() => port.Dispose();
}
