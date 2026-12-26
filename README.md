# PasseroFramework-NT

C# / .NET 10 MVVM framework inspired by PasseroFramework.Dev, with a portable core,
interchangeable Dapper and EF Core repositories, and separate Wisej.NET / WinForms-NT UI adapters.

## Build and verification

```sh
dotnet build PasseroFramework-NT.slnx -c Release
dotnet run --project tests/Passero.Framework.NT.Tests -c Release
dotnet run --project samples/Passero.Framework.NT.Sample -c Release
dotnet run --project samples/Passero.Framework.NT.Sample -c Release -- --ef
```

The solution targets net10.0, including WinForms-NT (not classic Microsoft Windows Forms).
UI development requires the respective IceTeaGroup runtime/designer. WinForms-NT
is a prerelease dependency, pinned centrally. GitHub Actions builds the entire solution, including both UI adapters, and
runs the tests and samples on a single Linux runner (`ubuntu-latest`). No database server or license is required for SQLite tests.

## Architecture

| Project | Role |
|---|---|
| Core | Generic POCO metadata, IPasseroRepository, QuerySpec, ViewModel, detached edit buffer, validation |
| Dapper | Dapper CRUD, connection factories, parameterized SQL, five SQL dialects, atomic batches |
| EntityFramework | EF Core CRUD, DbContext factory, LINQ equality filters, atomic batches |
| Wisej | Wisej.Web BindingSource and DataNavigator components |
| WinFormsNT | System.Windows.Forms API via IceTeaGroup.WinForms-NT; shared adapter source |
| Sample | CLI demonstrating the same ViewModel with either ORM and SQLite |
| Tests | SQL dialect generation, SQLite CRUD, identity/composite keys, concurrency and cross-ORM parity |

| Database | Dapper driver | EF Core 10 provider |
|---|---|---|
| SQL Server | Microsoft.Data.SqlClient | Microsoft.EntityFrameworkCore.SqlServer |
| Oracle | Oracle.ManagedDataAccess.Core | Oracle.EntityFrameworkCore |
| MySQL | MySqlConnector | MySql.EntityFrameworkCore (Oracle Connector/NET) |
| PostgreSQL | Npgsql | Npgsql.EntityFrameworkCore.PostgreSQL |
| SQLite | Microsoft.Data.Sqlite | Microsoft.EntityFrameworkCore.Sqlite |

MySQL uses Oracle's EF10 provider rather than an EF9-only Pomelo version.
Review the respective package licenses before redistribution.

## Use

```csharp
var options = new DatabaseOptions(DatabaseProvider.SqlServer, connectionString);
IRepositoryFactory factory = new DapperRepositoryFactory(options);
// Alternatively: IRepositoryFactory factory = new EfRepositoryFactory(options);
var vm = new ViewModel<Customer>(factory.Create<Customer>());
await vm.LoadAsync(new QuerySpec(Limit: 50, Filters: [new(nameof(Customer.City), "Teramo")]));
vm.AddNew();
vm.ModelItem!.Id = 123;
vm.ModelItem.Name = "New customer";
await vm.SaveAsync();
```

Models use DataAnnotations [Table], [Column], [Key], [NotMapped], validation.
The shared contract supports scalar POCOs with a public parameterless constructor,
application-assigned single or composite keys (`[Key]`, ordered by `[Column(Order = ...)]` then name),
and one explicitly annotated Int32/Int64 identity primary key (`[DatabaseGenerated(DatabaseGeneratedOption.Identity)]`).
For optimistic concurrency annotate a non-key `long` with `[ConcurrencyCheck]`.
The framework initializes its version to 1, increments it on updates and compares the original version on updates/deletes.
Generated keys and versions propagate to the ViewModel only after commit. Annotations and column casing must
match the actual database schema (especially quoted Oracle identifiers).
Use the EF factory's typed context, or supply a fresh application DbContext per operation
with matching scalar entity mapping and non-generated keys. The framework never creates
production schemas automatically. The sample/tests create disposable SQLite databases.

A batch passed to ApplyAsync is one transaction; exceptions abort it. Missing rows
and key edits fail. Entities without a concurrency token retain last-write-wins semantics. Versioned writes require the
original snapshot; external writers must increment the same version column. Both engines throw `DBConcurrencyException`
for stale writes. `ApplyAndReturnAsync` returns committed values in input order without mutating caller inputs.
`QuerySpec` supports typed equality, inequality, range comparisons, IS NULL/IS NOT NULL, ALL/ANY matching,
multiple sorts with primary key tie-breakers, and bounded offset paging. It does not parse arbitrary SQL.
Database collation and native type limits remain provider-specific. Identity-only tables and computed columns are not supported.

### Wisej / WinForms-NT

In the appropriate UI project reference the platform adapter (not both):

```csharp
// bindingSource and buttons are created by the respective designer.
var navigator = new DataNavigator<Customer>(vm, bindingSource);
navigator.Error += (_, e) => ShowError(e.Exception);
navigator.Connect(btnNew, NavigationAction.New);
navigator.Connect(btnSave, NavigationAction.Save);
navigator.Connect(btnUndo, NavigationAction.Undo);
navigator.Connect(btnNext, NavigationAction.Next);
textName.DataBindings.Add("Text", bindingSource, nameof(Customer.Name));
await vm.LoadAsync();
```

Dispose the navigator with the form. It binds a fresh single-item list whenever the
edit buffer changes; the ViewModel owns currency, not the BindingSource.
Call EndEdit (via the navigator) before saving or moving. Keep ViewModels scoped to
one UI session/thread. Disable editable controls during asynchronous saves and handle
errors in the UI. For browser/WASM deployments, host database access on a server
behind an authenticated API, rather than distributing credentials/drivers to browsers.

## Initial scope and validation

This is a new API, not a binary-compatible port. The design follows the source
framework's generic ViewModel, repository abstraction, shadow state, DataNavigator,
and QBE idea, but decouples UI and database technologies. No source project is modified.
The first release implements equality QBE at the data layer, not a graphical QBEForm.
Roadmap: nested criteria, keyset pagination, multi-entity units of work,
authorization hooks, QBEForm/QBEReport, visual demos and UI runtime tests.

Local SDK unavailable at creation time; CI is configured to compile and run tests.
SQL Server, Oracle, MySQL and PostgreSQL have provider implementations but still require
live integration validation; Wisej and WinForms-NT require runtime binding smoke tests.
