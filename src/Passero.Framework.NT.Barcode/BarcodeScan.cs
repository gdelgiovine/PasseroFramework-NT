namespace Passero.Framework.NT.Barcode;

public sealed record Gs1Field(string AI, string Value);

public sealed record BarcodeScan(string RawValue, string Value, string? Symbology,
    string? AimPrefix, IReadOnlyList<Gs1Field> ApplicationIdentifiers, string? Gs1Error)
{
    public string? GetAiValue(string ai) => ApplicationIdentifiers.FirstOrDefault(x => x.AI == ai)?.Value;
}

public sealed class BarcodeScanEventArgs(BarcodeScan scan) : EventArgs
{
    public BarcodeScan Scan { get; } = scan;
}

/// <summary>Interprets already decoded scanner text; never performs I/O or follows URLs.</summary>
public static class BarcodeInterpreter
{
    public const int MaxTextLength = 8192;
    public const char GroupSeparator = '\u001d';

    public static BarcodeScan Decode(string raw, string? symbology = null, bool assumeGs1 = false,
        string? aimPrefix = null, bool legacySeparators = false)
    {
        ArgumentNullException.ThrowIfNull(raw);
        if (raw.Length == 0 || raw.Length > MaxTextLength)
            throw new ArgumentException("Barcode text is empty or too long.", nameof(raw));
        var value = raw;
        if (legacySeparators)
            value = value.Replace('é', GroupSeparator)
                .Replace(@"\u001d", GroupSeparator.ToString(), StringComparison.OrdinalIgnoreCase)
                .Replace(@"\x1d", GroupSeparator.ToString(), StringComparison.OrdinalIgnoreCase);
        // Only recognize known AIM families, not arbitrary strings starting with ']'.
        if (value.Length >= 3 && IsAim(value[..3]))
        {
            aimPrefix = value[..3];
            value = value[3..];
        }
        if (aimPrefix is not null && !IsAim(aimPrefix))
            aimPrefix = null;
        symbology ??= aimPrefix?[1] switch
        {
            'A' => "CODE_39", 'C' => "CODE_128", 'E' => "EAN_UPC",
            'I' => "ITF", 'L' => "PDF_417", 'Q' => "QR_CODE",
            'd' => "DATA_MATRIX", 'e' => "GS1_DATABAR", 'z' => "AZTEC",
            _ => null
        };
        bool gs1 = assumeGs1 || aimPrefix is "]C1" or "]d2" or "]Q3" or "]e0"
            || value.Contains(GroupSeparator)
            || (value.StartsWith('(') && value.Length > 3 && char.IsAsciiDigit(value[1]));
        if (value.StartsWith(GroupSeparator)) value = value[1..];
        if (value.Length == 0) throw new ArgumentException("No barcode payload.", nameof(raw));

        IReadOnlyList<Gs1Field> fields = Array.Empty<Gs1Field>();
        string? error = null;
        if (Gs1Parser.LooksLikeDigitalLink(value))
            gs1 = true;
        if (gs1 && !Gs1Parser.TryParse(value, out fields, out error))
            fields = Array.Empty<Gs1Field>();
        return new(raw, value, symbology, aimPrefix, fields, error);
    }

    private static bool IsAim(string value) => value.Length == 3 && value[0] == ']'
        && "ACEILQdez".Contains(value[1]) && char.IsAsciiDigit(value[2]);
}
