namespace Passero.Framework.NT.Barcode;

/// <summary>Bounded GS1 element-string and Digital Link parser for the documented AI subset.
/// Unknown AIs are rejected, rather than silently interpreted or truncated.</summary>
public static class Gs1Parser
{
    private readonly record struct Rule(int Min, int Max, bool Numeric, bool CheckDigit = false);
    private static Rule? Find(string ai) => ai switch
    {
        "00" => new(18,18,true,true),
        "01" or "02" => new(14,14,true,true),
        "10" or "21" => new(1,20,false),
        "11" or "12" or "13" or "15" or "16" or "17" => new(6,6,true),
        "20" => new(2,2,true),
        "22" => new(1,20,false),
        "30" or "37" => new(1,8,true),
        "240" or "241" or "250" or "251" or "400" or "401" => new(1,30,false),
        "410" or "411" or "412" or "413" or "414" or "415" or "416" => new(13,13,true,true),
        "420" => new(1,20,false),
        "422" => new(3,3,true),
        _ when ai.Length == 4 && (ai.StartsWith("310") || ai.StartsWith("320") || ai.StartsWith("330"))
            && ai[3] is >= '0' and <= '5' => new(6,6,true),
        _ when ai.Length == 4 && (ai.StartsWith("390") || ai.StartsWith("392"))
            && char.IsAsciiDigit(ai[3]) => new(1,15,true),
        _ => null
    };

    internal static bool LooksLikeDigitalLink(string value) => TryUri(value, out var uri)
        && uri!.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Any(s => s is "01" or "00" or "414");

    private static bool TryUri(string value, out Uri? uri) =>
        Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme is "http" or "https";

    public static bool TryParse(string input, out IReadOnlyList<Gs1Field> fields, out string? error)
    {
        fields = Array.Empty<Gs1Field>();
        error = null;
        if (string.IsNullOrEmpty(input) || input.Length > BarcodeInterpreter.MaxTextLength)
        { error = "Empty or oversized GS1 payload."; return false; }
        var result = new List<Gs1Field>();
        try
        {
            if (TryUri(input, out var uri))
                ParseUri(uri!, result);
            else if (input.StartsWith('('))
                ParseParenthesized(input, result);
            else
                ParseRaw(input, result);
            if (result.Count == 0) throw new FormatException("No GS1 fields.");
            fields = result.AsReadOnly();
            return true;
        }
        catch (FormatException e) { error = e.Message; return false; }
    }

    private static void Add(List<Gs1Field> fields, string ai, string value)
    {
        var rule = Find(ai) ?? throw new FormatException("Unsupported GS1 AI.");
        if (value.Length < rule.Min || value.Length > rule.Max ||
            (rule.Numeric && !value.All(char.IsAsciiDigit)) ||
            value.Any(c => c < 32 || c > 126) ||
            (rule.CheckDigit && !ValidCheckDigit(value)))
            throw new FormatException($"Invalid value for AI {ai}.");
        if (fields.Count >= 128 || fields.Any(f => f.AI == ai))
            throw new FormatException("Duplicate AI or too many fields.");
        fields.Add(new(ai,value));
    }

    private static bool ValidCheckDigit(string value)
    {
        var sum = 0;
        var weight = 3;
        for (int i = value.Length - 2; i >= 0; i--)
        {
            sum += (value[i] - '0') * weight;
            weight = 4 - weight;
        }
        return (10 - sum % 10) % 10 == value[^1] - '0';
    }

    private static void ParseRaw(string value, List<Gs1Field> fields)
    {
        int p = value.StartsWith(BarcodeInterpreter.GroupSeparator) ? 1 : 0;
        while (p < value.Length)
        {
            string? ai = null;
            for (int len = 4; len >= 2; len--)
                if (p + len <= value.Length && Find(value.Substring(p,len)) is not null)
                { ai = value.Substring(p,len); break; }
            if (ai is null) throw new FormatException("Unknown GS1 AI.");
            p += ai.Length;
            var rule = Find(ai)!.Value;
            int separator = value.IndexOf(BarcodeInterpreter.GroupSeparator, p);
            int end = rule.Min == rule.Max ? p + rule.Max : separator < 0 ? value.Length : separator;
            if (end > value.Length || (separator >= 0 && separator < end))
                throw new FormatException("Truncated GS1 value.");
            Add(fields, ai, value[p..end]);
            p = end;
            if (p < value.Length && value[p] == BarcodeInterpreter.GroupSeparator)
            {
                p++;
                if (p == value.Length) throw new FormatException("Trailing GS separator.");
            }
        }
    }

    private static void ParseParenthesized(string value, List<Gs1Field> fields)
    {
        for (int p = 0; p < value.Length;)
        {
            if (value[p] != '(') throw new FormatException("Expected parenthesized AI.");
            int close = value.IndexOf(')',p+1);
            if (close < 0 || close-p is < 3 or > 5)
                throw new FormatException("Malformed parenthesized AI.");
            int next = value.IndexOf('(',close+1);
            if (next < 0) next = value.Length;
            Add(fields,value[(p+1)..close],value[(close+1)..next]);
            p = next;
        }
    }

    private static void ParseUri(Uri uri, List<Gs1Field> fields)
    {
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        int start = Array.FindIndex(segments, s => s is "01" or "00" or "414");
        if (start < 0 || (segments.Length-start)%2 != 0)
            throw new FormatException("No supported GS1 Digital Link primary key.");
        for (int i = start; i < segments.Length; i += 2)
            Add(fields, segments[i], Uri.UnescapeDataString(segments[i+1]));
        foreach (var parameter in uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = parameter.Split('=',2);
            // Non-AI query parameters are application metadata.
            if (!pair[0].All(char.IsAsciiDigit)) continue;
            if (pair.Length != 2) throw new FormatException("Missing GS1 query value.");
            Add(fields,pair[0],Uri.UnescapeDataString(pair[1]));
        }
    }
}
