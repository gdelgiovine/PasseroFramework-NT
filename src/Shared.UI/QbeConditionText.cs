using System.Text.Json;
#if WISEJ
namespace Passero.Framework.NT.Wisej;
#else
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Legacy-style cell grammar produces only whitelisted QBE inputs; never SQL.</summary>
internal static class QbeConditionText
{
    internal static string Format(FilterOperator op, string value, string upper)
    {
        string Q(string text) => JsonSerializer.Serialize(text);
        return op switch
        {
            FilterOperator.Equal => "= " + Q(value),
            FilterOperator.NotEqual => "<> " + Q(value),
            FilterOperator.GreaterThan => "> " + Q(value),
            FilterOperator.GreaterOrEqual => ">= " + Q(value),
            FilterOperator.LessThan => "< " + Q(value),
            FilterOperator.LessOrEqual => "<= " + Q(value),
            FilterOperator.Contains => "CONTAINS " + Q(value),
            FilterOperator.StartsWith => "STARTS WITH " + Q(value),
            FilterOperator.EndsWith => "ENDS WITH " + Q(value),
            FilterOperator.Like => "LIKE " + Q(value),
            FilterOperator.IsNull => "IS NULL",
            FilterOperator.IsNotNull => "IS NOT NULL",
            FilterOperator.Between => "BETWEEN " + JsonSerializer.Serialize(new[] { value, upper }),
            FilterOperator.In => "IN " + JsonSerializer.Serialize(value.Split(["\r\n", "\n"], StringSplitOptions.None)),
            _ => throw new ArgumentOutOfRangeException(nameof(op))
        };
    }

    internal static QbeInput Parse<T>(QbeField<T> field, string condition, bool contains) where T : class, new()
    {
        string text = condition.Trim();
        Type type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
        QbeValidationException Invalid(string message) => new(field.Property, message);
        string Scalar(string raw)
        {
            raw = raw.Trim();
            if (raw.Length == 0) throw Invalid("Missing filter value.");
            if (!raw.StartsWith('"'))
            {
                if (type == typeof(bool))
                {
                    if (raw.Equals("yes", StringComparison.OrdinalIgnoreCase) || raw == "1") return "true";
                    if (raw.Equals("no", StringComparison.OrdinalIgnoreCase) || raw == "0") return "false";
                }
                return raw;
            }
            try { return JsonSerializer.Deserialize<string>(raw) ?? throw Invalid("Use IS NULL for null values."); }
            catch (JsonException) { throw Invalid("Invalid quoted filter value."); }
        }
        string[] List(string raw)
        {
            try
            {
                using var json = JsonDocument.Parse(raw);
                if (json.RootElement.ValueKind != JsonValueKind.Array) throw Invalid("Expected an array of filter values.");
                return json.RootElement.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String
                    ? x.GetString()! : x.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False
                    ? x.GetRawText() : throw Invalid("Expected scalar filter values.")).ToArray();
            }
            catch (JsonException) { throw Invalid("Expected a JSON array, for example [\"A\",\"B\"]."); }
        }
        QbeInput Rule(FilterOperator op, string? value = null, string? upper = null, string[]? values = null)
        {
            if (!field.Operators.Contains(op)) throw Invalid("Operator is not supported for this field.");
            return new(field.Property, op, value, upper, values);
        }
        if (text.Equals("IS NULL", StringComparison.OrdinalIgnoreCase)) return Rule(FilterOperator.IsNull);
        if (text.Equals("IS NOT NULL", StringComparison.OrdinalIgnoreCase)) return Rule(FilterOperator.IsNotNull);
        if (text.Equals("<empty>", StringComparison.OrdinalIgnoreCase) || text.Equals("<notempty>", StringComparison.OrdinalIgnoreCase))
            throw Invalid("Use IS NULL, IS NOT NULL, an explicit empty string (= \"\"), or Query Builder.");
        foreach (var (prefix, op) in new (string, FilterOperator)[]
        {
            ("STARTS WITH ", FilterOperator.StartsWith), ("ENDS WITH ", FilterOperator.EndsWith),
            ("CONTAINS ", FilterOperator.Contains), ("LIKE ", FilterOperator.Like),
            (">=", FilterOperator.GreaterOrEqual), ("<=", FilterOperator.LessOrEqual),
            ("<>", FilterOperator.NotEqual), ("!=", FilterOperator.NotEqual),
            (">", FilterOperator.GreaterThan), ("<", FilterOperator.LessThan), ("=", FilterOperator.Equal)
        })
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return Rule(op, Scalar(text[prefix.Length..]));
        if (text.StartsWith("IN ", StringComparison.OrdinalIgnoreCase)) return Rule(FilterOperator.In, values: List(text[3..]));
        if (text.StartsWith("BETWEEN ", StringComparison.OrdinalIgnoreCase))
        {
            var values = List(text[8..]);
            if (values.Length != 2) throw Invalid("BETWEEN requires two values.");
            return Rule(FilterOperator.Between, values[0], values[1]);
        }
        if (!text.StartsWith('"') && text.Contains("..") && type != typeof(string))
        {
            var parts = text.Split("..", StringSplitOptions.None);
            if (parts.Length != 2) throw Invalid("Invalid range.");
            if (parts[0].Trim().Length == 0) return Rule(FilterOperator.LessOrEqual, Scalar(parts[1]));
            if (parts[1].Trim().Length == 0) return Rule(FilterOperator.GreaterOrEqual, Scalar(parts[0]));
            return Rule(FilterOperator.Between, Scalar(parts[0]), Scalar(parts[1]));
        }
        if (!text.StartsWith('"') && (text.Contains('|') || text.Contains('&')))
            throw Invalid("Use Query Builder for compound AND/OR conditions.");
        if (type == typeof(string) && !text.StartsWith('"') && (text.Contains('*') || text.Contains('?')))
        {
            if (text.Contains('%') || text.Contains('_')) throw Invalid("Use an explicit LIKE pattern or quote the literal.");
            return Rule(FilterOperator.Like, text.Replace('*', '%').Replace('?', '_'));
        }
        return Rule(type == typeof(string) && contains && !field.IsCode && !field.ExactText ? FilterOperator.Contains : FilterOperator.Equal, Scalar(text));
    }
}
