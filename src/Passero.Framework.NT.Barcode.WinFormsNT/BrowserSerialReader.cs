using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Passero.Framework.NT.Barcode.WinFormsNT;

/// <summary>Browser Web Serial adapter. Initialize before the user gesture; selection must
/// be called during a real client gesture. Browser host serves the two shared JS assets.</summary>
[SupportedOSPlatform("browser")]
public sealed partial class BrowserSerialReader : IAsyncDisposable
{
    private const string Module = "passero.serial";
    private int id;
    private readonly bool utf8;
    private readonly bool assumeGs1;

    private BrowserSerialReader(int id,bool utf8,bool assumeGs1)
    { this.id = id; this.utf8 = utf8; this.assumeGs1 = assumeGs1; }

    public static async Task<BrowserSerialReader> CreateAsync(string moduleUrl, int baudRate = 9600,
        int idleMilliseconds = 300, int vendorId = 0, int productId = 0, bool utf8 = false,
        bool assumeGs1 = false, CancellationToken cancellationToken = default)
    {
        if (baudRate <= 0 || idleMilliseconds is < 0 or > 5000 ||
            vendorId is < 0 or > 65535 || productId is < 0 or > 65535 ||
            (productId != 0 && vendorId == 0)) throw new ArgumentOutOfRangeException(nameof(baudRate));
        await JSHost.ImportAsync(Module,moduleUrl,cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new(Create(baudRate,idleMilliseconds,vendorId,productId),utf8,assumeGs1);
    }

    public Task<bool> ConnectAsync() => Connect(ActiveId);
    public Task<bool> ReconnectAsync() => Reconnect(ActiveId);
    private int ActiveId => id != 0 ? id : throw new ObjectDisposedException(nameof(BrowserSerialReader));

    /// <summary>Call periodically from the UI context; connection/error events are explicit.</summary>
    public BrowserSerialEvent? Poll()
    {
        string message = PollCore(ActiveId);
        if (message.Length == 0) return null;
        int split = message.IndexOf(':');
        var kind = message[..split];
        var payload = message[(split+1)..];
        if (kind == "scan") return new(kind,SerialFrameDecoder.DecodeBase64(payload,utf8,assumeGs1),null);
        return new(kind,null,payload);
    }

    public async ValueTask DisposeAsync()
    {
        int old = id;
        id = 0;
        if (old != 0) await Close(old);
    }

    [JSImport("create",Module)] private static partial int Create(int baudRate,int idleMs,int vendorId,int productId);
    [JSImport("connect",Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.Boolean>>] private static partial Task<bool> Connect(int id);
    [JSImport("reconnect",Module)]
    [return: JSMarshalAs<JSType.Promise<JSType.Boolean>>] private static partial Task<bool> Reconnect(int id);
    [JSImport("poll",Module)] private static partial string PollCore(int id);
    [JSImport("close",Module)]
    private static partial Task Close(int id);
}
public sealed record BrowserSerialEvent(string Kind, BarcodeScan? Scan, string? Message);
