using System.Drawing;
using Wisej.Web.Ext.Barcode;

namespace Passero.Framework.NT.Barcode.Wisej;

/// <summary>Session-owned bridge to an existing native Wisej BarcodeReader.
/// The caller configures Camera, ScanMode and permissions on the original reader.</summary>
public sealed class WisejBarcodeReader : IDisposable
{
    private readonly BarcodeReader reader;
    private bool disposed;

    public WisejBarcodeReader(BarcodeReader reader)
    {
        this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
        reader.ScanSuccess += OnScanSuccess;
        reader.ScanError += OnScanError;
    }

    public bool AssumeGs1 { get; set; }
    public bool LegacySeparators { get; set; }
    public event EventHandler<BarcodeScanEventArgs>? ScanSuccess;
    public event EventHandler? ScanError;

    private void OnScanSuccess(object sender, ScanEventArgs e)
    {
        if (!disposed && e.Success && !string.IsNullOrEmpty(e.Data))
            SubmitText(e.Data);
    }

    private void OnScanError(object sender, ScanEventArgs e)
    {
        if (!disposed) ScanError?.Invoke(this,EventArgs.Empty);
    }

    public BarcodeScan SubmitText(string value)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var scan = BarcodeInterpreter.Decode(value, assumeGs1: AssumeGs1, legacySeparators: LegacySeparators);
        ScanSuccess?.Invoke(this,new(scan));
        return scan;
    }

    public BarcodeScan? ScanImage(Image image)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ArgumentNullException.ThrowIfNull(image);
        if ((long)image.Width*image.Height > 4_194_304)
            throw new ArgumentException("Oversized barcode image.",nameof(image));
        string? text = reader.DecodeBarcode(image);
        return string.IsNullOrEmpty(text) ? null : SubmitText(text);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        reader.ScanSuccess -= OnScanSuccess;
        reader.ScanError -= OnScanError;
        ScanSuccess = null;
        ScanError = null;
        // The original Wisej component and Camera remain owned by their form.
    }
}
