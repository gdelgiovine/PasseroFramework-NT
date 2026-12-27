using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Reflection;

namespace Passero.Framework.NT;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GenerateEntityMetadataAttribute : Attribute { }

public interface IEntityRuntime<T> : IEntityMetadata<T> where T : class, new()
{
    T Clone(T item);
    bool Equal(T first, T second);
    IReadOnlyList<string> ChangedMembers(T first, T second);
    IReadOnlyList<ValidationResult> ValidateModel(T item);
}

public static class EntityRuntime<T> where T : class, new()
{
    private static IEntityRuntime<T>? _generated;

    public static void RegisterGenerated(IEntityRuntime<T> metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        if (Interlocked.CompareExchange(ref _generated, metadata, null) is not null)
            throw new InvalidOperationException($"Generated metadata already registered for {typeof(T)}.");
    }

    public static IEntityRuntime<T> GetGenerated() => Volatile.Read(ref _generated)
        ?? throw new InvalidOperationException($"No generated metadata registered for {typeof(T)}.");

    public static bool TryGetGenerated(out IEntityRuntime<T>? metadata)
    {
        metadata = AppContext.TryGetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", out var disabled) && disabled
            ? null : Volatile.Read(ref _generated);
        return metadata is not null;
    }

    public static IEntityRuntime<T> Resolve() => TryGetGenerated(out var metadata) ? metadata! : EntityMap<T>.Instance;
}

public abstract class GeneratedMember<T> : IEntityMember<T> where T : class, new()
{
    protected GeneratedMember(string name, string column, bool mapped, bool required, int? maxLength,
        int? precision, int? scale, bool? unicode, bool key, bool computed, bool identity, bool concurrency,
        ValidationAttribute[] validation)
    {
        Name = name; Column = column; Mapped = mapped; Required = required; MaxLength = maxLength;
        Precision = precision; Scale = scale; Unicode = unicode; IsKey = key; IsComputed = computed;
        IsIdentity = identity; IsConcurrencyToken = concurrency; Validation = Array.AsReadOnly(validation.ToArray());
    }
    public string Name { get; }
    public string Column { get; }
    public bool Mapped { get; }
    public bool Required { get; }
    public int? MaxLength { get; }
    public int? Precision { get; }
    public int? Scale { get; }
    public bool? Unicode { get; }
    public bool IsKey { get; }
    public bool IsComputed { get; }
    public bool IsIdentity { get; }
    public bool IsConcurrencyToken { get; }
    internal IReadOnlyList<ValidationAttribute> Validation { get; }
    public abstract Type ValueType { get; }
    public abstract object? GetValue(T item);
    public abstract void SetValue(T item, object? value);
    internal abstract void Copy(T from, T to);
    internal abstract bool Same(T first, T second);
}

public sealed class GeneratedMember<T, TValue>(string name, string column, bool mapped, bool required,
    int? maxLength, int? precision, int? scale, bool? unicode, bool key, bool computed, bool identity,
    bool concurrency, ValidationAttribute[] validation, Func<T, TValue> get, Action<T, TValue> set)
    : GeneratedMember<T>(name, column, mapped, required, maxLength, precision, scale, unicode, key, computed,
        identity, concurrency, validation) where T : class, new()
{
    public override Type ValueType => typeof(TValue);
    private TValue GetTyped(T item)
    {
        try { return get(item); }
        catch (Exception e) { throw new TargetInvocationException(e); }
    }
    private void SetTyped(T item, TValue value)
    {
        try { set(item, value); }
        catch (Exception e) { throw new TargetInvocationException(e); }
    }
    public override object? GetValue(T item) => GetTyped(item);
    public override void SetValue(T item, object? value) => SetTyped(item, (TValue)value!);
    internal override void Copy(T from, T to)
    {
        var value = GetTyped(from);
        if (typeof(TValue) == typeof(byte[]) && value is byte[] bytes)
            value = (TValue)(object)bytes.ToArray();
        SetTyped(to, value);
    }
    internal override bool Same(T first, T second)
    {
        var a = GetTyped(first); var b = GetTyped(second);
        return typeof(TValue) == typeof(byte[]) && a is byte[] x && b is byte[] y
            ? x.AsSpan().SequenceEqual(y) : EqualityComparer<TValue>.Default.Equals(a, b);
    }
}

public sealed class GeneratedEntityRuntime<T> : IEntityRuntime<T> where T : class, new()
{
    private readonly GeneratedMember<T>[] _all;
    private readonly GeneratedMember<T>[] _mapped;
    private readonly Dictionary<string, IEntityMember<T>> _byName;
    public GeneratedEntityRuntime(string table, string? schema, GeneratedMember<T>[] members, string[] keys)
    {
        Table = table; Schema = schema;
        _all = members.ToArray();
        _mapped = _all.Where(x => x.Mapped).ToArray();
        Members = Array.AsReadOnly<IEntityMember<T>>(_mapped);
        _byName = Members.ToDictionary(m => m.Name, StringComparer.Ordinal);
        KeyMembers = Array.AsReadOnly(keys.Select(Member).ToArray());
    }
    public string Table { get; }
    public string? Schema { get; }
    public IReadOnlyList<IEntityMember<T>> Members { get; }
    public IReadOnlyList<IEntityMember<T>> KeyMembers { get; }
    public IEntityMember<T> Member(string name) => _byName.TryGetValue(name, out var member) ? member
        : throw new ArgumentException($"Unknown mapped property: {name}", nameof(name));
    public T Clone(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var copy = new T();
        foreach (var member in _all) member.Copy(item, copy);
        return copy;
    }
    public bool Equal(T first, T second)
    {
        foreach (var member in _mapped)
            if (!member.Same(first, second)) return false;
        return true;
    }
    public IReadOnlyList<string> ChangedMembers(T first, T second)
    {
        List<string>? changed = null;
        foreach (var member in _mapped)
            if (!member.Same(first, second)) (changed ??= []).Add(member.Name);
        return changed is null ? [] : changed.AsReadOnly();
    }

    public IReadOnlyList<ValidationResult> ValidateModel(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var errors = new List<ValidationResult>();
        foreach (var member in _all)
        {
            if (member.IsComputed) continue;
            var value = member.GetValue(item);
            // DataAnnotations evaluates Required first and skips the other rules if it fails.
            var required = member.Validation.OfType<RequiredAttribute>().FirstOrDefault();
            if (required is not null && !required.IsValid(value))
                errors.Add(new ValidationResult(required.FormatErrorMessage(member.Name), [member.Name]));
            else
                foreach (var rule in member.Validation)
                    if (rule is not RequiredAttribute && !rule.IsValid(value))
                        errors.Add(new ValidationResult(rule.FormatErrorMessage(member.Name), [member.Name]));
        }
        foreach (var member in _mapped)
        {
            if (member.IsComputed) continue;
            var value = member.GetValue(item);
            if (value is null && member.Required && !errors.Any(e => e.MemberNames.Contains(member.Name)))
                errors.Add(new ValidationResult($"{member.Name} is required.", [member.Name]));
            if (value is decimal number && member.Precision is { } precision &&
                !ModelField.FitsDecimal(number, precision, member.Scale))
                errors.Add(new ValidationResult($"{member.Name} exceeds precision {precision}, scale {member.Scale?.ToString() ?? "unspecified"}.", [member.Name]));
        }
        return errors.AsReadOnly();
    }
}
