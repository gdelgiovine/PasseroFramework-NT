using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using ZXing;
using ZXing.Common;

namespace Passero.Framework.NT.Barcode.WinFormsNT;

/// <summary>One packed grayscale frame, supplied by a host-owned camera or image source.</summary>
public sealed record BarcodeFrame(int Width, int Height, byte[] Gray8);

/// <summary>Host owns permissions, capture lifetime and platform-specific implementation.</summary>
public interface IBarcodeFrameSource
{
    ValueTask<BarcodeFrame?> CaptureAsync(CancellationToken cancellationToken);
}

/// <summary>Designable reader using WinForms-NT drawing APIs, never native GDI or device handles.
/// Call on the owning UI context; do not invoke concurrently.</summary>
[ToolboxItem(true)]
public sealed class BarcodeReader : Component
{
    public const int MaxPixels = 4_194_304;
    private bool disposed;
    private bool capturing;
    private int generation;
    private TextBox? input;

    public BarcodeReader() { }
    public BarcodeReader(IContainer container) => container.Add(this);

    [DefaultValue(false)]
    public bool AssumeGs1 { get; set; }
    [DefaultValue(false)]
    public bool LegacySeparators { get; set; }

    /// <summary>Optional focused hardware keyboard-wedge input, terminated by Enter.</summary>
    [DefaultValue(null)]
    public TextBox? Input
    {
        get => input;
        set
        {
            ObjectDisposedException.ThrowIf(disposed,this);
            if (ReferenceEquals(value,input)) return;
            if (input is not null) input.KeyDown -= InputKeyDown;
            input = value;
            if (input is not null) input.KeyDown += InputKeyDown;
        }
    }

    public event EventHandler<BarcodeScanEventArgs>? ScanSuccess;

    private void InputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || input is null || input.ReadOnly || !input.Enabled) return;
        var target = input;
        var text = target.Text;
        if (string.IsNullOrEmpty(text) || text.Length > BarcodeInterpreter.MaxTextLength) return;
        e.Handled = true;
        e.SuppressKeyPress = true;
        // The application decides whether the scan is accepted, mapped or persisted.
        SubmitText(text);
    }

    public BarcodeScan SubmitText(string value)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        return Publish(BarcodeInterpreter.Decode(value, assumeGs1: AssumeGs1,
            legacySeparators: LegacySeparators));
    }

    public BarcodeScan? ScanImage(Bitmap image)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ArgumentNullException.ThrowIfNull(image);
        int pixels = ValidateSize(image.Width,image.Height);
        var gray = new byte[pixels];
        // Managed Drawing-NT GetPixel; no LockBits/native-layout assumptions.
        for (int y = 0, i = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++, i++)
            {
                var c = image.GetPixel(x,y);
                int luma = (77*c.R + 150*c.G + 29*c.B + 128) >> 8;
                gray[i] = (byte)((luma*c.A + 255*(255-c.A)+127)/255);
            }
        return ScanFrame(new(image.Width,image.Height,gray));
    }

    public BarcodeScan? ScanFrame(BarcodeFrame frame)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ArgumentNullException.ThrowIfNull(frame);
        int pixels = ValidateSize(frame.Width,frame.Height);
        if (frame.Gray8 is null || frame.Gray8.Length != pixels)
            throw new ArgumentException("Expected tightly packed Gray8 pixels.",nameof(frame));
        var decoder = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = new DecodingOptions { TryHarder = true }
        };
        var result = decoder.Decode(frame.Gray8,frame.Width,frame.Height,RGBLuminanceSource.BitmapFormat.Gray8);
        // A flat, axis-aligned DataMatrix can fail detector edge localization even
        // though its modules are readable. The pure-symbol fallback is limited to
        // DataMatrix, with ZXing's normal error-correction checks.
        if (result is null)
        {
            decoder = new BarcodeReaderGeneric
            {
                Options = new DecodingOptions
                {
                    PureBarcode = true,
                    PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.DATA_MATRIX }
                }
            };
            result = decoder.Decode(frame.Gray8,frame.Width,frame.Height,RGBLuminanceSource.BitmapFormat.Gray8);
        }
        if (result is null || string.IsNullOrEmpty(result.Text)) return null;
        string? aim = null;
        if (result.ResultMetadata is not null &&
            result.ResultMetadata.TryGetValue(ResultMetadataType.SYMBOLOGY_IDENTIFIER,out var id))
            aim = id as string;
        return Publish(BarcodeInterpreter.Decode(result.Text,result.BarcodeFormat.ToString(),
            AssumeGs1,aim,LegacySeparators));
    }

    /// <summary>Requests one frame from an explicit platform provider, without starting a background scanner.</summary>
    public async ValueTask<BarcodeScan?> CaptureAsync(IBarcodeFrameSource source,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (capturing) throw new InvalidOperationException("Capture already in progress.");
        capturing = true;
        int revision = generation;
        try
        {
            var frame = await source.CaptureAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (disposed || generation != revision || frame is null) return null;
            return ScanFrame(frame);
        }
        finally { capturing = false; }
    }

    private static int ValidateSize(int width,int height)
    {
        if (width <= 0 || height <= 0 || (long)width*height > MaxPixels)
            throw new ArgumentOutOfRangeException(nameof(width),"Invalid or oversized barcode frame.");
        return width*height;
    }

    private BarcodeScan Publish(BarcodeScan scan)
    {
        ScanSuccess?.Invoke(this,new(scan));
        return scan;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            if (input is not null) input.KeyDown -= InputKeyDown;
            input = null;
            disposed = true;
            generation++;
            ScanSuccess = null;
        }
        base.Dispose(disposing);
    }
}
