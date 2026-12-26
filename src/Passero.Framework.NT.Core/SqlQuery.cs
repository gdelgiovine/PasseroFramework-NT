using System.Data;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;

namespace Passero.Framework.NT;

/// <summary>Input-only parameter; Name excludes the provider-specific marker (@ or :).</summary>
public sealed record SqlQueryParameter(string Name, object? Value, DbType? Type = null,
    int? Size = null, byte? Precision = null, byte? Scale = null)
{
    public override string ToString() => $"SqlQueryParameter {{ Name = {Name}, Type = {Type}, Value = [redacted] }}";
}

/// <summary>Developer-authored, single SELECT/CTE with separately bound values. Not a SQL sandbox.</summary>
public sealed class SqlQuerySpec
{
    private readonly SqlQueryParameter[] _parameters;
    public string CommandText { get; }
    public IReadOnlyList<SqlQueryParameter> Parameters => Array.AsReadOnly(_parameters.Select(Copy).ToArray());
    public int? CommandTimeout { get; }

    public SqlQuerySpec(string commandText, IEnumerable<SqlQueryParameter>? parameters = null, int? commandTimeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandText);
        if (commandTimeout is <= 0) throw new ArgumentOutOfRangeException(nameof(commandTimeout));
        CommandText = ValidateStatement(commandText);
        CommandTimeout = commandTimeout;
        _parameters = (parameters ?? []).Select(p => Copy(p ?? throw new ArgumentException("Null parameter."))).ToArray();
        if (_parameters.Length > 512 || _parameters.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != _parameters.Length)
            throw new ArgumentException("Too many or duplicate SQL parameters.", nameof(parameters));
        foreach (var p in _parameters)
        {
            if (string.IsNullOrEmpty(p.Name) || p.Name.Length > 128 ||
                !(char.IsAsciiLetter(p.Name[0]) || p.Name[0] == '_') ||
                p.Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
                throw new ArgumentException("Parameter names must be simple identifiers without a marker.", nameof(parameters));
            if ((p.Value is null or DBNull) && p.Type is null)
                throw new ArgumentException("A null parameter requires an explicit DbType.", nameof(parameters));
            if (p.Type is { } type && !Enum.IsDefined(type) || p.Size is <= 0 || p.Precision is 0 ||
                p.Precision is { } precision && p.Scale is { } scale && scale > precision)
                throw new ArgumentException("Invalid parameter facets.", nameof(parameters));
        }
    }

    private static SqlQueryParameter Copy(SqlQueryParameter p) =>
        p with { Value = p.Value is byte[] bytes ? bytes.ToArray() : p.Value is DBNull ? null : p.Value };

    public override string ToString() => $"SqlQuerySpec {{ ParameterCount = {_parameters.Length}, CommandTimeout = {CommandTimeout}, SQL = [redacted] }}";

    // Deliberately conservative, not a dialect parser or security boundary. SQL
    // must originate from trusted application code and DB rights remain authoritative.
    private static readonly HashSet<string> Disallowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "INSERT", "UPDATE", "DELETE", "MERGE", "UPSERT", "REPLACE", "DROP", "ALTER", "CREATE",
        "TRUNCATE", "GRANT", "REVOKE", "EXEC", "EXECUTE", "CALL", "DO", "INTO", "COMMIT",
        "ROLLBACK", "ATTACH", "DETACH", "COPY", "VACUUM", "PRAGMA", "SET"
    };
    private static string ValidateStatement(string sql)
    {
        var tokens = new List<string>();
        bool ended = false;
        int terminal = -1;
        for (int i = 0; i < sql.Length;)
        {
            char c = sql[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
            {
                i += 2; while (i < sql.Length && sql[i] != '\n' && sql[i] != '\r') i++;
                continue;
            }
            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*')
            {
                if (i + 2 < sql.Length && sql[i + 2] == '!') throw new ArgumentException("Executable SQL comments are not supported.");
                int close = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0 || sql.AsSpan(i + 2, close - i - 2).IndexOf("/*".AsSpan()) >= 0)
                    throw new ArgumentException("Unclosed or nested SQL comment.");
                i = close + 2; continue;
            }
            if (ended) throw new ArgumentException("One SQL statement is required.");
            if (c == ';') { ended = true; terminal = i++; continue; }
            if (c is '\'' or '"' or '[' or '`')
            {
                char close = c == '[' ? ']' : c;
                i++; bool closed = false;
                while (i < sql.Length)
                {
                    if (sql[i] == close)
                    {
                        if (i + 1 < sql.Length && sql[i + 1] == close) { i += 2; continue; }
                        i++; closed = true; break;
                    }
                    // Backslash escapes vary among dialects. Bind string values instead.
                    if (sql[i] == '\\' && c == '\'') throw new ArgumentException("Backslash escapes in SQL literals are not portable.");
                    i++;
                }
                if (!closed) throw new ArgumentException("Unclosed SQL literal or identifier.");
                continue;
            }
            if (c == '$') throw new ArgumentException("Dollar quoting/positional parameters are not supported; use named parameters.");
            if (c is '@' or ':')
            {
                i++;
                while (i < sql.Length && (char.IsAsciiLetterOrDigit(sql[i]) || sql[i] == '_')) i++;
                continue;
            }
            if (char.IsAsciiLetter(c) || c == '_')
            {
                int start = i++;
                while (i < sql.Length && (char.IsAsciiLetterOrDigit(sql[i]) || sql[i] == '_')) i++;
                var token = sql[start..i];
                if (Disallowed.Contains(token)) throw new ArgumentException("Only a SELECT/CTE query is supported.");
                tokens.Add(token);
                continue;
            }
            i++;
        }
        if (tokens.Count == 0 || !(tokens[0].Equals("SELECT", StringComparison.OrdinalIgnoreCase) ||
            tokens[0].Equals("WITH", StringComparison.OrdinalIgnoreCase)) ||
            !tokens.Any(t => t.Equals("SELECT", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A SELECT or SELECT CTE is required.");
        return (terminal >= 0 ? sql[..terminal] : sql).Trim();
    }
}

/// <summary>Independent read repository; does not require table metadata or a primary key.</summary>
public interface ISqlQueryRepository<T> where T : class, new()
{
    Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default);
}

public interface ISqlQueryRepositoryFactory
{
    ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new();
}

/// <summary>Custom SQL result columns use CLR property names, not physical table column names.</summary>
public static class SqlProjection<T> where T : class, new()
{
    public static IReadOnlyList<PropertyInfo> Properties { get; } = Array.AsReadOnly(typeof(T)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.GetMethod?.IsPublic == true && p.SetMethod?.IsPublic == true &&
            p.GetIndexParameters().Length == 0 && !p.IsDefined(typeof(NotMappedAttribute)))
        .ToArray());
}
