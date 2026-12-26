namespace Passero.Framework.NT.Dapper;

public sealed class SqlDialect(DatabaseProvider provider)
{
    public string Quote(string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        return provider switch
        {
            DatabaseProvider.SqlServer => "[" + identifier.Replace("]", "]]") + "]",
            DatabaseProvider.MySql => "`" + identifier.Replace("`", "``") + "`",
            _ => "\"" + identifier.Replace("\"", "\"\"") + "\""
        };
    }
    public string Parameter(string name) => (provider == DatabaseProvider.Oracle ? ":" : "@") + name;
    public string Paging => provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle
        ? $"OFFSET {Parameter("offset")} ROWS FETCH NEXT {Parameter("limit")} ROWS ONLY"
        : $"LIMIT {Parameter("limit")} OFFSET {Parameter("offset")}";
}
