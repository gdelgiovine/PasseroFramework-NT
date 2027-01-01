using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO.Ports;
using Passero.Framework.NT.Barcode;
using Passero.Framework.NT.Barcode.WinFormsNT;

internal static class SerialRadTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static async Task Throws<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    public static async Task RunAsync()
    {
        using var container = new Container();
        using var component = new SerialBarcodeReader(container);
        Check(container.Components[0] == component && !component.IsConnected, "container registration");
        var props = TypeDescriptor.GetProperties(component);
        Check(props[nameof(component.PortName)]!.Converter.GetStandardValuesSupported() &&
            !props[nameof(component.PortName)]!.Converter.GetStandardValuesExclusive(), "port dropdown");
        Check(TypeDescriptor.GetDefaultProperty(component)?.Name == nameof(component.PortName) &&
            TypeDescriptor.GetDefaultEvent(component)?.Name == nameof(component.OnBarcodeScanned), "designer defaults");
        Check(props[nameof(component.IsConnected)]!.IsReadOnly &&
            props[nameof(component.IsConnected)]!.SerializationVisibility == DesignerSerializationVisibility.Hidden,
            "runtime state not serialized");
        Check(component.PortName == "" && component.BaudRate == 9600 && component.DataBits == 8 &&
            component.Parity == Parity.None && component.StopBits == StopBits.One &&
            component.Handshake == Handshake.None && component.IdleMilliseconds == 300, "RAD defaults");

        string port = OperatingSystem.IsWindows() ? "COM999" : "/dev/passero-fake-999";
        string anotherPort = OperatingSystem.IsWindows() ? "COM998" : "/dev/passero-fake-998";
        using var design = new SerialBarcodeReader(_ => throw new Exception("Designer opened a device"));
        design.Site = new DesignSite(design);
        design.PortName = port;
        await Throws<InvalidOperationException>(() => design.ConnectAsync());
        var firstPort = new FakePort();
        SerialScanOptions? captured = null;
        using var first = new SerialBarcodeReader(o => { captured = o; return firstPort; })
        {
            PortName = port, BaudRate = 19200, DataBits = 7, Parity = Parity.Even,
            StopBits = StopBits.Two, Handshake = Handshake.XOnXOff, IdleMilliseconds = 0,
            Utf8 = true, AssumeGs1 = true
        };
        var events = new ConcurrentQueue<string>();
        var scanned = new TaskCompletionSource<BarcodeScan>(TaskCreationOptions.RunContinuationsAsynchronously);
        first.OnConnect += (_, _) => events.Enqueue("connect");
        first.OnBarcodeScanned += (_, e) => { events.Enqueue("scan"); scanned.TrySetResult(e.Scan); };
        first.OnDisconnect += (_, _) => events.Enqueue("disconnect");
        await first.Connect();
        Check(first.IsConnected && captured == new SerialScanOptions(port, 19200, Parity.Even,
            7, StopBits.Two, Handshake.XOnXOff, 0, true, true), "configuration snapshot");
        var result = await scanned.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(result.Value == "(10)LOT" && result.GetAiValue("10") == "LOT", "scan delivered");

        int secondOpens = 0;
        var secondPort = new FakePort();
        using var second = new SerialBarcodeReader(_ => { secondOpens++; return secondPort; })
        { PortName = OperatingSystem.IsWindows() ? port.ToLowerInvariant() : port };
        int contentionErrors = 0;
        second.ScanError += (_, _) => contentionErrors++;
        await Throws<InvalidOperationException>(() => second.ConnectAsync());
        Check(secondOpens == 0 && contentionErrors == 1 && second.LastError is InvalidOperationException,
            "exclusive port before opening");
        await Throws<InvalidOperationException>(() => first.ConnectAsync());

        var otherPort = new FakePort();
        using var other = new SerialBarcodeReader(_ => otherPort) { PortName = anotherPort };
        await other.ConnectAsync();
        Check(other.IsConnected && first.IsConnected, "distinct ports concurrent");
        await first.Disconnect();
        Check(!first.IsConnected && firstPort.Closed && events.SequenceEqual(new[]{"connect","scan","disconnect"}),
            "event order and release");
        await second.ConnectAsync();
        Check(second.IsConnected && secondOpens == 1, "released port reusable");
        await second.DisconnectAsync();
        await other.DisconnectAsync();

        var failingPort = new FakePort { FailOpen = true };
        int errors = 0, connects = 0;
        using var failing = new SerialBarcodeReader(_ => failingPort) { PortName = port };
        failing.ScanError += (_, _) => Interlocked.Increment(ref errors);
        failing.OnConnect += (_, _) => Interlocked.Increment(ref connects);
        await Throws<IOException>(() => failing.ConnectAsync());
        Check(failingPort.Closed && errors == 1 && connects == 0 && failing.LastError is IOException &&
            !failing.IsConnected, "failed open releases lease");

        var directPort = new FakePort();
        using var direct = new SerialBarcodeReader(_ => directPort) { PortName = port };
        direct.OnBarcodeScanned += (_, _) => throw new Exception("Pull API must not publish events.");
        await foreach (var scan in direct.ReadScansAsync(new(port)))
        {
            Check(scan.Value == "(10)LOT", "pull API preserved");
            await Throws<InvalidOperationException>(() => failing.ConnectAsync());
            break;
        }
        Check(directPort.Closed && !direct.IsConnected, "enumeration releases port");

        var readFailurePort = new FakePort();
        using var readFailure = new SerialBarcodeReader(_ => readFailurePort) { PortName = port };
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        readFailure.OnDisconnect += (_, _) => failed.TrySetResult();
        await readFailure.ConnectAsync();
        readFailurePort.FailRead = true;
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(readFailurePort.Closed && readFailure.LastError is IOException && !readFailure.IsConnected,
            "read failure releases");

        using var cts = new CancellationTokenSource();
        var cancelPort = new FakePort();
        using var cancel = new SerialBarcodeReader(_ => cancelPort) { PortName = port };
        await cancel.ConnectAsync(cts.Token);
        cts.Cancel();
        await cancel.DisconnectAsync();
        Check(cancelPort.Closed, "cancellation releases");

        var disposePort = new FakePort();
        using var disposing = new SerialBarcodeReader(_ => disposePort) { PortName = port };
        await disposing.ConnectAsync();
        disposing.Dispose();
        await disposing.DisconnectAsync();
        Check(disposePort.Closed, "dispose releases");
        await Throws<ObjectDisposedException>(() => disposing.ConnectAsync());
    }

    private sealed class DesignSite(IComponent component) : ISite
    {
        public IComponent Component => component;
        public IContainer? Container => null;
        public bool DesignMode => true;
        public string? Name { get; set; }
        public object? GetService(Type serviceType) => null;
    }

    private sealed class FakePort : ISerialScanPort
    {
        private bool sent;
        public bool FailOpen { get; init; }
        public volatile bool FailRead;
        public bool Closed { get; private set; }

        public void Open() { if (FailOpen) throw new IOException("fake failure"); }
        public int Read(byte[] buffer, int offset, int count)
        {
            if (FailRead) throw new IOException("fake read failure");
            if (!sent)
            {
                sent = true;
                var bytes = System.Text.Encoding.ASCII.GetBytes("(10)LOT\r");
                Array.Copy(bytes, 0, buffer, offset, bytes.Length);
                return bytes.Length;
            }
            Thread.Sleep(5);
            throw new TimeoutException();
        }
        public void Dispose() => Closed = true;
    }
}
