using System.Globalization;

namespace Passero.Framework.NT;

/// <summary>Culture-explicit scalar conversion for application data and editors, without reflection-based object mapping.</summary>
public static class ScalarConversion
{
    public static bool IsNumeric(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        type = Nullable.GetUnderlyingType(type) ?? type;
        return !type.IsEnum && Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.SByte or
            TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    }

    /// <summary>Null/DBNull are accepted only for nullable/reference destinations.
    /// Empty text becomes null for nullable non-string destinations only when requested.
    /// Default culture is invariant; enum names/numeric values follow Enum.Parse semantics.</summary>
    public static object? ConvertTo(object? value, Type destination, CultureInfo? culture = null, bool emptyTextAsNull = false)
    {
        ArgumentNullException.ThrowIfNull(destination);
        culture ??= CultureInfo.InvariantCulture;
        var underlying = Nullable.GetUnderlyingType(destination);
        var target = underlying ?? destination;
        if (!IsScalar(target)) throw new NotSupportedException($"Unsupported scalar destination: {target.Name}.");
        if (value is null or DBNull || emptyTextAsNull && underlying is not null && value is string blank && string.IsNullOrWhiteSpace(blank))
        {
            if (underlying is not null || !destination.IsValueType) return null;
            throw new InvalidCastException("Null cannot be converted to a non-nullable value.");
        }
        if (target.IsInstanceOfType(value))
        {
            if (value is float single && !float.IsFinite(single) || value is double dbl && !double.IsFinite(dbl))
                throw new OverflowException("Non-finite numeric result.");
            return value is byte[] bytes ? bytes.ToArray() : value;
        }
        if (!IsScalar(value.GetType())) throw new InvalidCastException("Source must be a scalar value.");
        if (target.IsEnum)
        {
            if (value is string text) return Enum.Parse(target, text, ignoreCase: true);
            var integral = Enum.GetUnderlyingType(target);
            return Enum.ToObject(target, ConvertTo(value, integral, culture)!);
        }
        if (target == typeof(string))
            return value is byte[] binary ? System.Convert.ToBase64String(binary) :
                value is IFormattable formattable ? formattable.ToString(null, culture) : value.ToString();
        if (value is string literal)
        {
            if (target == typeof(Guid)) return Guid.Parse(literal);
            if (target == typeof(DateOnly)) return DateOnly.Parse(literal, culture);
            if (target == typeof(TimeOnly)) return TimeOnly.Parse(literal, culture);
            if (target == typeof(DateTimeOffset)) return DateTimeOffset.Parse(literal, culture);
            if (target == typeof(TimeSpan)) return TimeSpan.Parse(literal, culture);
            if (target == typeof(byte[])) return System.Convert.FromBase64String(literal);
        }
        if (target == typeof(DateOnly) && value is DateTime date) return DateOnly.FromDateTime(date);
        if (target == typeof(TimeOnly) && value is DateTime time) return TimeOnly.FromDateTime(time);
        // BCL ChangeType rounds fractional values on integer conversion; reject that silent loss.
        if (IsIntegral(target) && (value switch
        {
            decimal number => number != decimal.Truncate(number),
            double number => number != Math.Truncate(number),
            float number => number != MathF.Truncate(number),
            _ => false
        })) throw new InvalidCastException("Fractional value cannot be converted to an integer.");
        var result = System.Convert.ChangeType(value, target, culture);
        if (result is float f && !float.IsFinite(f) || result is double d && !double.IsFinite(d))
            throw new OverflowException("Non-finite numeric result.");
        return result;
    }

    public static T? ConvertTo<T>(object? value, CultureInfo? culture = null, bool emptyTextAsNull = false) =>
        (T?)ConvertTo(value, typeof(T), culture, emptyTextAsNull);

    public static bool TryConvertTo<T>(object? value, out T? converted, CultureInfo? culture = null, bool emptyTextAsNull = false)
    {
        try { converted = ConvertTo<T>(value, culture, emptyTextAsNull); return true; }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException or ArgumentException or NotSupportedException)
        { converted = default; return false; }
    }

    internal static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsEnum || IsNumeric(type) || type == typeof(string) || type == typeof(bool) || type == typeof(char) ||
            type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset) ||
            type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan) || type == typeof(byte[]);
    }

    private static bool IsIntegral(Type type) => Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.SByte or
        TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;
}

/// <summary>Typed value/caption pairs suitable for lookup lists and data binding.</summary>
public sealed record ChoiceItem<T>(T Value, string Caption)
{
    public override string ToString() => Caption;
}

public static class ChoiceList
{
    /// <summary>One entry per distinct declared value. Supply a caption delegate for application localization.</summary>
    public static IReadOnlyList<ChoiceItem<TEnum>> FromEnum<TEnum>(Func<TEnum, string>? caption = null) where TEnum : struct, Enum =>
        FromValues(Enum.GetValues<TEnum>().Distinct(), caption ?? (value => value.ToString()));

    public static IReadOnlyList<ChoiceItem<T>> FromValues<T>(IEnumerable<T> values, Func<T, string> caption)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(caption);
        return Array.AsReadOnly(values.Select(value => new ChoiceItem<T>(value,
            caption(value) ?? throw new InvalidOperationException("Caption cannot be null."))).ToArray());
    }

    public static IReadOnlyList<ChoiceItem<bool>> Boolean(string trueCaption = "True", string falseCaption = "False")
    {
        ArgumentNullException.ThrowIfNull(trueCaption);
        ArgumentNullException.ThrowIfNull(falseCaption);
        return Array.AsReadOnly(new ChoiceItem<bool>[] { new(true, trueCaption), new(false, falseCaption) });
    }
}
