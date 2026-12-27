using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace Passero.Framework.NT;

/// <summary>Shared scalar POCO mapping and persistence invariants.</summary>
public sealed class EntityMap<T> : IEntityRuntime<T> where T : class, new()
{
    public static EntityMap<T> Instance { get; } = new();
    public string Table { get; }
    public string? Schema { get; }
    public IReadOnlyList<PropertyInfo> Properties { get; }
    public IReadOnlyList<PropertyInfo> Keys { get; }
    public PropertyInfo Key => Keys.Count == 1 ? Keys[0] : throw new InvalidOperationException("Use Keys for a composite key.");
    public PropertyInfo? Identity { get; }
    public PropertyInfo? Version { get; }
    public PropertyInfo? Timestamp { get; }
    public PropertyInfo? ConcurrencyToken => Version ?? Timestamp;
    public IReadOnlyList<PropertyInfo> Computed { get; }
    public IReadOnlyList<PropertyInfo> Insertable { get; }
    public IReadOnlyList<PropertyInfo> Writable { get; }
    public bool RequiresRefresh => Computed.Count != 0;
    public IReadOnlyList<ModelField> Fields { get; }
    private readonly Dictionary<string, PropertyInfo> _byName;
    private readonly Dictionary<PropertyInfo, ModelField> _fields;
    public IReadOnlyList<IEntityMember<T>> Members { get; }
    public IReadOnlyList<IEntityMember<T>> KeyMembers { get; }
    private readonly Dictionary<string, IEntityMember<T>> _members;
    private readonly Dictionary<PropertyInfo, PropertyAnnotations> _annotations;
    private readonly Dictionary<PropertyInfo, PropertyAccessor<T>> _accessors;
    private readonly PropertyAccessor<T>[] _cloneAccessors;
    private readonly PropertyAccessor<T>[] _mappedAccessors;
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
        var cloneProperties = publicProperties.Where(p => IsScalar(p.PropertyType)).ToArray();
        _accessors = cloneProperties.ToDictionary(p => p, p => new PropertyAccessor<T>(p));
        _cloneAccessors = cloneProperties.Select(p => _accessors[p]).ToArray();
        if (Properties.Any(p => !IsScalar(p.PropertyType)))
            throw new NotSupportedException("Map only scalar properties; mark navigation properties [NotMapped].");
        _byName = Properties.ToDictionary(p => p.Name, StringComparer.Ordinal);
        _annotations = Properties.ToDictionary(p => p, PropertyAnnotations.Read);
        _mappedAccessors = Properties.Select(p => _accessors[p]).ToArray();
        var primary = typeof(T).GetCustomAttribute<PrimaryKeyAttribute>();
        var keys = primary is not null ? primary.PropertyNames.Select(Property).ToArray() :
            Properties.Where(p => _annotations[p].Key)
                .OrderBy(p => _annotations[p].ColumnOrder)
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
        var computed = Properties.Where(p => _annotations[p].Generated
            == DatabaseGeneratedOption.Computed || _annotations[p].Timestamp).ToArray();
        if (computed.Any(Keys.Contains)) throw new NotSupportedException("Computed primary keys are not supported.");
        Computed = Array.AsReadOnly(computed);
        var identities = Properties.Where(p => _annotations[p].Generated
            == DatabaseGeneratedOption.Identity).ToArray();
        if (identities.Length > 0)
        {
            if (identities.Length != 1 || Keys.Count != 1 || identities[0] != Key ||
                (Key.PropertyType != typeof(int) && Key.PropertyType != typeof(long)))
                throw new NotSupportedException("Only a single Int32/Int64 identity primary key is supported.");
            Identity = Key;
        }
        var timestamps = Properties.Where(p => _annotations[p].Timestamp).ToArray();
        if (timestamps.Length > 1 || timestamps.Any(p => Keys.Contains(p) || p.PropertyType != typeof(byte[]) ||
            _annotations[p].Generated is { } generated && generated != DatabaseGeneratedOption.Computed))
            throw new NotSupportedException("Use one non-key byte[] [Timestamp] generated by the database.");
        Timestamp = timestamps.SingleOrDefault();
        var versions = Properties.Where(p => _annotations[p].ConcurrencyCheck && p != Timestamp).ToArray();
        if (versions.Length > 1 || versions.Any(p => Keys.Contains(p) || Computed.Contains(p) || p.PropertyType != typeof(long)) ||
            versions.Length != 0 && Timestamp is not null)
            throw new NotSupportedException("Use either one managed Int64 [ConcurrencyCheck] or one database-generated byte[] [Timestamp].");
        Version = versions.SingleOrDefault();
        if (Properties.Select(Column).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Properties.Count)
            throw new InvalidOperationException("Duplicate mapped column names.");
        Insertable = Array.AsReadOnly(Properties.Where(p => p != Identity && !Computed.Contains(p)).ToArray());
        if (Insertable.Count == 0) throw new NotSupportedException("At least one insertable column is required.");
        Writable = Array.AsReadOnly(Insertable.Where(p => !Keys.Contains(p)).ToArray());
        var nullability = new NullabilityInfoContext();
        Fields = Array.AsReadOnly(Properties.Select(p => ModelField.Create(p, _annotations[p], nullability, Keys.Contains(p))).ToArray());
        _fields = Fields.ToDictionary(f => f.Property);
        Members = Array.AsReadOnly(Fields.Select(f => (IEntityMember<T>)new EntityMember<T>(f, _accessors[f.Property])).ToArray());
        _members = Members.ToDictionary(m => m.Name, StringComparer.Ordinal);
        KeyMembers = Array.AsReadOnly(Keys.Select(p => _members[p.Name]).ToArray());
    }
    private static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
            type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset) ||
            type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan) || type == typeof(byte[]);
    }
    public string Column(PropertyInfo p) => _annotations.TryGetValue(p, out var metadata) ? metadata.Column
        : p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name;
    public IEntityMember<T> Member(string name) => _members.TryGetValue(name, out var member) ? member
        : throw new ArgumentException($"Unknown mapped property: {name}", nameof(name));
    public object? GetValue(PropertyInfo property, T item) => _accessors[property].GetValue(item);
    public void SetValue(PropertyInfo property, T item, object? value) => _accessors[property].SetValue(item, value);
    public PropertyInfo Property(string name) => _byName.TryGetValue(name, out var p) ? p
        : throw new ArgumentException($"Unknown mapped property: {name}", nameof(name));
    public ModelField Field(PropertyInfo p) => _fields[p];
    public T Clone(T item)
    {
        if (EntityRuntime<T>.TryGetGenerated(out var generated)) return generated!.Clone(item);
        var result = new T();
        foreach (var p in _cloneAccessors)
        {
            var value = p.GetValue(item);
            p.SetValue(result, value is byte[] bytes ? bytes.ToArray() : value);
        }
        return result;
    }
    public bool Equal(T a, T b)
    {
        if (EntityRuntime<T>.TryGetGenerated(out var generated)) return generated!.Equal(a, b);
        foreach (var accessor in _mappedAccessors)
            if (!ValuesEqual(accessor.GetValue(a), accessor.GetValue(b))) return false;
        return true;
    }
    public IReadOnlyList<string> ChangedMembers(T first, T second) =>
        EntityRuntime<T>.TryGetGenerated(out var generated) ? generated!.ChangedMembers(first, second) :
            Properties.Where(p => !ValuesEqual(GetValue(p, first), GetValue(p, second))).Select(p => p.Name).ToArray();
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
        if (query.UsesAdvancedCriteria) { _ = QueryCompiler<T>.ForEntity(query); return; }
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
    public bool HasKeyChange(Change<T> change) => change.Kind == ChangeKind.Update && change.Original is not null &&
        Keys.Any(p => !ValuesEqual(GetValue(p, change.Item), GetValue(p, change.Original)));

    // Preserve the usual non-key update path; only changed application-assigned keys enter SET.
    public IReadOnlyList<PropertyInfo> UpdateProperties(Change<T> change)
    {
        if (change.UpdateMode != UpdateMode.ChangedColumns)
            return Insertable.Where(p => !Keys.Contains(p) || change.Original is not null &&
                !ValuesEqual(GetValue(p, change.Item), GetValue(p, change.Original))).ToArray();
        if (change.Original is null) return [];
        var changed = ChangedMembers(change.Original, change.Item).ToHashSet(StringComparer.Ordinal);
        // A managed version alone is never a user edit. Include it only for a real UPDATE.
        var writable = Insertable.Where(p => p != Version && changed.Contains(p.Name)).ToArray();
        if (writable.Length == 0 || Version is null) return writable;
        return Insertable.Where(p => p == Version || changed.Contains(p.Name)).ToArray();
    }

    /// <summary>Merge a database row into a detached item, preserving NotMapped state.</summary>
    public void ApplyPersistedValues(T item, T persisted, Change<T> change)
    {
        ApplyGeneratedValues(item, persisted, change);
        if (change.UpdateMode != UpdateMode.ChangedColumns) return;
        foreach (var p in Properties)
        {
            if (Computed.Contains(p)) continue;
            var value = GetValue(p, persisted);
            SetValue(p, item, value is byte[] bytes ? bytes.ToArray() : value);
        }
    }

    public Change<T> PrepareChange(Change<T> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        ValidateChange(change);
        var copy = change with { Item = Clone(change.Item), Original = change.Original is null ? null : Clone(change.Original) };
        if (Version is not null && copy.Kind != ChangeKind.Delete)
        {
            var next = copy.Kind == ChangeKind.Insert ? 1L : checked((long)GetValue(Version, copy.Original!)! + 1);
            SetValue(Version, copy.Item, next);
        }
        return copy;
    }
    public IReadOnlyList<ValidationResult> ValidateModel(T item)
    {
        if (EntityRuntime<T>.TryGetGenerated(out var generated)) return generated!.ValidateModel(item);
        ArgumentNullException.ThrowIfNull(item);
        var errors = new List<ValidationResult>();
        if (Computed.Count == 0)
            Validator.TryValidateObject(item, new ValidationContext(item), errors, true);
        else
        {
            // Generated fields may legitimately be unset before a write. Validate remaining properties
            // and then type-level rules, preserving standard DataAnnotations behavior.
            foreach (var descriptor in System.ComponentModel.TypeDescriptor.GetProperties(item).Cast<System.ComponentModel.PropertyDescriptor>())
            {
                if (Computed.Any(p => p.Name == descriptor.Name)) continue;
                var context = new ValidationContext(item) { MemberName = descriptor.Name };
                Validator.TryValidateProperty(descriptor.GetValue(item), context, errors);
            }
            if (errors.Count == 0)
            {
                var context = new ValidationContext(item);
                Validator.TryValidateValue(item, context, errors,
                    System.ComponentModel.TypeDescriptor.GetAttributes(item).OfType<ValidationAttribute>());
                if (errors.Count == 0 && item is IValidatableObject validatable)
                    errors.AddRange(validatable.Validate(context).Where(e => e != ValidationResult.Success));
            }
        }
        foreach (var field in Fields)
        {
            if (Computed.Contains(field.Property)) continue;
            var value = GetValue(field.Property, item);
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
        if (!Enum.IsDefined(change.UpdateMode) || change.Kind != ChangeKind.Update && change.UpdateMode != UpdateMode.AllWritable)
            throw new ArgumentException("Changed-column mode is available only for UPDATE.", nameof(change));
        foreach (var key in Keys)
        {
            var value = GetValue(key, change.Item);
            if (value is null || value is string s && string.IsNullOrWhiteSpace(s))
                throw new ValidationException("A primary key is required.");
            if (key == Identity && change.Kind == ChangeKind.Insert &&
                !Equals(value, key.PropertyType == typeof(int) ? (object)0 : 0L))
                throw new ValidationException("An identity key must be unset on insert.");
            if (change.Original is not null && change.Kind != ChangeKind.Insert)
            {
                var originalKey = GetValue(key, change.Original);
                if (originalKey is null || originalKey is string originalText && string.IsNullOrWhiteSpace(originalText))
                    throw new ValidationException("An original primary key is required.");
                if (!ValuesEqual(value, originalKey) && (key == Identity || change.Kind == ChangeKind.Delete))
                    throw new InvalidOperationException("Identity keys cannot be edited; delete requires matching original keys.");
            }
        }
        if (change.Kind == ChangeKind.Update && (change.Original is null || UpdateProperties(change).Count == 0))
            throw new InvalidOperationException("Update requires an original snapshot and writable columns.");
        if (Version is not null)
        {
            long current = (long)GetValue(Version, change.Item)!;
            if (change.Kind == ChangeKind.Insert && current != 0)
                throw new ValidationException("Managed version must be zero on insert.");
            if (change.Kind != ChangeKind.Insert && (change.Original is null ||
                current <= 0 || current != (long)GetValue(Version, change.Original)!))
                throw new InvalidOperationException("Managed version is read-only and requires the original snapshot.");
        }
        if (Timestamp is { } timestamp)
        {
            var current = GetValue(timestamp, change.Item) as byte[];
            if (change.Kind == ChangeKind.Insert && current is { Length: > 0 })
                throw new ValidationException("Database-generated timestamp must be unset on insert.");
            if (change.Kind != ChangeKind.Insert && (change.Original is null ||
                current is not { Length: > 0 } || !ValuesEqual(current, GetValue(timestamp, change.Original))))
                throw new InvalidOperationException("Timestamp is read-only and requires the original snapshot.");
        }
        if (change.Kind == ChangeKind.Update && change.Original is not null &&
            Computed.Any(p => !ValuesEqual(GetValue(p, change.Item), GetValue(p, change.Original))))
            throw new InvalidOperationException("Computed columns cannot be edited.");
        if (change.Kind != ChangeKind.Delete)
        {
            var errors = ValidateModel(change.Item);
            if (errors.Count != 0) throw new ModelValidationException(errors);
        }
    }
    public void ApplyGeneratedValues(T item, T persisted, Change<T> change)
    {
        if (Timestamp is { } token)
        {
            var value = GetValue(token, persisted) as byte[];
            if (value is not { Length: > 0 } ||
                change.Kind == ChangeKind.Update && ValuesEqual(value, GetValue(token, change.Original!)))
                throw new InvalidOperationException("The database did not generate a new timestamp. Check the column or trigger configuration.");
        }
        foreach (var p in Computed)
        {
            var value = GetValue(p, persisted);
            if (value is null && Field(p).Required)
                throw new InvalidOperationException($"Database did not generate required column {p.Name}.");
            SetValue(p, item, value is byte[] bytes ? bytes.ToArray() : value);
        }
    }

}
