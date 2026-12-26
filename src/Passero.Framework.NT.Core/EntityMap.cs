using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;

namespace Passero.Framework.NT;

/// <summary>Shared, scalar POCO mapping. One explicit, application-assigned key.</summary>
public sealed class EntityMap<T> where T : class, new()
{
    public static EntityMap<T> Instance { get; } = new();
    public string Table { get; }
    public string? Schema { get; }
    public IReadOnlyList<PropertyInfo> Properties { get; }
    public PropertyInfo Key { get; }
    public IReadOnlyList<PropertyInfo> Writable { get; }
    private EntityMap()
    {
        var table = typeof(T).GetCustomAttribute<TableAttribute>();
        Table = table?.Name ?? typeof(T).Name;
        Schema = table?.Schema;
        Properties = Array.AsReadOnly(typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetMethod?.IsPublic == true && p.SetMethod?.IsPublic == true &&
                p.GetIndexParameters().Length == 0 && !p.IsDefined(typeof(NotMappedAttribute))).ToArray());
        if (Properties.Any(p => !IsScalar(p.PropertyType)))
            throw new NotSupportedException("Map only scalar properties; mark navigation properties [NotMapped].");
        Key = Properties.Single(p => p.IsDefined(typeof(KeyAttribute)));
        if (Properties.Any(p => p.GetCustomAttribute<DatabaseGeneratedAttribute>() is { DatabaseGeneratedOption: not DatabaseGeneratedOption.None }))
            throw new NotSupportedException("Generated columns are not supported by the shared contract.");
        if (Properties.Any(p => p.IsDefined(typeof(ConcurrencyCheckAttribute)) || p.IsDefined(typeof(TimestampAttribute))))
            throw new NotSupportedException("Concurrency tokens are not supported by the shared contract.");
        if (Properties.Select(Column).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Properties.Count)
            throw new InvalidOperationException("Duplicate mapped column names.");
        Writable = Array.AsReadOnly(Properties.Where(p => p != Key).ToArray());
    }
    private static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
            type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset) ||
            type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan) || type == typeof(byte[]);
    }
    public string Column(PropertyInfo p) => p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name;
    public PropertyInfo Property(string name) => Properties.SingleOrDefault(p => p.Name == name)
        ?? throw new ArgumentException($"Unknown mapped property: {name}", nameof(name));
    public T Clone(T item)
    {
        var result = new T();
        foreach (var p in Properties)
            p.SetValue(result, p.GetValue(item) is byte[] bytes ? bytes.ToArray() : p.GetValue(item));
        return result;
    }
    public bool Equal(T a, T b) => Properties.All(p => ValuesEqual(p.GetValue(a), p.GetValue(b)));
    private static bool ValuesEqual(object? a, object? b) =>
        a is byte[] x && b is byte[] y ? x.AsSpan().SequenceEqual(y) : Equals(a, b);
    public void ValidateQuery(QuerySpec query)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(query.Offset);
        if (query.Limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(query.Limit));
        foreach (var filter in query.Filters ?? [])
        {
            var p = Property(filter.Property);
            var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (filter.Value is null && p.PropertyType.IsValueType && Nullable.GetUnderlyingType(p.PropertyType) is null)
                throw new ArgumentException($"Cannot compare non-nullable {p.Name} to null.");
            if (filter.Value is not null && !type.IsInstanceOfType(filter.Value))
                throw new ArgumentException($"Filter {p.Name} requires {type.Name}.");
            if (type == typeof(byte[])) throw new NotSupportedException("Binary filters are not portable.");
        }
    }
    public void ValidateChange(Change<T> change)
    {
        if (!Enum.IsDefined(change.Kind)) throw new ArgumentOutOfRangeException(nameof(change.Kind));
        var key = Key.GetValue(change.Item);
        if (key is null || key is string s && string.IsNullOrWhiteSpace(s))
            throw new ValidationException("An application-assigned key is required.");
        if (change.Kind == ChangeKind.Update)
        {
            if (change.Original is null || !ValuesEqual(key, Key.GetValue(change.Original)))
                throw new InvalidOperationException("Primary keys cannot be edited.");
            if (Writable.Count == 0) throw new InvalidOperationException("No writable columns.");
        }
        if (change.Kind != ChangeKind.Delete)
            Validator.ValidateObject(change.Item, new ValidationContext(change.Item), true);
    }
}
