using Dapper;
using Microsoft.Data.Sqlite;

[module: DapperAot]

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var row = connection.QuerySingle<ProbeRow>("SELECT @Id AS Id, @Name AS Name", new { Id = 42, Name = "AOT" });
if (row.Id != 42 || row.Name != "AOT") throw new Exception("Dapper static query failed.");
Console.WriteLine("PASS Dapper.AOT fixed typed SQLite query");

public sealed class ProbeRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
