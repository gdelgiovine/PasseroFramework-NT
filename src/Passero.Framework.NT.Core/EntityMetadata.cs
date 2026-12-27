using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

namespace Passero.Framework.NT;

/// <summary>Mapped scalar metadata independent of PropertyInfo in the public contract.</summary>
public interface IEntityMetadata<T> where T : class, new()
{
    string Table { get; }
    string? Schema { get; }
    IReadOnlyList<IEntityMember<T>> Members { get; }
    IReadOnlyList<IEntityMember<T>> KeyMembers { get; }
    IEntityMember<T> Member(string name);
}

public interface IEntityMember<T> where T : class, new()
{
    string Name { get; }
    Type ValueType { get; }
    string Column { get; }
    bool Required { get; }
    int? MaxLength { get; }
    int? Precision { get; }
    int? Scale { get; }
    bool? Unicode { get; }
    bool IsKey { get; }
    bool IsComputed { get; }
    bool IsIdentity { get; }
    bool IsConcurrencyToken { get; }
    object? GetValue(T item);
    void SetValue(T item, object? value);
}

internal sealed record PropertyAnnotations(string Column, int ColumnOrder, bool Key,
    DatabaseGeneratedOption? Generated, bool Timestamp, bool ConcurrencyCheck)
{
    internal static PropertyAnnotations Read(PropertyInfo property)
    {
        var column = property.GetCustomAttribute<ColumnAttribute>();
        return new(column?.Name ?? property.Name, column?.Order ?? -1,
            property.IsDefined(typeof(KeyAttribute)),
            property.GetCustomAttribute<DatabaseGeneratedAttribute>()?.DatabaseGeneratedOption,
            property.IsDefined(typeof(TimestampAttribute)),
            property.IsDefined(typeof(ConcurrencyCheckAttribute)));
    }
}

internal sealed class PropertyAccessor<T> where T : class, new()
{
    private readonly PropertyInfo _property;
    private readonly Func<T, object?>? _get;
    private readonly Action<T, object?>? _set;
    private readonly Type _valueType;
    private readonly bool _allowsNull;

    internal PropertyAccessor(PropertyInfo property)
    {
        _property = property;
        var underlying = Nullable.GetUnderlyingType(property.PropertyType);
        _valueType = underlying ?? property.PropertyType;
        _allowsNull = underlying is not null || !property.PropertyType.IsValueType;
        if (!RuntimeFeature.IsDynamicCodeSupported || !RuntimeFeature.IsDynamicCodeCompiled ||
            AppContext.TryGetSwitch("Passero.Framework.NT.DisableCompiledAccessors", out var disabled) && disabled)
            return;

        try
        {
            var item = Expression.Parameter(typeof(T), "item");
            var value = Expression.Parameter(typeof(object), "value");
            _get = Expression.Lambda<Func<T, object?>>(
                Expression.Convert(Expression.Call(item, property.GetMethod!), typeof(object)), item).Compile();
            _set = Expression.Lambda<Action<T, object?>>(
                Expression.Call(item, property.SetMethod!, Expression.Convert(value, property.PropertyType)), item, value).Compile();
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or MemberAccessException)
        {
            _get = null;
            _set = null;
        }
    }

    internal bool IsCompiled => _get is not null && _set is not null;

    internal object? GetValue(T item)
    {
        if (_get is null || item is null) return _property.GetValue(item);
        try { return _get(item); }
        catch (Exception e) { throw new TargetInvocationException(e); }
    }

    internal void SetValue(T item, object? value)
    {
        // Preserve the reflection binder for exceptional/coercion cases.
        if (_set is null || item is null || (value is null ? !_allowsNull : !_valueType.IsInstanceOfType(value)))
        {
            _property.SetValue(item, value);
            return;
        }
        try { _set(item, value); }
        catch (Exception e) { throw new TargetInvocationException(e); }
    }
}

internal sealed class EntityMember<T>(ModelField modelField, PropertyAccessor<T> accessor) : IEntityMember<T> where T : class, new()
{
    public string Name { get; } = modelField.Property.Name;
    public Type ValueType { get; } = modelField.Property.PropertyType;
    public string Column => modelField.Column;
    public bool Required => modelField.Required;
    public int? MaxLength => modelField.MaxLength;
    public int? Precision => modelField.Precision;
    public int? Scale => modelField.Scale;
    public bool? Unicode => modelField.Unicode;
    public bool IsKey => modelField.IsKey;
    public bool IsComputed => modelField.IsComputed;
    public bool IsIdentity => modelField.IsIdentity;
    public bool IsConcurrencyToken => modelField.IsConcurrencyToken;
    public object? GetValue(T item) => accessor.GetValue(item);
    public void SetValue(T item, object? value) => accessor.SetValue(item, value);
}
