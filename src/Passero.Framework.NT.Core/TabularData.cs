using System.Data;
using System.Globalization;

namespace Passero.Framework.NT;

/// <summary>Explicit projection column. The accessor is supplied by the caller or NT metadata.</summary>
public sealed class TabularColumn<T>
{
    public TabularColumn(string name, Type valueType, Func<T, object?> getValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(valueType);
        if (!ScalarConversion.IsScalar(valueType)) throw new NotSupportedException("Tabular columns require scalar values.");
        Name = name;
        ValueType = valueType;
        GetValue = getValue ?? throw new ArgumentNullException(nameof(getValue));
    }
    public string Name { get; }
    public Type ValueType { get; }
    public Func<T, object?> GetValue { get; }

    public static TabularColumn<T> Create<TValue>(string name, Func<T, TValue> getValue)
    {
        ArgumentNullException.ThrowIfNull(getValue);
        return new(name, typeof(TValue), item => getValue(item));
    }

    internal object? Read(T row)
    {
        object? value = GetValue(row);
        var type = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        if (value is null or DBNull)
        {
            if (ValueType.IsValueType && Nullable.GetUnderlyingType(ValueType) is null)
                throw new InvalidCastException($"Null in non-nullable column '{Name}'.");
            return null;
        }
        if (!type.IsInstanceOfType(value)) throw new InvalidCastException($"Invalid value type in column '{Name}'.");
        return value;
    }
}

/// <summary>Transforms already-authorized caller-owned data; never queries a repository.</summary>
public static class TabularData
{
    /// <summary>Mapped model columns in metadata or explicit member order, using CLR member names by default.</summary>
    public static IReadOnlyList<TabularColumn<T>> EntityColumns<T>(IEnumerable<string>? members = null,
        bool useMappedNames = false, IEntityMetadata<T>? metadata = null) where T : class, new()
    {
        metadata ??= EntityRuntime<T>.Resolve();
        var selected = members is null ? metadata.Members : members.Select(metadata.Member).ToArray();
        return Array.AsReadOnly(Validate(selected.Select(m =>
            new TabularColumn<T>(useMappedNames ? m.Column : m.Name, m.ValueType, m.GetValue))));
    }

    /// <summary>Materialize a detachable DataTable. Enum columns use their underlying integral type;
    /// nullable types become nullable DataColumns, and binary data is copied.</summary>
    public static DataTable ToDataTable<T>(IEnumerable<T> rows, IEnumerable<TabularColumn<T>> columns,
        string tableName = "", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var fields = Validate(columns);
        cancellationToken.ThrowIfCancellationRequested();
        var table = new DataTable(tableName) { Locale = CultureInfo.InvariantCulture };
        try
        {
            foreach (var field in fields)
            {
                var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
                var column = table.Columns.Add(field.Name, type.IsEnum ? Enum.GetUnderlyingType(type) : type);
                column.AllowDBNull = !field.ValueType.IsValueType || Nullable.GetUnderlyingType(field.ValueType) is not null;
            }
            foreach (var item in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var values = fields.Select(field =>
                {
                    var value = field.Read(item);
                    if (value is null) return DBNull.Value;
                    if (value is byte[] bytes) return (object)bytes.ToArray();
                    return value.GetType().IsEnum ? System.Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()), CultureInfo.InvariantCulture) : value;
                }).ToArray();
                table.Rows.Add(values);
            }
            cancellationToken.ThrowIfCancellationRequested();
            return table;
        }
        catch { table.Dispose(); throw; }
    }

    /// <summary>Stream CSV to a caller-owned writer. An exception/cancellation can leave partial output.
    /// Cells and headers are quoted and untrusted text is protected from spreadsheet formula prefixes.</summary>
    public static async Task WriteCsvAsync<T>(TextWriter writer, IEnumerable<T> rows,
        IEnumerable<TabularColumn<T>> columns, char delimiter = ',', CultureInfo? culture = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(rows);
        ValidateDelimiter(delimiter);
        var fields = Validate(columns);
        culture ??= CultureInfo.InvariantCulture;
        await WriteRowAsync(writer, fields.Select(field => (object?)field.Name), delimiter, culture, cancellationToken).ConfigureAwait(false);
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WriteRowAsync(writer, fields.Select(field => field.Read(row)), delimiter, culture, cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Stream an existing DataTable using its declared column order.</summary>
    public static async Task WriteCsvAsync(TextWriter writer, DataTable table, char delimiter = ',',
        CultureInfo? culture = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(table);
        ValidateDelimiter(delimiter);
        var columns = table.Columns.Cast<DataColumn>().ToArray();
        if (columns.Length == 0 || columns.Any(c => !ScalarConversion.IsScalar(c.DataType)))
            throw new ArgumentException("Supply nonempty scalar columns.", nameof(table));
        culture ??= CultureInfo.InvariantCulture;
        await WriteRowAsync(writer, columns.Select(c => (object?)c.ColumnName), delimiter, culture, cancellationToken).ConfigureAwait(false);
        foreach (DataRow row in table.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (row.RowState != DataRowState.Deleted)
                await WriteRowAsync(writer, columns.Select(c => row.IsNull(c) ? null : row[c]), delimiter, culture, cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    private static TabularColumn<T>[] Validate<T>(IEnumerable<TabularColumn<T>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var result = columns.ToArray();
        if (result.Length == 0 || result.Any(c => c is null) ||
            result.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != result.Length)
            throw new ArgumentException("Supply nonempty, uniquely named columns.", nameof(columns));
        return result;
    }

    private static void ValidateDelimiter(char delimiter)
    {
        if (char.IsControl(delimiter) || delimiter == '"' || char.IsSurrogate(delimiter))
            throw new ArgumentOutOfRangeException(nameof(delimiter));
    }

    private static async Task WriteRowAsync(TextWriter writer, IEnumerable<object?> cells, char delimiter,
        CultureInfo culture, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        bool first = true;
        foreach (var value in cells)
        {
            ct.ThrowIfCancellationRequested();
            if (!first) await writer.WriteAsync(delimiter).ConfigureAwait(false);
            first = false;
            var text = value switch
            {
                null or DBNull => "",
                byte[] bytes => System.Convert.ToBase64String(bytes),
                DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
                DateTimeOffset offset => offset.ToString("O", CultureInfo.InvariantCulture),
                DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
                TimeSpan span => span.ToString("c", CultureInfo.InvariantCulture),
                IFormattable formattable => formattable.ToString(null, culture),
                _ => value.ToString() ?? ""
            };
            // Prevent formula evaluation for text, including leading control/whitespace and fullwidth variants.
            if (value is string or char or byte[] && (text.FirstOrDefault() is '\t' or '\r' or '\n' ||
                text.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠'))
                text = "'" + text;
            var escaped = "\"" + text.Replace("\"", "\"\"") + "\"";
            await writer.WriteAsync(escaped.AsMemory(), ct).ConfigureAwait(false);
        }
        await writer.WriteAsync("\r\n".AsMemory(), ct).ConfigureAwait(false);
    }
}
