using System.Text;

namespace Passero.Framework.NT.Barcode;

/// <summary>Lossless binary transport; default Latin-1 matches DEV byte-to-character semantics.</summary>
public static class SerialFrameDecoder
{
    public const int MaximumBytes = 8192;
    public const int MaximumBase64Length = ((MaximumBytes + 2) / 3) * 4;

    public static BarcodeScan DecodeBase64(string base64, bool utf8 = false, bool assumeGs1 = false)
    {
        ArgumentNullException.ThrowIfNull(base64);
        if (base64.Length == 0 || base64.Length > MaximumBase64Length)
            throw new FormatException("Invalid serial frame length.");
        return Decode(Convert.FromBase64String(base64), utf8, assumeGs1);
    }

    public static BarcodeScan Decode(ReadOnlySpan<byte> bytes, bool utf8 = false, bool assumeGs1 = false)
    {
        if (bytes.IsEmpty || bytes.Length > MaximumBytes)
            throw new FormatException("Invalid serial frame length.");
        Encoding encoding = utf8 ? new UTF8Encoding(false, true) : Encoding.Latin1;
        return BarcodeInterpreter.Decode(encoding.GetString(bytes), assumeGs1: assumeGs1);
    }
}

/// <summary>CR/LF framing with optional caller-driven idle flush; drops oversized frames until boundary.</summary>
public sealed class SerialFrameBuffer
{
    private readonly byte[] buffer = new byte[SerialFrameDecoder.MaximumBytes];
    private int count;
    private bool discard;
    public bool HasPending => count != 0 || discard;

    public void Append(ReadOnlySpan<byte> bytes, Action<byte[]> emit, Action onOverflow)
    {
        foreach (byte value in bytes)
        {
            if (value is 13 or 10) { Flush(emit); continue; }
            if (discard) continue;
            if (count == buffer.Length)
            {
                count = 0;
                discard = true;
                onOverflow();
                continue;
            }
            buffer[count++] = value;
        }
    }

    public void Flush(Action<byte[]> emit)
    {
        var frame = !discard && count > 0 ? buffer.AsSpan(0,count).ToArray() : null;
        Reset();
        if (frame is not null) emit(frame);
    }

    public void Reset() { count = 0; discard = false; }
}
