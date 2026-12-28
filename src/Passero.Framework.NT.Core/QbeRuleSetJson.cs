using System.Text;
using System.Text.Json;

namespace Passero.Framework.NT;

/// <summary>Portable, bounded JSON rule sets using the PasseroFramework.Dev condition/rules format.
/// Only literals and registered field/operator keys are represented, never executable SQL.</summary>
public static class QbeRuleSetJson
{
    private const int MaxNodes = 100;
    private const int MaxDepth = 8;
    private const int MaxJsonLength = 1_048_576;

    // Legacy operator names, shared by both presentation adapters.
    public static string OperatorKey(FilterOperator op) => op switch
    {
        FilterOperator.Equal => "equal", FilterOperator.NotEqual => "notequal",
        FilterOperator.GreaterThan => "greaterthan", FilterOperator.GreaterOrEqual => "greaterthanorequal",
        FilterOperator.LessThan => "lessthan", FilterOperator.LessOrEqual => "lessthanorequal",
        FilterOperator.Contains => "contains", FilterOperator.StartsWith => "startswith",
        FilterOperator.EndsWith => "endswith", FilterOperator.Like => "like",
        FilterOperator.IsNull => "isnull", FilterOperator.IsNotNull => "isnotnull",
        FilterOperator.Between => "between", FilterOperator.In => "in",
        _ => throw new ArgumentOutOfRangeException(nameof(op))
    };

    private static FilterOperator ReadOperator(string key) => key.ToLowerInvariant() switch
    {
        "equal" => FilterOperator.Equal, "notequal" => FilterOperator.NotEqual,
        "greaterthan" => FilterOperator.GreaterThan, "greaterthanorequal" => FilterOperator.GreaterOrEqual,
        "lessthan" => FilterOperator.LessThan, "lessthanorequal" => FilterOperator.LessOrEqual,
        "contains" => FilterOperator.Contains, "startswith" => FilterOperator.StartsWith,
        "endswith" => FilterOperator.EndsWith, "like" => FilterOperator.Like,
        "isnull" => FilterOperator.IsNull, "isnotnull" => FilterOperator.IsNotNull,
        "between" => FilterOperator.Between, "in" => FilterOperator.In,
        _ => throw new FormatException("Unsupported QueryBuilder operator.")
    };

    public static string Serialize(QbeGroupInput root)
    {
        ArgumentNullException.ThrowIfNull(root);
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            int nodes = 0;
            void WriteGroup(QbeGroupInput group, int depth)
            {
                if (++nodes > MaxNodes || depth > MaxDepth || !Enum.IsDefined(group.Match) ||
                    group.Rules is null || group.Groups is null)
                    throw new FormatException("QueryBuilder tree exceeds the supported complexity.");
                json.WriteStartObject();
                json.WriteString("condition", group.Match == FilterMatch.All ? "and" : "or");
                json.WriteStartArray("rules");
                foreach (var rule in group.Rules)
                {
                    if (++nodes > MaxNodes) throw new FormatException("Too many QueryBuilder rules.");
                    ArgumentNullException.ThrowIfNull(rule);
                    json.WriteStartObject();
                    json.WriteString("field", rule.Property);
                    json.WriteString("operator", OperatorKey(rule.Operator));
                    if (rule.Operator == FilterOperator.In)
                    {
                        if (rule.Values is not { Count: >= 1 and <= 100 }) throw new FormatException("IN requires 1–100 values.");
                        json.WriteStartArray("value");
                        foreach (var value in rule.Values) json.WriteStringValue(value);
                        json.WriteEndArray();
                    }
                    else if (rule.Operator is not (FilterOperator.IsNull or FilterOperator.IsNotNull))
                    {
                        json.WriteString("value", rule.Value ?? throw new FormatException("Value required."));
                        if (rule.Operator == FilterOperator.Between)
                            json.WriteString("value2", rule.Upper ?? throw new FormatException("Upper value required."));
                    }
                    json.WriteEndObject();
                }
                foreach (var child in group.Groups) WriteGroup(child, depth + 1);
                json.WriteEndArray();
                json.WriteEndObject();
            }
            WriteGroup(root, 0);
        }
        var result = Encoding.UTF8.GetString(buffer.ToArray());
        if (result.Length > MaxJsonLength) throw new FormatException("Rule set too large.");
        return result;
    }

    public static QbeGroupInput Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > MaxJsonLength) throw new FormatException("Rule set too large.");
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 24 });
        int nodes = 0;
        QbeGroupInput ReadGroup(JsonElement group, int depth)
        {
            if (++nodes > MaxNodes || depth > MaxDepth || group.ValueKind != JsonValueKind.Object ||
                group.TryGetProperty("field", out _) || group.TryGetProperty("operator", out _))
                throw new FormatException("Invalid QueryBuilder group.");
            var match = RequiredString(group, "condition").ToLowerInvariant() switch
            {
                "and" => FilterMatch.All, "or" => FilterMatch.Any,
                _ => throw new FormatException("Unsupported group condition.")
            };
            if (!group.TryGetProperty("rules", out var children) || children.ValueKind != JsonValueKind.Array)
                throw new FormatException("Rule array required.");
            var rules = new List<QbeInput>();
            var groups = new List<QbeGroupInput>();
            foreach (var child in children.EnumerateArray())
            {
                if (child.ValueKind != JsonValueKind.Object) throw new FormatException("Invalid rule.");
                if (child.TryGetProperty("rules", out _)) { groups.Add(ReadGroup(child, depth + 1)); continue; }
                if (++nodes > MaxNodes) throw new FormatException("Too many QueryBuilder rules.");
                var field = RequiredString(child, "field");
                var op = ReadOperator(RequiredString(child, "operator"));
                if (op is FilterOperator.IsNull or FilterOperator.IsNotNull)
                {
                    if (HasValue(child, "value") || HasValue(child, "value2")) throw new FormatException("Null operators take no value.");
                    rules.Add(new(field, op));
                }
                else if (op == FilterOperator.In)
                {
                    if (!child.TryGetProperty("value", out var list)) throw new FormatException("IN values required.");
                    // Original Dev exports comma-separated IN literals; NT exports a lossless array.
                    var values = list.ValueKind == JsonValueKind.Array
                        ? list.EnumerateArray().Select(Literal).ToArray()
                        : Literal(list).Split(',', StringSplitOptions.TrimEntries);
                    if (values.Length is < 1 or > 100) throw new FormatException("IN requires 1–100 values.");
                    rules.Add(new(field, op, Values: Array.AsReadOnly(values)));
                }
                else
                {
                    var value = RequiredLiteral(child, "value");
                    rules.Add(new(field, op, value, op == FilterOperator.Between ? RequiredLiteral(child, "value2") : null));
                }
            }
            return new(match, rules.AsReadOnly(), groups.AsReadOnly());
        }
        return ReadGroup(document.RootElement, 0);
    }

    private static bool HasValue(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null;

    private static string RequiredString(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString()! : throw new FormatException("Missing " + key + ".");

    private static string RequiredLiteral(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) ? Literal(value) : throw new FormatException("Missing " + key + ".");

    private static string Literal(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
        _ => throw new FormatException("Invalid rule literal.")
    };
}
