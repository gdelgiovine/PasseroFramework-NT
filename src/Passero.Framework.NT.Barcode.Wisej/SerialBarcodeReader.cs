using System.ComponentModel;
using System.Globalization;
using Wisej.Core;
using Wisej.Web;

namespace Passero.Framework.NT.Barcode.Wisej;

/// <summary>DEV-style browser-local serial scanner. Click the button to select or release a port.
/// Client connection state and scan data are advisory and never grant data privileges.</summary>
[ToolboxItem(true)]
public sealed class SerialBarcodeReader : Button
{
    public SerialBarcodeReader() => Text = "Scanner";

    [DefaultValue(9600)] public int BaudRate { get; set; } = 9600;
    [DefaultValue(300)] public int IdleMilliseconds { get; set; } = 300;
    [DefaultValue(0)] public int UsbVendorId { get; set; }
    [DefaultValue(0)] public int UsbProductId { get; set; }
    [DefaultValue(false)] public bool Utf8 { get; set; }
    [DefaultValue(false)] public bool AssumeGs1 { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsConnected { get; private set; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DeviceId { get; private set; } = "";

    public event EventHandler<BarcodeScanEventArgs>? OnBarcodeScanned;
    public event EventHandler? OnConnect;
    public event EventHandler? OnDisconnect;
    public event EventHandler? ScanError;

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (DesignMode) return;
        if (BaudRate <= 0 || IdleMilliseconds is < 0 or > 5000 ||
            UsbVendorId is < 0 or > 65535 || UsbProductId is < 0 or > 65535 ||
            (UsbProductId != 0 && UsbVendorId == 0))
            throw new InvalidOperationException("Invalid serial scanner settings.");
        string options = string.Format(CultureInfo.InvariantCulture,
            "{{baudRate:{0},idleMs:{1},vendorId:{2},productId:{3}}}",
            BaudRate, IdleMilliseconds, UsbVendorId, UsbProductId);
        InitScript = Load("Passero.Serial.Core.js") + "\n" +
            Load("Passero.Serial.Wisej.js").Replace("__PASSERO_OPTIONS__",options,StringComparison.Ordinal);
    }

    private static string Load(string name)
    {
        using var stream = typeof(SerialBarcodeReader).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("Missing serial scanner resource.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    protected override void OnWebRender(dynamic config)
    {
        base.OnWebRender((object)config);
        config.webMethods = new[] { nameof(WebScannerLoaded), nameof(WebScannerUnloaded),
            nameof(BarcodeReadBase64), nameof(WebScannerError) };
    }

    [WebMethod]
    public void WebScannerLoaded(string deviceId)
    {
        if (IsDisposed || IsConnected || deviceId is null || deviceId.Length > 1024) return;
        DeviceId = deviceId;
        IsConnected = true;
        OnConnect?.Invoke(this,EventArgs.Empty);
    }

    [WebMethod]
    public void WebScannerUnloaded(string unused)
    {
        if (!IsConnected) return;
        IsConnected = false;
        DeviceId = "";
        if (!IsDisposed) OnDisconnect?.Invoke(this,EventArgs.Empty);
    }

    [WebMethod]
    public void BarcodeReadBase64(string base64)
    {
        if (IsDisposed || !IsConnected || base64 is null) return;
        BarcodeScan scan;
        try { scan = SerialFrameDecoder.DecodeBase64(base64,Utf8,AssumeGs1); }
        catch (Exception e) when (e is FormatException or ArgumentException)
        { ScanError?.Invoke(this,EventArgs.Empty); return; }
        OnBarcodeScanned?.Invoke(this,new(scan));
    }

    [WebMethod]
    public void WebScannerError(string unused)
    {
        if (!IsDisposed) ScanError?.Invoke(this,EventArgs.Empty);
    }

    /// <summary>Release explicitly before closing an owning host if desired. Hide also releases.</summary>
    public void Disconnect() { if (!IsDisposed) Call("Disconnect"); }
    public void Reconnect() { if (!IsDisposed) Call("Reconnect"); }
}
