using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

internal static class SchemaUtilityTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static void Reject<TException>(Action action) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}");
    }

    private sealed class Policy(Func<SchemaRequest, bool> allow) : ISchemaAuthorizationPolicy
    {
        public bool IsAllowed(PasseroSessionContext identity, SchemaRequest request) =>
            identity.SubjectId == "schema-admin" && allow(request);
    }

    private static PasseroSessionContext Identity() => new(Guid.NewGuid(), "schema-admin");

    private enum State { None, Active, Alias = Active }

    public static async Task RunAsync()
    {
        var it = CultureInfo.GetCultureInfo("it-IT");
        Check(ScalarConversion.ConvertTo<decimal>("12,50", it) == 12.5m &&
            ScalarConversion.ConvertTo<int?>(DBNull.Value) is null &&
            ScalarConversion.ConvertTo<int?>(" ", emptyTextAsNull: true) is null &&
            ScalarConversion.ConvertTo<State>("active") == State.Active &&
            ScalarConversion.ConvertTo<DateOnly>("2026-12-31") == new DateOnly(2026, 12, 31), "Typed scalar conversion");
        Check(!ScalarConversion.TryConvertTo<int>(1.2m, out _) &&
            !ScalarConversion.TryConvertTo<int>(1.0000000000000002, out _) &&
            !ScalarConversion.TryConvertTo<double>(double.NaN, out _) &&
            !ScalarConversion.TryConvertTo<int>(null, out _) &&
            !ScalarConversion.TryConvertTo<int>("not a number", out _), "Invalid conversion fails closed");
        var guid = Guid.NewGuid();
        Check(ScalarConversion.ConvertTo<Guid>(guid.ToString()) == guid &&
            ScalarConversion.ConvertTo<byte[]>("AQI=")!.SequenceEqual(new byte[] { 1, 2 }), "Guid and binary conversion");
        Check(ChoiceList.FromEnum<State>(x => "State " + (int)x).Count == 2 &&
            ChoiceList.Boolean("Sì", "No")[0].Caption == "Sì", "Distinct typed choices");
        var bytes = new byte[] { 1, 2 };
        var rows = new[] { (Name: " =SUM(1,2)", Amount: (decimal?)12.5m, State: State.Active, Bytes: bytes),
            (Name: "line\n\"two\"", Amount: (decimal?)null, State: State.None, Bytes: bytes) };
        var columns = new[]
        {
            TabularColumn<(string Name, decimal? Amount, State State, byte[] Bytes)>.Create("=Name", x => x.Name),
            TabularColumn<(string Name, decimal? Amount, State State, byte[] Bytes)>.Create("Amount", x => x.Amount),
            TabularColumn<(string Name, decimal? Amount, State State, byte[] Bytes)>.Create("State", x => x.State),
            TabularColumn<(string Name, decimal? Amount, State State, byte[] Bytes)>.Create("Bytes", x => x.Bytes)
        };
        using var table = TabularData.ToDataTable(rows, columns);
        Check(table.Rows.Count == 2 && table.Rows[1].IsNull("Amount") && table.Columns["State"]!.DataType == typeof(int) &&
            (int)table.Rows[0]["State"] == 1, "DataTable typed nulls and enums");
        bytes[0] = 9;
        Check(((byte[])table.Rows[0]["Bytes"])[0] == 1, "Binary snapshot");
        using var csv = new StringWriter();
        await TabularData.WriteCsvAsync(csv, rows, columns, ';', it);
        Check(csv.ToString().Contains("\"'=Name\";\"Amount\"") && csv.ToString().Contains("\"' =SUM(1,2)\";\"12,5\"") &&
            csv.ToString().Contains("\"line\n\"\"two\"\"\"") && csv.ToString().EndsWith("\r\n"), "CSV escaping/culture/formula guard");
        using var dataCsv = new StringWriter();
        await TabularData.WriteCsvAsync(dataCsv, table);
        Check(dataCsv.ToString().Contains("\"AQI=\"") && dataCsv.ToString().Contains("\"12.5\""), "DataTable CSV");
        var mapped = TabularData.EntityColumns<SchemaIdentityRow>([nameof(SchemaIdentityRow.Label)], useMappedNames: true);
        Check(mapped.Single().Name == "Display Name", "Metadata tabular alias");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        try { await TabularData.WriteCsvAsync(csv, rows, columns, cancellationToken: canceled.Token); throw new Exception("Expected cancellation"); }
        catch (OperationCanceledException) { }

        foreach (var provider in Enum.GetValues<DatabaseProvider>())
        {
            var plan = SchemaPlanner.CreateTable<SchemaIdentityRow>(provider);
            var generated = SchemaPlanner.CreateTable(provider, EntityRuntime<SchemaIdentityRow>.GetGenerated());
            var reflection = SchemaPlanner.CreateTable(provider, EntityMap<SchemaIdentityRow>.Instance);
            Check(generated.Statement == reflection.Statement && plan.Statement == generated.Statement, $"Generated/reflection DDL parity {provider}");
            Check(plan.Request.Provider == provider && plan.Request.Operation == SchemaOperation.CreateTable &&
                plan.Statement.StartsWith("CREATE TABLE ") && plan.Statement.Contains("Display Name") &&
                plan.Statement.Contains(provider switch
                {
                    DatabaseProvider.SqlServer => "IDENTITY(1,1)",
                    DatabaseProvider.MySql => "AUTO_INCREMENT",
                    DatabaseProvider.Sqlite => "INTEGER PRIMARY KEY AUTOINCREMENT",
                    _ => "GENERATED BY DEFAULT AS IDENTITY"
                }), $"Identity plan {provider}");
            var composite = SchemaPlanner.CreateTable<SchemaCompositeRow>(provider);
            Check(composite.Statement.Contains(provider switch
            {
                DatabaseProvider.SqlServer => "PRIMARY KEY ([Tenant ID], [Code-Value])",
                DatabaseProvider.MySql => "PRIMARY KEY (`Tenant ID`, `Code-Value`)",
                _ => "PRIMARY KEY (\"Tenant ID\", \"Code-Value\")"
            }), $"Composite key DDL {provider}");
            if (provider != DatabaseProvider.SqlServer)
                Reject<NotSupportedException>(() => SchemaPlanner.CreateTable<SchemaTimestampRow>(provider));
        }
        Check(SchemaPlanner.CreateTable<SchemaTimestampRow>(DatabaseProvider.SqlServer).Statement.Contains("ROWVERSION"), "SQL Server timestamp");
        Check(SchemaPlanner.CreateSchema(DatabaseProvider.SqlServer, "a]b").Statement == "CREATE SCHEMA [a]]b]" &&
            SchemaPlanner.CreateSchema(DatabaseProvider.PostgreSql, "a\"b").Statement == "CREATE SCHEMA \"a\"\"b\"" &&
            SchemaPlanner.CreateSchema(DatabaseProvider.MySql, "a`b").Statement == "CREATE SCHEMA `a``b`", "Quoted schema identifiers");
        Reject<NotSupportedException>(() => SchemaPlanner.CreateSchema(DatabaseProvider.Oracle, "test"));
        Reject<NotSupportedException>(() => SchemaPlanner.CreateSchema(DatabaseProvider.Sqlite, "test"));
        Reject<ArgumentException>(() => SchemaPlanner.CreateSchema(DatabaseProvider.PostgreSql, "a\0b"));
        Reject<NotSupportedException>(() => SchemaPlanner.CreateTable<SchemaComputedRow>(DatabaseProvider.SqlServer));

        var root = Path.Combine(Path.GetTempPath(), "passero-f2145-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "export.csv");
            string first, second;
            using (var stream = FileUtilities.CreateUniqueFile(path)) { first = stream.Name; stream.WriteByte(42); }
            using (var stream = FileUtilities.CreateUniqueFile(path)) { second = stream.Name; stream.WriteByte(9); }
            using var memory = await FileUtilities.ReadToMemoryAsync(first, 1);
            Check(first != second && memory.Position == 0 && memory.ReadByte() == 42 &&
                FileUtilities.SanitizeFileName("CON.txt") == "_CON.txt" &&
                FileUtilities.SanitizeFileName("../a:b") == ".._a_b", "Safe file operations");
            await File.WriteAllBytesAsync(second, [1, 2]);
            try { using var oversized = await FileUtilities.ReadToMemoryAsync(second, 1); throw new Exception("Expected size rejection"); }
            catch (IOException) { }
            var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={Path.Combine(root, "test.db")};Pooling=False");
            var plan = SchemaPlanner.CreateTable<SchemaIdentityRow>(options.Provider);
            int connections = 0;
            DbConnection Connect() { connections++; return new SqliteConnection(options.ConnectionString); }
            var denied = new SchemaAdministration(options.Provider, Connect, Identity(), new Policy(_ => false));
            Check((await denied.ExecuteAsync(plan)).ErrorKind == ExecutionErrorKind.Authorization &&
                (await denied.PingAsync()).ErrorKind == ExecutionErrorKind.Authorization && connections == 0, "DDL/probe denial before connect");
            var allowed = new SchemaAdministration(options.Provider, Connect, Identity(), new Policy(_ => true));
            Check((await allowed.ExecuteAsync(plan, canceled.Token)).IsCanceled && connections == 0, "Cancellation before connect");
            Reject<ArgumentException>(() => allowed.ExecuteAsync(SchemaPlanner.CreateTable<SchemaIdentityRow>(DatabaseProvider.SqlServer)));
            int checks = 0;
            var revoked = new SchemaAdministration(options.Provider, Connect, Identity(), new Policy(_ => ++checks == 1));
            Check((await revoked.ExecuteAsync(plan)).ErrorKind == ExecutionErrorKind.Authorization && checks == 2 && connections == 1, "Reauthorize before dispatch");
            await RunProviderAsync(options, Connect);
            var duplicate = await allowed.ExecuteAsync(plan);
            Check(duplicate.Outcome == OperationOutcome.CommitOutcomeUnknown && duplicate.RequiresReconciliation, "DDL failure requires reconciliation");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("PASS F21.4.5 library utilities and schema planner/administration");
    }

    public static async Task RunProviderAsync(DatabaseOptions options, Func<DbConnection> connect)
    {
        var admin = new SchemaAdministration(options.Provider, connect, Identity(), new Policy(request =>
            request.Provider == options.Provider && (request.Operation == SchemaOperation.Probe ||
            request.Operation == SchemaOperation.CreateTable &&
            request.ModelType is { } type && (type == typeof(SchemaIdentityRow) || type == typeof(SchemaCompositeRow)))), 60);
        var probe = await admin.PingAsync();
        Check(probe.Success, $"Probe {options.Provider}: {probe.Exception}");
        foreach (var plan in new[] { SchemaPlanner.CreateTable<SchemaIdentityRow>(options.Provider), SchemaPlanner.CreateTable<SchemaCompositeRow>(options.Provider) })
        {
            var created = await admin.ExecuteAsync(plan);
            Check(created.IsCommitted && created.Success, $"Create table {options.Provider}: {created.Exception}");
        }
        IRepositoryFactory dapper = new DapperRepositoryFactory(options), ef = new EfRepositoryFactory(options);
        var a = new ViewModel<SchemaIdentityRow>(dapper.Create<SchemaIdentityRow>());
        await a.LoadAsync();
        a.AddNew();
        a.ModelItem!.Label = "Dapper";
        a.ModelItem.Amount = 12.34m;
        await a.SaveAsync();
        Check(a.ModelItem!.Id > 0 && a.ModelItem.Version == 1, "Dapper identity/version");
        var b = new ViewModel<SchemaIdentityRow>(ef.Create<SchemaIdentityRow>());
        await b.LoadAsync();
        Check(b.ModelItem!.Label == "Dapper" && b.ModelItem.Amount == 12.34m && b.ModelItem.Note is null, "EF read Dapper");
        b.ModelItem.Label = "Updated";
        await b.SaveAsync();
        Check(b.ModelItem!.Version == 2, "EF version update");
        b.AddNew();
        b.ModelItem!.Label = "EF";
        b.ModelItem.Amount = 56.78m;
        await b.SaveAsync();
        Check(b.ModelItem!.Id > a.ModelItem.Id && b.ModelItem.Version == 1, "EF identity/version");
        var read = await dapper.Create<SchemaIdentityRow>().QueryAsync(new());
        Check(read.Count == 2 && read.Any(x => x.Label == "Updated" && x.Version == 2) &&
            read.Any(x => x.Label == "EF" && x.Amount == 56.78m), "Dapper read EF");
        await ef.Create<SchemaCompositeRow>().ApplyAsync([new(ChangeKind.Insert, new() { Tenant = 1, Code = "A", Description = "Composite" })]);
        var composite = (await dapper.Create<SchemaCompositeRow>().QueryAsync(new())).Single();
        Check(composite.Tenant == 1 && composite.Code == "A" && composite.Description == "Composite", "Composite cross-ORM");
        Console.WriteLine($"PASS F21.4.5 generated DDL and Dapper/EF roundtrip: {options.Provider}");
    }
}

[GenerateEntityMetadata, Table("F2145_SCHEMA_IDENTITY")]
public sealed class SchemaIdentityRow
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity), Column("ID")] public int Id { get; set; }
    [ConcurrencyCheck, Column("VERSION")] public long Version { get; set; }
    [MaxLength(80), Column("Display Name")] public string Label { get; set; } = "";
    [Precision(10, 2), Column("AMOUNT")] public decimal Amount { get; set; }
    [MaxLength(80), Column("NOTE")] public string? Note { get; set; }
}

[GenerateEntityMetadata, Table("F2145_SCHEMA_COMPOSITE"), PrimaryKey(nameof(Tenant), nameof(Code))]
public sealed class SchemaCompositeRow
{
    [Column("Tenant ID")] public int Tenant { get; set; }
    [MaxLength(16), Unicode(false), Column("Code-Value")] public string Code { get; set; } = "";
    [MaxLength(80), Column("DESCRIPTION")] public string Description { get; set; } = "";
}

[GenerateEntityMetadata]
public sealed class SchemaTimestampRow
{
    [Key] public int Id { get; set; }
    [Timestamp] public byte[] Token { get; set; } = [];
}

[GenerateEntityMetadata]
public sealed class SchemaComputedRow
{
    [Key] public int Id { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)] public int Computed { get; set; }
}
