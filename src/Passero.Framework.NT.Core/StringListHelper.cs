namespace Passero.Framework.NT;

/// <summary>DEV comma/semicolon list convention for application metadata, not CSV or ACLs.</summary>
public static class StringListHelper
{
    public static List<string> ConvertToList(string? value) =>
        string.IsNullOrEmpty(value) ? [] :
        value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public static string ConvertToString(IEnumerable<string>? list) =>
        list is null ? string.Empty : string.Join(",", list);
}

/// <summary>DEV fixed-width alphanumeric sequence helper. This is not a unique identifier allocator.</summary>
public static class CodeSequence
{
    public static string Next(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return NextCore(value, null);
    }

    /// <summary>0 = digit, A = uppercase letter, F = fixed character. Carry wraps; length stays unchanged.</summary>
    public static string Next(string value, string mask)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(mask);
        if (value.Length != mask.Length) throw new ArgumentException("Mask and value lengths must match.", nameof(mask));
        mask = mask.ToUpperInvariant();
        for (int i = 0; i < mask.Length; i++)
            if (mask[i] switch
            {
                '0' => value[i] is < '0' or > '9',
                'A' => value[i] is < 'A' or > 'Z',
                'F' => false,
                _ => true
            }) throw new ArgumentException("Invalid mask or character for the mask.", nameof(mask));
        return NextCore(value, mask);
    }

    private static string NextCore(string value, string? mask)
    {
        char[] chars = value.ToCharArray();
        for (int i = chars.Length - 1; i >= 0; i--)
        {
            if (mask is not null && mask[i] == 'F') continue;
            char c = chars[i];
            if (c is >= '0' and <= '9')
            {
                chars[i] = c == '9' ? '0' : (char)(c + 1);
                if (c != '9') break;
            }
            else if (c is >= 'A' and <= 'Z')
            {
                chars[i] = c == 'Z' ? 'A' : (char)(c + 1);
                if (c != 'Z') break;
            }
        }
        return new string(chars);
    }
}
