using System.Globalization;
using System.Text;

namespace Passero.Framework.NT;

/// <summary>Administrative permissions are independent of repository row/member permissions.</summary>
public enum SchemaOperation { Probe, CreateSchema, CreateTable }

public sealed record SchemaRequest(DatabaseProvider Provider, SchemaOperation Operation,
    string? Schema, string? Table, Type? ModelType);

/// <summary>One immutable, provider-specific, create-only DDL statement. Planning never opens a connection.</summary>
public sealed class SchemaPlan
{
    internal SchemaPlan(SchemaRequest request, string statement, IEnumerable<string> warnings)
    {
        Request = request;
        Statement = statement;
        Warnings = Array.AsReadOnly(warnings.ToArray());
    }

    public SchemaRequest Request { get; }
    public string Statement { get; }
    public IReadOnlyList<string> Warnings { get; }
}

/// <summary>Plans initial tables from NT metadata, not arbitrary SQL or EF migration internals.</summary>
public static class SchemaPlanner
{
    /// <summary>Plan a namespace on SQL Server, PostgreSQL or MySQL (where a schema is a database).
    /// Oracle users and SQLite attached databases have different lifecycles and are not created here.</summary>
    public static SchemaPlan CreateSchema(DatabaseProvider provider, string schema)
    {
        ValidateProvider(provider);
        if (provider is DatabaseProvider.Oracle or DatabaseProvider.Sqlite)
            throw new NotSupportedException("This provider requires separately provisioned users or attached databases.");
        var name = Quote(provider, schema);
        return new(new(provider, SchemaOperation.CreateSchema, schema, null, null), "CREATE SCHEMA " + name, []);
    }

    public static SchemaPlan CreateTable<T>(DatabaseProvider provider) where T : class, new() =>
        CreateTable(provider, EntityRuntime<T>.Resolve());

    /// <summary>Explicit metadata also supports generated/AOT callers. A schema must already exist.
    /// No IF NOT EXISTS: an existing object is not proof of schema compatibility.</summary>
    public static SchemaPlan CreateTable<T>(DatabaseProvider provider, IEntityMetadata<T> metadata) where T : class, new()
    {
        ValidateProvider(provider);
        ArgumentNullException.ThrowIfNull(metadata);
        var members = metadata.Members.ToArray();
        var keys = metadata.KeyMembers.ToArray();
        if (members.Length == 0 || keys.Length == 0 || members.Any(m => m is null) || keys.Any(k => k is null) ||
            members.Select(m => m.Name).Distinct(StringComparer.Ordinal).Count() != members.Length ||
            members.Select(m => m.Column).Distinct(StringComparer.OrdinalIgnoreCase).Count() != members.Length ||
            keys.Select(k => k.Name).Distinct(StringComparer.Ordinal).Count() != keys.Length ||
            keys.Any(k => !members.Any(m => ReferenceEquals(m, k))) ||
            members.Any(m => m.IsKey != keys.Any(k => ReferenceEquals(k, m))))
            throw new ArgumentException("Invalid entity members or primary key metadata.", nameof(metadata));
        var identities = members.Where(m => m.IsIdentity).ToArray();
        if (identities.Length > 1 || identities.Any(m => keys.Length != 1 || !ReferenceEquals(keys[0], m) ||
            m.IsComputed || m.ValueType != typeof(int) && m.ValueType != typeof(long)))
            throw new NotSupportedException("Only a single Int32/Int64 identity primary key is supported.");
        if (keys.Any(m => m.IsComputed || Nullable.GetUnderlyingType(m.ValueType) is not null || m.ValueType == typeof(byte[])))
            throw new NotSupportedException("Computed, nullable and binary primary keys are not supported.");
        if (members.All(m => m.IsComputed || m.IsIdentity))
            throw new NotSupportedException("At least one application-assigned column is required.");
        var table = Quote(provider, metadata.Table);
        if (metadata.Schema is { } schema) table = Quote(provider, schema) + "." + table;
        var warnings = new List<string>();
        var definitions = new List<string>();
        foreach (var member in members)
        {
            var name = Quote(provider, member.Column);
            if (member.MaxLength is <= 0 ||
                member.Precision is { } precision && (precision <= 0 || member.Scale is < 0 || member.Scale > precision) ||
                member.Scale is not null && member.Precision is null)
                throw new ArgumentException($"Invalid facets for {member.Name}.", nameof(metadata));
            if (member.IsComputed)
            {
                if (provider == DatabaseProvider.SqlServer && member.IsConcurrencyToken && member.ValueType == typeof(byte[]))
                {
                    definitions.Add(name + " ROWVERSION NOT NULL");
                    continue;
                }
                throw new NotSupportedException($"Computed column '{member.Name}' needs an explicit provider-specific expression or trigger.");
            }
            if (member.IsConcurrencyToken && (member.ValueType != typeof(long) || member.IsIdentity || member.IsKey))
                throw new NotSupportedException("Only a non-key managed Int64 concurrency column is supported.");
            if (member.IsIdentity && provider == DatabaseProvider.Sqlite)
            {
                definitions.Add(name + " INTEGER PRIMARY KEY AUTOINCREMENT");
                continue;
            }

            var type = StoreType(provider, member, warnings);
            var generated = member.IsIdentity ? provider switch
            {
                DatabaseProvider.SqlServer => " IDENTITY(1,1)",
                DatabaseProvider.Oracle => " GENERATED BY DEFAULT AS IDENTITY",
                DatabaseProvider.MySql => "",
                DatabaseProvider.PostgreSql => " GENERATED BY DEFAULT AS IDENTITY",
                _ => throw new ArgumentOutOfRangeException(nameof(provider))
            } : "";
            definitions.Add(name + " " + type + generated + (member.Required || member.IsKey ? " NOT NULL" : " NULL") +
                (member.IsIdentity && provider == DatabaseProvider.MySql ? " AUTO_INCREMENT" : ""));
        }
        if (provider != DatabaseProvider.Sqlite || identities.Length == 0)
            definitions.Add("PRIMARY KEY (" + string.Join(", ", keys.Select(k => Quote(provider, k.Column))) + ")");
        var request = new SchemaRequest(provider, SchemaOperation.CreateTable, metadata.Schema, metadata.Table, typeof(T));
        return new(request, "CREATE TABLE " + table + " (" + string.Join(", ", definitions) + ")", warnings);
    }

    private static string StoreType<T>(DatabaseProvider provider, IEntityMember<T> member, List<string> warnings) where T : class, new()
    {
        var type = Nullable.GetUnderlyingType(member.ValueType) ?? member.ValueType;
        if (type.IsEnum) type = Enum.GetUnderlyingType(type);
        var p = provider;
        if (type == typeof(string))
        {
            int? length = member.MaxLength;
            if (p == DatabaseProvider.Sqlite)
            {
                if (length.HasValue) warnings.Add($"{member.Name}: SQLite does not enforce the declared string length.");
                return "TEXT";
            }
            if (member.IsKey && length is null && p != DatabaseProvider.PostgreSql)
                throw new NotSupportedException($"String key '{member.Name}' needs a finite MaxLength for this provider.");
            var unicode = member.Unicode != false;
            if (length is null) return p switch
            {
                DatabaseProvider.SqlServer => unicode ? "NVARCHAR(MAX)" : "VARCHAR(MAX)",
                DatabaseProvider.Oracle => unicode ? "NCLOB" : "CLOB",
                DatabaseProvider.MySql => "LONGTEXT",
                _ => "TEXT"
            };
            var cap = p switch
            {
                DatabaseProvider.SqlServer => unicode ? 4000 : 8000,
                DatabaseProvider.Oracle => unicode ? 2000 : 4000,
                DatabaseProvider.MySql => 16383,
                _ => 10485760
            };
            // Conservative single-column key limits; DB catalog/charset and composite index
            // limits must still be reviewed by the administrator before executing a plan.
            if (member.IsKey && p == DatabaseProvider.SqlServer) cap = unicode ? 450 : 900;
            if (member.IsKey && p == DatabaseProvider.MySql) cap = 191;
            if (length > cap) throw new NotSupportedException($"String length of '{member.Name}' exceeds the portable {p} mapping.");
            return p switch
            {
                DatabaseProvider.SqlServer => Sized(unicode ? "NVARCHAR" : "VARCHAR", length.Value),
                DatabaseProvider.Oracle => unicode ? Sized("NVARCHAR2", length.Value) : "VARCHAR2(" + N(length.Value) + " CHAR)",
                _ => Sized("VARCHAR", length.Value)
            };
        }
        if (type == typeof(byte[]))
        {
            if (member.MaxLength is { } length)
            {
                if (p == DatabaseProvider.SqlServer && length <= 8000) return Sized("VARBINARY", length);
                if (p == DatabaseProvider.Oracle && length <= 2000) return Sized("RAW", length);
                if (p == DatabaseProvider.MySql && length <= 65535) return Sized("VARBINARY", length);
                if (p is DatabaseProvider.SqlServer or DatabaseProvider.Oracle or DatabaseProvider.MySql)
                    throw new NotSupportedException($"Binary length of '{member.Name}' exceeds the portable {p} mapping.");
                warnings.Add($"{member.Name}: {p} does not enforce the declared binary length.");
            }
            return p switch { DatabaseProvider.SqlServer => "VARBINARY(MAX)", DatabaseProvider.PostgreSql => "BYTEA", DatabaseProvider.MySql => "LONGBLOB", _ => "BLOB" };
        }
        if (type == typeof(decimal))
        {
            int precision = member.Precision ?? 18, scale = member.Scale ?? (member.Precision is null ? 2 : 0);
            if (scale > precision || precision > 38 || p == DatabaseProvider.MySql && scale > 30)
                throw new NotSupportedException($"Unsupported decimal precision/scale for '{member.Name}'.");
            if (member.Precision is null) warnings.Add($"{member.Name}: decimal defaults to precision 18, scale 2.");
            if (p == DatabaseProvider.Sqlite)
            {
                warnings.Add($"{member.Name}: SQLite decimal uses TEXT for lossless storage; database precision/ordering differs.");
                return "TEXT";
            }
            return (p == DatabaseProvider.Oracle ? "NUMBER" : "DECIMAL") + "(" + N(precision) + "," + N(scale) + ")";
        }
        if (type == typeof(bool)) return p switch
        {
            DatabaseProvider.SqlServer => "BIT", DatabaseProvider.Oracle => "NUMBER(1)",
            DatabaseProvider.MySql => "BOOLEAN", DatabaseProvider.PostgreSql => "BOOLEAN", _ => "INTEGER"
        };
        if (type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(int) || type == typeof(long))
        {
            int digits = type == typeof(byte) || type == typeof(sbyte) ? 3 : type == typeof(short) ? 5 : type == typeof(int) ? 10 : 19;
            if (p == DatabaseProvider.Sqlite) return "INTEGER";
            if (p == DatabaseProvider.Oracle) return Sized("NUMBER", digits);
            if (type == typeof(byte) && p == DatabaseProvider.SqlServer) return "TINYINT";
            return digits <= 5 ? "SMALLINT" : digits == 10 ? "INTEGER" : "BIGINT";
        }
        if (type == typeof(float) || type == typeof(double))
            return p switch
            {
                DatabaseProvider.SqlServer => type == typeof(float) ? "REAL" : "FLOAT(53)",
                DatabaseProvider.Oracle => type == typeof(float) ? "BINARY_FLOAT" : "BINARY_DOUBLE",
                DatabaseProvider.PostgreSql => type == typeof(float) ? "REAL" : "DOUBLE PRECISION",
                DatabaseProvider.MySql => type == typeof(float) ? "FLOAT" : "DOUBLE",
                _ => "REAL"
            };
        if (type == typeof(Guid)) return p switch
        {
            DatabaseProvider.SqlServer => "UNIQUEIDENTIFIER", DatabaseProvider.PostgreSql => "UUID",
            DatabaseProvider.Oracle => "RAW(16)", DatabaseProvider.MySql => "CHAR(36)", _ => "TEXT"
        };
        if (type == typeof(DateTime)) return p switch
        {
            DatabaseProvider.SqlServer => "DATETIME2(7)", DatabaseProvider.PostgreSql => "TIMESTAMP WITH TIME ZONE",
            DatabaseProvider.Oracle => "TIMESTAMP(7)", DatabaseProvider.MySql => "DATETIME(6)", _ => "TEXT"
        };
        if (type == typeof(DateOnly)) return p == DatabaseProvider.Sqlite ? "TEXT" : "DATE";
        if (type == typeof(DateTimeOffset) && p != DatabaseProvider.MySql) return p switch
        {
            DatabaseProvider.SqlServer => "DATETIMEOFFSET(7)", DatabaseProvider.Oracle => "TIMESTAMP WITH TIME ZONE",
            DatabaseProvider.PostgreSql => "TIMESTAMP WITH TIME ZONE", _ => "TEXT"
        };
        if (type == typeof(TimeOnly) && p != DatabaseProvider.Oracle) return p switch
        {
            DatabaseProvider.SqlServer => "TIME(7)", DatabaseProvider.MySql => "TIME(6)",
            DatabaseProvider.PostgreSql => "TIME WITHOUT TIME ZONE", _ => "TEXT"
        };
        throw new NotSupportedException($"No portable {p} storage mapping for '{member.Name}' ({type.Name}).");
    }

    private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Sized(string type, int length) => type + "(" + N(length) + ")";
    private static void ValidateProvider(DatabaseProvider provider)
    {
        if (!Enum.IsDefined(provider)) throw new ArgumentOutOfRangeException(nameof(provider));
    }

    private static string Quote(DatabaseProvider provider, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Any(char.IsControl) ||
            provider == DatabaseProvider.SqlServer && name.Length > 128 ||
            provider == DatabaseProvider.MySql && (name.Length > 64 || name.EndsWith(' ')) ||
            provider == DatabaseProvider.Oracle && (Encoding.UTF8.GetByteCount(name) > 128 || name.Contains('"')) ||
            provider == DatabaseProvider.PostgreSql && Encoding.UTF8.GetByteCount(name) > 63)
            throw new ArgumentException("Invalid provider identifier.", nameof(name));
        return provider switch
        {
            DatabaseProvider.SqlServer => "[" + name.Replace("]", "]]") + "]",
            DatabaseProvider.MySql => "`" + name.Replace("`", "``") + "`",
            _ => "\"" + name.Replace("\"", "\"\"") + "\""
        };
    }
}
