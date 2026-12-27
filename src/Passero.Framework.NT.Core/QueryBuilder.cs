using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Passero.Framework.NT;

/// <summary>Structured QBE: use CLR property names, never SQL fragments.</summary>
public abstract record Criterion
{
    private protected Criterion() { }
    public static Criterion Where(string property, object? value, FilterOperator op = FilterOperator.Equal) =>
        new FilterCriterion(new(property, value, op));
    public static Criterion All(params Criterion[] children) => new CriterionGroup(FilterMatch.All, Array.AsReadOnly(children.ToArray()));
    public static Criterion Any(params Criterion[] children) => new CriterionGroup(FilterMatch.Any, Array.AsReadOnly(children.ToArray()));
    public static Criterion In(string property, params object?[] values) => Where(property, values.ToArray(), FilterOperator.In);
    public static Criterion Between(string property, object lower, object upper) => Where(property, new[] { lower, upper }, FilterOperator.Between);
    public static Criterion Contains(string property, string literal) => Where(property, literal, FilterOperator.Contains);
    public static Criterion StartsWith(string property, string literal) => Where(property, literal, FilterOperator.StartsWith);
    public static Criterion EndsWith(string property, string literal) => Where(property, literal, FilterOperator.EndsWith);
    public static Criterion IsNull(string property) => Where(property, null, FilterOperator.IsNull);
    public static Criterion IsNotNull(string property) => Where(property, null, FilterOperator.IsNotNull);
}
public sealed record FilterCriterion(Filter Filter) : Criterion;
public sealed record CriterionGroup(FilterMatch Match, IReadOnlyList<Criterion> Children) : Criterion;

/// <summary>Null cursor is the first page; values follow the effective sort order.</summary>
public sealed record KeysetPage(IReadOnlyList<object?>? After = null);

public sealed class QueryBuilder<T> where T : class, new()
{
    private Criterion? _criteria;
    private readonly List<Sort> _sorts = [];
    private int _offset, _limit = 100;
    private KeysetPage? _keyset;
    public QueryBuilder<T> Where(Criterion criterion)
    {
        ArgumentNullException.ThrowIfNull(criterion);
        _criteria = _criteria is null ? criterion : Criterion.All(_criteria, criterion);
        return this;
    }
    public QueryBuilder<T> OrderBy(string property, bool descending = false)
    {
        _sorts.Add(new(property, descending));
        return this;
    }
    public QueryBuilder<T> Page(int offset, int limit)
    {
        _offset = offset; _limit = limit; _keyset = null;
        return this;
    }
    public QueryBuilder<T> Seek(int limit, params object?[] after)
    {
        _offset = 0; _limit = limit;
        _keyset = new(after.Length == 0 ? null : Array.AsReadOnly(after.ToArray()));
        return this;
    }
    public QuerySpec Build() => new(_offset, _limit, Sorts: Array.AsReadOnly(_sorts.ToArray()))
        { Criteria = _criteria, Keyset = _keyset };
    /// <summary>Extract a continuation cursor including implicitly appended primary keys.</summary>
    public static KeysetPage Cursor(T last, QuerySpec query)
    {
        ArgumentNullException.ThrowIfNull(last);
        var map = EntityMap<T>.Instance;
        var sorts = map.EffectiveSorts(query);
        var runtime = EntityRuntime<T>.Resolve();
        var cursor = new KeysetPage(Array.AsReadOnly(sorts.Select(s => runtime.Member(s.Property).GetValue(last)).ToArray()));
        _ = QueryCompiler<T>.ForEntity(query with { Offset = 0, Keyset = cursor });
        return cursor;
    }
    /// <summary>Extract a continuation cursor using explicitly supplied metadata without property discovery.</summary>
    public static KeysetPage Cursor(T last, QuerySpec query, IEntityMetadata<T> metadata)
    {
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(metadata);
        var sorts = QueryCompiler<T>.EffectiveSorts(query, metadata);
        var cursor = new KeysetPage(Array.AsReadOnly(sorts.Select(s => metadata.Member(s.Property).GetValue(last)).ToArray()));
        _ = QueryCompiler<T>.ForEntity(query with { Offset = 0, Keyset = cursor }, metadata);
        return cursor;
    }

    /// <summary>Compose outside a trusted SELECT (including joins, unions and aggregates).</summary>
    public SqlQuerySpec Compose(SqlQuerySpec source, DatabaseProvider provider) => QueryCompiler<T>.Compose(source, Build(), provider);
}

public sealed record CompiledQuery(Criterion? Predicate, IReadOnlyList<Sort> Sorts);

/// <summary>Common validation and lowering: IN, BETWEEN and seek become ordinary boolean predicates.</summary>
public static class QueryCompiler<T> where T : class, new()
{
    public static CompiledQuery ForEntity(QuerySpec query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var map = EntityMap<T>.Instance;
        return Compile(query, name => map.Property(name).PropertyType, map.EffectiveSorts(query));
    }

    /// <summary>Validate and lower an entity query without reflection-based property discovery.</summary>
    public static CompiledQuery ForEntity(QuerySpec query, IEntityMetadata<T> metadata)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(metadata);
        return Compile(query, name => metadata.Member(name).ValueType, EffectiveSorts(query, metadata));
    }

    internal static IReadOnlyList<Sort> EffectiveSorts(QuerySpec query, IEntityMetadata<T> metadata)
    {
        var sorts = (query.Sorts ?? []).ToList();
        sorts.AddRange(metadata.KeyMembers.Where(p => !sorts.Any(s => s.Property == p.Name)).Select(p => new Sort(p.Name)));
        return sorts;
    }

    private static PropertyInfo ProjectionProperty(string name) =>
        SqlProjection<T>.Properties.SingleOrDefault(p => p.Name == name) ??
        throw new ArgumentException($"Unknown projected property: {name}");

    private static bool Comparable(Type t) => t == typeof(int) || t == typeof(long) ||
        t == typeof(short) || t == typeof(byte) || t == typeof(float) || t == typeof(double) ||
        t == typeof(decimal) || t == typeof(DateTime) || t == typeof(DateOnly) ||
        t == typeof(TimeOnly) || t == typeof(DateTimeOffset);

    private static CompiledQuery Compile(QuerySpec query, Func<string, Type> propertyType, IReadOnlyList<Sort> sorts)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(query.Offset);
        if (query.Limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(query.Limit));
        if (!Enum.IsDefined(query.Match) || (query.Filters?.Count ?? 0) > 100 ||
            (query.Sorts?.Count ?? 0) > 20 || sorts.Count == 0)
            throw new ArgumentException("Invalid or oversized query; projection requires explicit ordering.");
        if (sorts.Select(s => s.Property).Distinct(StringComparer.Ordinal).Count() != sorts.Count)
            throw new ArgumentException("Duplicate sort.");
        foreach (var sort in sorts)
            if (propertyType(sort.Property) == typeof(byte[])) throw new NotSupportedException("Binary sorting.");
        int budget = 0;
        Criterion Normalize(Criterion node, int depth)
        {
            if (++budget > 400 || depth > 16) throw new ArgumentException("Criteria too large or deeply nested.");
            if (node is CriterionGroup group)
            {
                if (!Enum.IsDefined(group.Match) || group.Children is null || group.Children.Count is < 1 or > 100)
                    throw new ArgumentException("Invalid criteria group.");
                return new CriterionGroup(group.Match, group.Children.Select(c => Normalize(c, depth + 1)).ToArray());
            }
            if (node is not FilterCriterion { Filter: { } f }) throw new ArgumentException("Invalid criterion.");
            var declaredType = propertyType(f.Property);
            var t = Nullable.GetUnderlyingType(declaredType) ?? declaredType;
            bool nullable = !declaredType.IsValueType || Nullable.GetUnderlyingType(declaredType) is not null;
            if (!Enum.IsDefined(f.Operator)) throw new ArgumentException("Invalid filter operator.");
            if (t == typeof(byte[])) throw new NotSupportedException("Binary filters are not portable.");
            switch (f.Operator)
            {
                case FilterOperator.IsNull:
                case FilterOperator.IsNotNull:
                    if (f.Value is not null) throw new ArgumentException("Null check does not take a value.");
                    return Normalize(Criterion.Where(f.Property, null, f.Operator == FilterOperator.IsNull ? FilterOperator.Equal : FilterOperator.NotEqual), depth + 1);
                case FilterOperator.In:
                case FilterOperator.Between:
                    if (f.Value is not IEnumerable list || f.Value is string)
                        throw new ArgumentException("IN/BETWEEN require a value sequence.");
                    var values = list.Cast<object?>().Take(101).ToArray();
                    if (f.Operator == FilterOperator.In)
                    {
                        if (values.Length is < 1 or > 100) throw new ArgumentException("IN requires 1–100 values.");
                        return Normalize(Criterion.Any(values.Select(v => Criterion.Where(f.Property, v)).ToArray()), depth + 1);
                    }
                    if (values.Length != 2 || values.Any(v => v is null)) throw new ArgumentException("BETWEEN requires two non-null bounds.");
                    return Normalize(Criterion.All(Criterion.Where(f.Property, values[0], FilterOperator.GreaterOrEqual),
                        Criterion.Where(f.Property, values[1], FilterOperator.LessOrEqual)), depth + 1);
                case FilterOperator.Like:
                case FilterOperator.Contains:
                case FilterOperator.StartsWith:
                case FilterOperator.EndsWith:
                    if (t != typeof(string) || f.Value is not string text || (f.Operator != FilterOperator.Like && text.Length == 0))
                        throw new ArgumentException("Text search requires a string property and a pattern or nonempty literal.");
                    break;
                default:
                    if (f.Value is null && (!nullable || f.Operator is not (FilterOperator.Equal or FilterOperator.NotEqual)))
                        throw new ArgumentException($"Cannot compare {f.Property} to null with this operator.");
                    if (f.Value is not null && !t.IsInstanceOfType(f.Value))
                        throw new ArgumentException($"Filter {f.Property} requires {t.Name}.");
                    if (f.Operator is not (FilterOperator.Equal or FilterOperator.NotEqual) && !Comparable(t))
                        throw new NotSupportedException($"Ordering comparison is unsupported for {t.Name}.");
                    break;
            }
            return node;
        }
        var roots = new List<Criterion>();
        if (query.Filters is { Count: > 0 } filters)
            roots.Add(Normalize(new CriterionGroup(query.Match, filters.Select(f => (Criterion)new FilterCriterion(f)).ToArray()), 0));
        if (query.Criteria is { } criteria) roots.Add(Normalize(criteria, 0));
        if (query.Keyset is { } seek)
        {
            if (query.Offset != 0 || sorts.Count > 20) throw new ArgumentException("Keyset requires zero offset and at most 20 effective sorts.");
            foreach (var sort in sorts)
            {
                var t = propertyType(sort.Property);
                if (!Comparable(t) || t == typeof(float) || t == typeof(double))
                    throw new NotSupportedException("Keyset requires non-nullable numeric (non-floating-point) or date/time sort properties.");
            }
            if (seek.After is { } after)
            {
                if (after.Count != sorts.Count) throw new ArgumentException("Cursor must contain every effective sort value.");
                for (int i = 0; i < sorts.Count; i++)
                    if (after[i] is null || !propertyType(sorts[i].Property).IsInstanceOfType(after[i]))
                        throw new ArgumentException("Invalid cursor value type or null cursor value.");
                var alternatives = new List<Criterion>();
                for (int i = 0; i < sorts.Count; i++)
                {
                    var prefix = new List<Criterion>();
                    for (int j = 0; j < i; j++) prefix.Add(Criterion.Where(sorts[j].Property, after[j]));
                    prefix.Add(Criterion.Where(sorts[i].Property, after[i],
                        sorts[i].Descending ? FilterOperator.LessThan : FilterOperator.GreaterThan));
                    alternatives.Add(Criterion.All(prefix.ToArray()));
                }
                roots.Add(Normalize(Criterion.Any(alternatives.ToArray()), 0));
            }
        }
        return new(roots.Count == 0 ? null : Criterion.All(roots.ToArray()), sorts);
    }

    public static bool IsLiteralSearch(FilterOperator op) =>
        op is FilterOperator.Contains or FilterOperator.StartsWith or FilterOperator.EndsWith;

    public static string LiteralPattern(Filter filter, bool sqlServer)
    {
        if (!IsLiteralSearch(filter.Operator) || filter.Value is not string literal)
            throw new ArgumentException("Expected literal search.");
        string escaped = literal.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
        if (sqlServer) escaped = escaped.Replace("[", "![");
        return (filter.Operator == FilterOperator.StartsWith ? "" : "%") + escaped +
            (filter.Operator == FilterOperator.EndsWith ? "" : "%");
    }

    public static string Render(Criterion? predicate, Func<string, string> column,
        Func<object, string> bind, Func<string, PropertyInfo> property, bool sqlServer = false)
    {
        if (predicate is null) return "";
        if (predicate is CriterionGroup group)
            return "(" + string.Join(group.Match == FilterMatch.All ? " AND " : " OR ",
                group.Children.Select(c => Render(c, column, bind, property, sqlServer))) + ")";
        var f = ((FilterCriterion)predicate).Filter;
        var col = column(f.Property);
        if (f.Value is null) return col + (f.Operator == FilterOperator.NotEqual ? " IS NOT NULL" : " IS NULL");
        if (IsLiteralSearch(f.Operator)) return $"{col} LIKE {bind(LiteralPattern(f, sqlServer))} ESCAPE '!'";
        var op = f.Operator switch
        {
            FilterOperator.Equal => "=", FilterOperator.NotEqual => "<>", FilterOperator.GreaterThan => ">",
            FilterOperator.GreaterOrEqual => ">=", FilterOperator.LessThan => "<", FilterOperator.LessOrEqual => "<=",
            FilterOperator.Like => "LIKE", _ => throw new ArgumentException("Criterion was not normalized.")
        };
        var sql = $"{col} {op} {bind(f.Value)}";
        var type = property(f.Property).PropertyType;
        return f.Operator == FilterOperator.NotEqual && (!type.IsValueType || Nullable.GetUnderlyingType(type) is not null)
            ? $"({sql} OR {col} IS NULL)" : sql;
    }

    public static SqlQuerySpec Compose(SqlQuerySpec source, QuerySpec query, DatabaseProvider provider)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(query);
        if (!Enum.IsDefined(provider)) throw new ArgumentOutOfRangeException(nameof(provider));
        ValidateComposable(source.CommandText);
        var compiled = Compile(query, name => ProjectionProperty(name).PropertyType, query.Sorts ?? []);
        var parameters = source.Parameters.ToList();
        string Quote(string name) => provider switch
        {
            DatabaseProvider.SqlServer => "[" + name.Replace("]", "]]") + "]",
            DatabaseProvider.MySql => "`" + name.Replace("`", "``") + "`",
            _ => "\"" + name.Replace("\"", "\"\"") + "\""
        };
        string Bind(object value)
        {
            var name = $"qbe_{parameters.Count}";
            if (parameters.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("qbe_ is reserved for generated parameters.");
            parameters.Add(new(name, value));
            return (provider == DatabaseProvider.Oracle ? ":" : "@") + name;
        }
        string Column(string name) => "q." + Quote(ProjectionProperty(name).Name);
        var where = Render(compiled.Predicate, Column, Bind, ProjectionProperty, provider == DatabaseProvider.SqlServer);
        string order = string.Join(", ", compiled.Sorts.Select(s => Column(s.Property) + (s.Descending ? " DESC" : " ASC")));
        string limit = Bind(query.Limit);
        string paging = provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle
            ? $"OFFSET {(query.Keyset is null ? Bind(query.Offset) : "0")} ROWS FETCH NEXT {limit} ROWS ONLY"
            : $"LIMIT {limit}" + (query.Keyset is null ? $" OFFSET {Bind(query.Offset)}" : "");
        var columns = string.Join(", ", SqlProjection<T>.Properties.Select(p => Column(p.Name)));
        return new($"SELECT {columns} FROM (\n{source.CommandText}\n) q" +
            (where.Length == 0 ? "" : " WHERE " + where) + $" ORDER BY {order} {paging}", parameters, source.CommandTimeout);
    }

    private static void ValidateComposable(string sql)
    {
        // Conservative lexical scan, ignoring quoted identifiers, strings and comments.
        // Top-level CTE/order/paging are not portable inside derived tables.
        if (sql.Contains("qbe_", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("qbe_ is reserved for generated parameters.");
        int depth = 0;
        bool first = true;
        foreach (Match token in Regex.Matches(sql, @"--[^\r\n]*|/\*[\s\S]*?\*/|'(?:''|[^'])*'|""(?:""""|[^""])*""|\[(?:\]\]|[^\]])*\]|`(?:``|[^`])*`|[@:][A-Za-z_][A-Za-z0-9_]*|[A-Za-z_][A-Za-z0-9_]*|[()]"))
        {
            string word = token.Value.ToUpperInvariant();
            if (word == "(") { depth++; continue; }
            if (word == ")") { depth--; continue; }
            if (!char.IsAsciiLetter(word[0]) || depth != 0) continue;
            if (first && word != "SELECT") throw new ArgumentException("Composition requires a SELECT, not a CTE.");
            first = false;
            if (word is "ORDER" or "OFFSET" or "FETCH" or "LIMIT" or "FOR" or "OPTION" or "TOP")
                throw new ArgumentException("Compose an unordered, unpaged base SELECT.");
        }
    }
}
