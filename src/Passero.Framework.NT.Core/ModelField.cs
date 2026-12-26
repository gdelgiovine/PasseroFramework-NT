using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace Passero.Framework.NT;

/// <summary>Database and validation facets derived from standard .NET and EF Core attributes.</summary>
public sealed record ModelField(PropertyInfo Property, string Column, bool Required, int? MaxLength,
    int? Precision, int? Scale, bool? Unicode, bool IsKey,
    bool IsComputed = false, bool IsIdentity = false, bool IsConcurrencyToken = false)
{
    public bool IsReadOnly => IsComputed || IsIdentity || IsConcurrencyToken;

    internal static ModelField Create(PropertyInfo property, string column, NullabilityInfoContext nullability, bool key)
    {
        var maxLength = property.GetCustomAttribute<MaxLengthAttribute>()?.Length;
        var stringLength = property.GetCustomAttribute<StringLengthAttribute>()?.MaximumLength;
        var max = new[] { maxLength, stringLength }.Where(n => n is >= 0).Min();
        var precision = property.GetCustomAttribute<PrecisionAttribute>();
        if (precision is not null && (precision.Precision <= 0 || precision.Precision > byte.MaxValue ||
            precision.Scale < 0 || precision.Scale > precision.Precision))
            throw new InvalidOperationException($"Invalid precision on {property.Name}.");
        var generated = property.GetCustomAttribute<DatabaseGeneratedAttribute>()?.DatabaseGeneratedOption;
        bool timestamp = property.IsDefined(typeof(TimestampAttribute));
        bool required = key || timestamp || property.IsDefined(typeof(RequiredAttribute)) ||
            property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) is null ||
            !property.PropertyType.IsValueType && nullability.Create(property).ReadState == NullabilityState.NotNull;
        return new(property, column, required, max, precision?.Precision, precision?.Scale,
            property.GetCustomAttribute<UnicodeAttribute>()?.IsUnicode, key,
            timestamp || generated == DatabaseGeneratedOption.Computed,
            generated == DatabaseGeneratedOption.Identity,
            timestamp || property.IsDefined(typeof(ConcurrencyCheckAttribute)));
    }

    internal static bool FitsDecimal(decimal value, int precision, int? scale)
    {
        // Count significant and fractional digits exactly; ignore insignificant trailing zeros.
        var bits = decimal.GetBits(value);
        int fraction = (bits[3] >> 16) & 0xFF;
        BigInteger magnitude = ((BigInteger)(uint)bits[2] << 64) |
            ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        while (fraction > 0 && magnitude % 10 == 0) { magnitude /= 10; fraction--; }
        int digits = magnitude.IsZero ? 0 : magnitude.ToString(CultureInfo.InvariantCulture).Length;
        int integerDigits = Math.Max(0, digits - fraction);
        return scale is { } s ? fraction <= s && integerDigits <= precision - s
            : Math.Max(digits, fraction) <= precision;
    }
}

public sealed class ModelValidationException(IReadOnlyList<ValidationResult> errors)
    : ValidationException(string.Join("; ", errors.Select(e => e.ErrorMessage)))
{
    public IReadOnlyList<ValidationResult> Errors { get; } = errors.ToArray();
}
