using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace Passero.Framework.NT;

/// <summary>Shared scalar POCO mapping and persistence invariants.</summary>
public sealed class EntityMap<T> where T : class, new()
{
    public static EntityMap<T> Instance { get; } = new();
    public string Table { get; }
    public string? Schema { get; }
    public IReadOnlyList<PropertyInfo> Properties { get; }
    public IReadOnlyList<PropertyInfo> Keys { get; }
    public PropertyInfo Key => Keys.Count == 1 ? Keys[0] : throw new InvalidOperationException("Use Keys for a composite key.");
    public PropertyInfo? Identity { get; }
    public PropertyInfo? Version { get; }
    public IReadOnlyList<PropertyInfo> Writable { get; }
    public IReadOnlyList<ModelField> Fields { get; }
    private readonly Dictionary<string, PropertyInfo> _byName;
    private readonly Dictionary<PropertyInfo, ModelField> _fields;
    private readonly PropertyInfo[] _cloneProperties;
    private EntityMap()
    {
        var table = typeof(T).GetCustomAttribute<TableAttribute>();
        Table = table?.Name ?? typeof(T).Name;
        Schema = table?.Schema;
        if (typeof(T).IsDefined(typeof(KeylessAttribute)))
            throw new NotSupportedException("Keyless entities are not editable repositories.");
        var publicProperties = typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetMethod?.IsPublic == true && p.SetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0).ToArray();
        Properties = Array.AsReadOnly(publicProperties.Where(p => !p.IsDefined(typeof(NotMappedAttribute))).ToArray());
        _cloneProperties = publicProperties.Where(p => IsScalar(p.PropertyType)).ToArray();
        if (Properties.Any(p => !IsScalar(p.PropertyType)))
            throw new NotSupportedException("Map only scalar properties; mark navigation properties [NotMapped].");
        _byName = Properties.ToDictionary(p => p.Name, StringComparer.Ordinal);
        var primary = typeof(T).GetCustomAttribute<PrimaryKeyAttribute>();
        var keys = primary is not null ? primary.PropertyNames.Select(Property).ToArray() :
            Properties.Where(p => p.IsDefined(typeof(KeyAttribute)))
                .OrderBy(p => p.GetCustomAttribute<ColumnAttribute>()?.Order ?? -1)
                .ThenBy(p => p.Name, StringComparer.Ordinal).ToArray();
        if (keys.Length == 0)
        {
            var convention = Properties.FirstOrDefault(p => p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)) ??
                Properties.FirstOrDefault(p => p.Name.Equals(typeof(T).Name + "Id", StringComparison.OrdinalIgnoreCase));
            if (convention is not null) keys = [convention];
        }
        Keys = Array.AsReadOnly(keys);
        if (Keys.Count == 0 || Keys.Distinct().Count() != Keys.Count)
            throw new InvalidOperationException("A unique primary key definition is required.");
        if (Keys.Any(p => Nullable.GetUnderlyingType(p.PropertyType) is not null || p.PropertyType == typeof(byte[])))
            throw new NotSupportedException("Nullable or binary keys are not supported.");
        var generated = Properties.Where(p => p.GetCustomAttribute<DatabaseGeneratedAttribute>() is
            { DatabaseGeneratedOption: not DatabaseGeneratedOption.None }).ToArray();
        if (generated.Length > 0)
        {
            if (generated.Length != 1 || Keys.Count != 1 || generated[0] != Key ||
                generated[0].GetCustomAttribute<DatabaseGeneratedAttribute>()!.DatabaseGeneratedOption != DatabaseGeneratedOption.Identity ||
                (Key.PropertyType != typeof(int) && Key.PropertyType != typeof(long)))
                throw new NotSupportedException("Only a single Int32/Int64 identity primary key is supported.");
            if (Properties.Count == 1) throw new NotSupportedException("Identity-only tables are not supported.");
            Identity = Key;
        }
        var versions = Properties.Where(p => p.IsDefined(typeof(ConcurrencyCheckAttribute))).ToArray();
        if (Properties.Any(p => p.IsDefined(typeof(TimestampAttribute))) || versions.Length > 1 ||
            versions.Any(p => Keys.Contains(p) || p.PropertyType != typeof(long)))
            throw new NotSupportedException("Use one non-key Int64 [ConcurrencyCheck] as a managed optimistic version.");
        Version = versions.SingleOrDefault();
        if (Properties.Select(Column).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Properties.Count)
            throw new InvalidOperationException("Duplicate mapped column names.");
        Writable = Array.AsReadOnly(Properties.Where(p => !Keys.Contains(p)).ToArray());
        var nullability = new NullabilityInfoContext();
        Fields = Array.AsReadOnly(Properties.Select(p => ModelField.Create(p, Column(p), nullability, Keys.Contains(p))).ToArray());
        _fields = Fields.ToDictionary(f => f.Property);
    }
    private static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
            type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset) ||
            type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan) || type == typeof(byte[]);
    }
    public string Column(PropertyInfo p) => p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name;
    public PropertyInfo Property(string name) => _byName.TryGetValue(name, out var p) ? p
        : throw new ArgumentException($"Unknown mapped property: {name}", nameof(name));
    public ModelField Field(PropertyInfo p) => _fields[p];
    public T Clone(T item)
    {
        var result = new T();
        foreach (var p in _cloneProperties)
        {
            var value = p.GetValue(item);
            p.SetValue(result, value is byte[] bytes ? bytes.ToArray() : value);
        }
        return result;
    }
    public bool Equal(T a, T b) => Properties.All(p => ValuesEqual(p.GetValue(a), p.GetValue(b)));
    public static bool ValuesEqual(object? a, object? b) =>
        a is byte[] x && b is byte[] y ? x.AsSpan().SequenceEqual(y) : Equals(a, b);
    public IReadOnlyList<Sort> EffectiveSorts(QuerySpec query)
    {
        var sorts = (query.Sorts ?? []).ToList();
        sorts.AddRange(Keys.Where(p => !sorts.Any(s => s.Property == p.Name)).Select(p => new Sort(p.Name)));
        return sorts;
    }
    public void ValidateQuery(QuerySpec query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(query.Offset);
        if (query.Limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(query.Limit));
        if (!Enum.IsDefined(query.Match) || (query.Filters?.Count ?? 0) > 100 || (query.Sorts?.Count ?? 0) > 20)
            throw new ArgumentException("Invalid or oversized query.");
        foreach (var sort in query.Sorts ?? [])
        {
            if (Property(sort.Property).PropertyType == typeof(byte[])) throw new NotSupportedException("Binary sorting.");
        }
        if (query.Sorts is { } sorts && sorts.Select(s => s.Property).Distinct(StringComparer.Ordinal).Count() != sorts.Count)
            throw new ArgumentException("Duplicate sort.");
        foreach (var filter in query.Filters ?? [])
        {
            var p = Property(filter.Property);
            var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (!Enum.IsDefined(filter.Operator)) throw new ArgumentException("Invalid filter operator.");
            if (filter.Value is null && (filter.Operator is not (FilterOperator.Equal or FilterOperator.NotEqual) ||
                p.PropertyType.IsValueType && Nullable.GetUnderlyingType(p.PropertyType) is null))
                throw new ArgumentException($"Cannot compare {p.Name} to null with this operator.");
            if (filter.Value is not null && !type.IsInstanceOfType(filter.Value))
                throw new ArgumentException($"Filter {p.Name} requires {type.Name}.");
            if (type == typeof(byte[])) throw new NotSupportedException("Binary filters are not portable.");
            if (filter.Operator is not (FilterOperator.Equal or FilterOperator.NotEqual) &&
                !(type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) ||
                  type == typeof(float) || type == typeof(double) || type == typeof(decimal) ||
                  type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(DateTimeOffset)))
                throw new NotSupportedException($"Ordering comparison is unsupported for {type.Name}.");
        }
    }
    public Change<T> PrepareChange(Change<T> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        ValidateChange(change);
        var copy = new Change<T>(change.Kind, Clone(change.Item), change.Original is null ? null : Clone(change.Original));
        if (Version is not null && copy.Kind != ChangeKind.Delete)
        {
            var next = copy.Kind == ChangeKind.Insert ? 1L : checked((long)Version.GetValue(copy.Original!)! + 1);
            Version.SetValue(copy.Item, next);
        }
        return copy;
    }
    public IReadOnlyList<ValidationResult> ValidateModel(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(item, new ValidationContext(item), errors, true);
        foreach (var field in Fields)
        {
            var value = field.Property.GetValue(item);
            if (value is null && field.Required && !errors.Any(e => e.MemberNames.Contains(field.Property.Name)))
                errors.Add(new ValidationResult($"{field.Property.Name} is required.", [field.Property.Name]));
            if (value is decimal number && field.Precision is { } precision &&
                !ModelField.FitsDecimal(number, precision, field.Scale))
                errors.Add(new ValidationResult($"{field.Property.Name} exceeds precision {precision}, scale {field.Scale?.ToString() ?? "unspecified"}.",
                    [field.Property.Name]));
        }
        return errors.AsReadOnly();
    }

    public void ValidateChange(Change<T> change)
    {
        if (!Enum.IsDefined(change.Kind)) throw new ArgumentOutOfRangeException(nameof(change.Kind));
        foreach (var key in Keys)
        {
            var value = key.GetValue(change.Item);
            if (value is null || value is string s && string.IsNullOrWhiteSpace(s))
                throw new ValidationException("A primary key is required.");
            if (key == Identity && change.Kind == ChangeKind.Insert &&
                !Equals(value, Activator.CreateInstance(key.PropertyType)))
                throw new ValidationException("An identity key must be unset on insert.");
            if (change.Original is not null && change.Kind != ChangeKind.Insert && !ValuesEqual(value, key.GetValue(change.Original)))
                throw new InvalidOperationException("Primary keys cannot be edited.");
        }
        if (change.Kind == ChangeKind.Update && (change.Original is null || Writable.Count == 0))
            throw new InvalidOperationException("Update requires an original snapshot and writable columns.");
        if (Version is not null)
        {
            long current = (long)Version.GetValue(change.Item)!;
            if (change.Kind == ChangeKind.Insert && current != 0)
                throw new ValidationException("Managed version must be zero on insert.");
            if (change.Kind != ChangeKind.Insert && (change.Original is null ||
                current <= 0 || current != (long)Version.GetValue(change.Original)!))
                throw new InvalidOperationException("Managed version is read-only and requires the original snapshot.");
        }
        if (change.Kind != ChangeKind.Delete)
        {
            var errors = ValidateModel(change.Item);
            if (errors.Count != 0) throw new ModelValidationException(errors);
        }
    }
}
