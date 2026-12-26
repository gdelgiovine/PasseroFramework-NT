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
| Tests | SQL dialect generation and SQLite integration tests for both ORMs |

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
The initial cross-ORM contract is scalar POCOs with a public parameterless constructor,
one application-assigned key (use [DatabaseGenerated(DatabaseGeneratedOption.None)]),
and no generated columns or concurrency tokens. Annotations and column casing must
match the actual database schema (especially quoted Oracle identifiers).
Use the EF factory's typed context, or supply a fresh application DbContext per operation
with matching scalar entity mapping and non-generated keys. The framework never creates
production schemas automatically. The sample/tests create disposable SQLite databases.

A batch passed to ApplyAsync is one transaction; exceptions abort it. Missing rows
and key edits fail. The baseline uses last-write-wins updates by key; original snapshots
support undo and key immutability, not optimistic-concurrency tokens. QuerySpec supports
typed equality/IS NULL, key ordering and bounded offset paging; it does not parse arbitrary SQL.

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
Roadmap: compound keys, database-generated values, concurrency tokens, richer criteria,
master/detail transactions, authorization, QBEForm/QBEReport, visual demos and UI runtime tests.

Local SDK unavailable at creation time; CI is configured to compile and run tests.
SQL Server, Oracle, MySQL and PostgreSQL have provider implementations but still require
live integration validation; Wisej and WinForms-NT require runtime binding smoke tests.
