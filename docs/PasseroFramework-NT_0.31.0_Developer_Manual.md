---
title: "PasseroFramework-NT"
subtitle: "Architecture, application development and API reference | 0.31.0"
date: "30 December 2026"
lang: en-US
---

# Document overview

**PasseroFramework-NT** is a modular .NET 10 / C# 14 MVVM framework for data-driven applications. This is a full developer reference and usage/architecture manual, including a practical MVVM tutorial: design and dependencies, model mapping, portable editing and transactions, queries, UI and designer conventions, security, reports, PasseroDemo, operations, migration, deployment and a source-generated declaration catalog.

- Baseline: **0.31.0**, phase **F21.4.7**.
- License: [MIT](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/LICENSE). Third-party licenses are separate.
- Architecture: portable Core and metadata, separate repository and DI assemblies, and two independent UI adapters. Three complete NuGet distributions bundle the same unmodified first-party DLLs and analyzer. Dapper and EF Core can share a session and one local Unit of Work through the included Hybrid assembly.
- Validated implementation snapshot: [25fd3ed](https://github.com/gdelgiovine/PasseroFramework-NT/commit/25fd3ed949f6c848db43585f8ad38b7253bd30ac), 13/13 workflows and 85/85 executed jobs. Full WinForms-NT browser AOT is deferred; the LLVM bitcode issue is not resolved.
- Source documentation: [repository revision](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971). The contract chapters explain behavioral semantics; the generated catalog provides source-declared public/protected signatures and XML summaries. Inherited/synthesized members and binary/external APIs are outside its scope; it is not a guarantee of visual designer or AOT parity.

## Contents

- [Practical MVVM guide from Model to View](#practical-mvvm-guide-from-model-to-view)
- [Architecture and design principles](#architecture-and-design-principles)
- [Quickstart and examples](#quickstart-and-examples)
- [NuGet distribution and migration](#nuget-distribution-and-migration)
- [Model definition and persistence](#model-definition-and-persistence)
- [Unified Execution Result](#unified-execution-result)
- [Application development and transactions](#application-development-and-transactions)
- [Query construction, paging and QBE](#query-construction-paging-and-qbe)
- [QBEForm Result Modes and Target Mapping](#qbeform-result-modes-and-target-mapping)
- [Sessions, dependency injection and authorization](#sessions-dependency-injection-and-authorization)
- [Hybrid ORM](#hybrid-orm)
- [SerialBarcodeReader Desktop RAD](#serialbarcodereader-desktop-rad)
- [Residual DEV utility, control and RAD parity](#residual-dev-utility-control-and-rad-parity)
- [TextBoxFramed](#textboxframed)
- [Host authentication and authorization](#host-authentication-and-authorization)
- [Barcode Reader and GS1](#barcode-reader-and-gs1)
- [Reporting, UI security and responsive controls](#reporting-ui-security-and-responsive-controls)
- [Form scaffolding and code generation](#form-scaffolding-and-code-generation)
- [Library functions and DB schema tools](#library-functions-and-db-schema-tools)
- [Navigator, QBE and UI utilities](#navigator-qbe-and-ui-utilities)
- [DbLookUp controls](#dblookup-controls)
- [RAD Binding and Model/DTO Mapping](#rad-binding-and-modeldto-mapping)
- [Presentation development with Wisej.NET and WinForms-NT](#presentation-development-with-wisejnet-and-winforms-nt)
- [QBEReport, report catalogs and output](#qbereport-report-catalogs-and-output)
- [PasseroDemo application manual](#passerodemo-application-manual)
- [Performance, observability and troubleshooting](#performance-observability-and-troubleshooting)
- [Migration from PasseroFramework.Dev](#migration-from-passeroframeworkdev)
- [Deployment and compatibility](#deployment-and-compatibility)
- [API contract reference](#api-contract-reference)
- [CI/CD Optimization and Test Deduplication](#cicd-optimization-and-test-deduplication)
- [Roadmap to 1.0](#roadmap-to-10)
- [Source API catalog](#source-api-catalog)

# Practical MVVM guide from Model to View

**PasseroFramework-NT 0.31.0 — hands-on lessons**

This guide is for developers who know basic C# and want to build a business application without studying every framework class first. We will build a small customer editor, try it without a graphical interface, and then connect the same concepts to a real form. Finally, we will work with a sales order and its lines.

The baseline is 0.31.0 after F21.3.2. The complete runnable programs are existing repository samples exercised by CI. Adapted fragments are identified as such; they are not separately built applications.

## The three parts of an application

Imagine a customer form with a code, name and city. We want to find, edit, add and delete customers.

- **Model:** describes the data and the rules it must satisfy.
- **ViewModel:** manages loaded customers, the current record, changes, validation and commands.
- **View:** the screen the user sees, with text boxes, a grid, buttons and messages.
- **Repository:** reads and writes the database when the ViewModel requests it. The View does not execute SQL.

```text
User
  |
  v
View (form, grid, DataNavigator)
  | binding and commands
  v
ViewModel<Customer> ----> Repository<Customer> ----> Database
  |
  v
Model Customer (properties and rules)
```

When the user presses Save, the View asks the ViewModel to save the current customer. The ViewModel validates the data and uses the repository. Only after a confirmed commit does it publish the persisted values. You do not need to write an INSERT or UPDATE in the button handler.

This separation means that the Model and ViewModel can remain the same when switching from a WinForms-NT form to a Wisej.NET form, or from Dapper to Entity Framework Core. It does not mean that platform-specific controls are interchangeable.

## Lesson 1 - Prepare the project

Install the .NET 10 SDK. Choose one Passero package for the project that uses it.

| Application | NuGet package |
| --- | --- |
| Console, service or non-UI library | Passero.Framework.NT |
| Web application using Wisej.NET 4.1 | Passero.Framework.NT.Wisej |
| WinForms-NT application | Passero.Framework.NT.WinFormsNT |

All three distributions include Core, Dapper, EF Core, Hybrid, DI and the metadata analyzer. The UI editions add their platform adapter. Do not also install the former modular packages.

For a console application:

```xml
<ItemGroup>
  <PackageReference Include="Passero.Framework.NT" Version="0.31.0" />
</ItemGroup>
```

The 0.31.0 packages are produced by CI; public NuGet.org availability is not assumed. To generate a fresh local package feed, run from the repository root:

```sh
python3 scripts/pack-distributions.py artifacts/packages
python3 scripts/verify-packages.py artifacts/packages 0.31.0
```

Configure NuGet restore to use that feed and the approved sources for dependencies. Follow [distribution and migration](#nuget-distribution-and-migration) to avoid reusing cached adapter-only packages with the same version.

The easiest way to learn is to run the existing minimal sample:

```sh
dotnet run --project samples/Passero.Framework.NT.Sample
dotnet run --project samples/Passero.Framework.NT.Sample -- --ef
```

The first command uses Dapper, the second EF Core. Both create and remove a temporary SQLite database; neither touches production data.

## Lesson 2 - Write the Model

A Model is normally a plain C# class. It does not have to inherit from Form or DbContext. This is the Customer Model from the [actual sample](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Sample/Customer.cs):

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;

[GenerateEntityMetadata]
[Table("PASSERO_CUSTOMERS")]
public sealed class Customer
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")]
    public int Id { get; set; }

    [Required, MaxLength(120), Column("DISPLAY_NAME")]
    public string Name { get; set; } = "";

    [MaxLength(100), Column("CITY")]
    public string? City { get; set; }
}
```

| Annotation or type | Meaning |
| --- | --- |
| Table | Name of the database table. |
| Key | Identifies a row uniquely. |
| DatabaseGenerated(None) | The application assigns Id; the database does not generate it. |
| Column | Physical column name, which may differ from the C# property. |
| Required | The name must not be empty. |
| MaxLength | Maximum text length. |
| string? | City is optional (null is allowed). |
| GenerateEntityMetadata | The build-time generator prepares metadata for the class. |

The C# property is Name; its database column is DISPLAY_NAME; the label on a screen could say Customer name. Each has a different purpose. Use `nameof(Customer.Name)` in Passero bindings and criteria, not DISPLAY_NAME.

The table must exist. Annotations do not migrate the database automatically during Save. For example, the logical SQLite table is:

```sql
CREATE TABLE PASSERO_CUSTOMERS (
    ID INTEGER PRIMARY KEY,
    DISPLAY_NAME TEXT NOT NULL,
    CITY TEXT NULL
);
```

The sample uses EF Core EnsureCreatedAsync on a fresh temporary database instead of this script. Do not use EnsureCreated as a migration strategy for a production schema. Keep constraints consistent with the Model; SQLite does not enforce every declared string length automatically.

**Exercise:** add an optional Email property with MaxLength. In a real database, add its column with a migration. You do not need to rewrite the ViewModel simply because the Model has an additional field.

When a database generates the key, use DatabaseGenerated(Identity) with a supported type and matching schema. Leave the key unset until Save. Use DatabaseGenerated(Computed) for a database-calculated field and NotMapped for an application-only property. They are not synonyms. See [Model definition and persistence](#model-definition-and-persistence) for composite keys, concurrency and generated values.

## Lesson 3 - Create the ViewModel

A ViewModel can manage any supported Model with a suitable repository. For ordinary customer CRUD, you do not need to create a derived ViewModel class.

Here is the preparation used in the sample. The path variable refers to the temporary database already created by the program; engine is chosen from the command-line arguments.

```csharp
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

// After preparing the database:
var options = new DatabaseOptions(
    DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");

IRepositoryFactory factory = engine == OrmEngine.Dapper
    ? new DapperRepositoryFactory(options)
    : new EfRepositoryFactory(options);

await using var vm = new ViewModel<Customer>(factory.Create<Customer>());
(await vm.LoadWithResultAsync()).ThrowIfFailed();
```

The ORM decision belongs to application startup, not to the form. In a real application, obtain the connection string from protected configuration.

| Property | Purpose in ordinary single-record editing |
| --- | --- |
| ModelItem | The customer being displayed or edited. |
| ModelItemShadow | A copy of the current committed values; null for an unsaved New. |
| ModelItems | Copies of the loaded committed records. |
| ModelItemsShadow | Copies of the loaded committed originals; in ordinary mode equivalent to ModelItems. |
| Count | Number of loaded records, not necessarily every customer in the database. |
| Position | Zero-based position; -1 when no row is selected or during New. |
| IsDirty | There are pending changes. |
| HasErrors | The current Model has validation errors. |
| LastExecutionResult | Last completed transition snapshot (initially null). Prefer the returned result for each call. |
| LastOutcome | Legacy outcome of the last operation. |

The collection of originals is independent of the current edit buffer. In ordinary mode, do not edit the detached ModelItems or ModelItemsShadow snapshots as a way to persist data. Use ModelItem and the commands. Think of the list as a photograph of the confirmed records; ModelItem is the worksheet on your desk.

## Lesson 4 - New, Save, Edit, Undo and Delete

Work on the empty temporary sample database. These adapted fragments are sequential and assume a successful previous step. Do not run them against a database that already contains Id = 1.

### Insert a customer

```csharp
vm.AddNew();
vm.ModelItem!.Id = 1;
vm.ModelItem.Name = "Ada Rossi";
vm.ModelItem.City = "Teramo";
vm.NotifyEdited();

ExecutionResult save = await vm.SaveWithResultAsync();
Console.WriteLine(save.ResultMessage);
if (save.RequiresReconciliation) return; // Verify and reconcile before another write.
if (!save.Success || !save.IsCommitted) return;
```

AddNew creates a new instance; it does not insert a database row. NotifyEdited tells the ViewModel that properties have changed, even for an ordinary POCO without notifications. SaveAsync validates and delegates to the repository. Check for OperationOutcome.Committed before continuing.

### Change a value without saving

```csharp
vm.BeginEdit();
vm.ModelItem!.City = "Pescara";
vm.NotifyEdited();

Console.WriteLine(vm.ModelItem.City);        // Pescara
Console.WriteLine(vm.ModelItemShadow!.City);  // Teramo
```

The database still contains Teramo. To discard the changes:

```csharp
vm.Undo();
Console.WriteLine(vm.ModelItem!.City); // Teramo
```

Undo discards local changes. It does not execute a reverse UPDATE or restore the old database after a committed Save.

### Save an update

```csharp
vm.BeginEdit();
vm.ModelItem!.City = "Ascoli Piceno";
vm.NotifyEdited();
ExecutionResult save = await vm.SaveWithResultAsync();
Console.WriteLine(save.ResultMessage);
if (save.RequiresReconciliation) return; // Verify and reconcile before another write.
if (!save.Success || !save.IsCommitted) return;
```

When the operation commits, the current record and its shadow reflect the committed values. A bound grid can refresh without editing its displayed rows directly.

### Validate

```csharp
vm.BeginEdit();
vm.ModelItem!.Name = "";
vm.NotifyEdited();
vm.ValidateCurrent();
Console.WriteLine(vm.HasErrors); // True
vm.Undo();
```

The Required attribute defines the rule. The UI shows the error; it does not need to repeat every rule in the Model.

### Navigate and delete

Use MoveFirst, MoveNext, MovePrevious and MoveLast on clean loaded rows. Check CanExecute before navigating.

```csharp
if (vm.CanExecute(ViewModelCommand.Next))
    vm.MoveNext();
```

To remove the test customer, ensure the current row is clean and authorized, and ask for confirmation in the View before calling:

```csharp
if (vm.CanExecute(ViewModelCommand.Delete))
{
    var deleted = await vm.DeleteWithResultAsync();
    Console.WriteLine(deleted.ResultMessage);
    if (deleted.RequiresReconciliation) return;
    if (!deleted.IsCommitted) return;
}
```

Delete in ordinary editing mode writes to the database. It is not Undo. Only delete disposable test records during this exercise.

### Run the complete exercise

```sh
dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release
dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release -- --ef
```

The [complete executable walkthrough](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Walkthrough/Program.cs) checks a blank New buffer, required fields, commit, undo, update, batch edits, querying and deletion. Look for PASS F21.3 walkthrough. Unlike the adapted fragments above, this program is already part of the CI suite.

## Lesson 5 - Write a specialized ViewModel

When the application needs a particular operation, such as loading customers from one city, create a derived class. This teaching fragment follows the pattern of SalesMasterViewModel in [DemoEditors.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs).

```csharp
using Passero.Framework.NT;

public sealed class CustomerViewModel(IPasseroRepository<Customer> repository)
    : ViewModel<Customer>(repository)
{
    public Task LoadByCityAsync(string city, CancellationToken ct = default)
    {
        return LoadAsync(
            new QuerySpec(Filters: [new(nameof(Customer.City), city)]), ct);
    }
}
```

The constructor receives the typed repository. The ViewModel has no database connection or UI controls of its own. The method uses the CLR property name City and an equality filter, not concatenated SQL.

Use it instead of the generic ViewModel:

```csharp
await using var vm = new CustomerViewModel(factory.Create<Customer>());
await vm.LoadByCityAsync("Teramo");
```

This is a new editor instance. Do not replace an editor with pending changes. ReloadAsync retains the current filters; LoadAsync(new QuerySpec()) resets them subject to repository authorization.

### The session

In a business application, PasseroSession can own the editor lifetime and user context.

```csharp
await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
var vm = session.CreateViewModel<Customer, CustomerViewModel>(r => new(r));
await vm.LoadByCityAsync("Teramo");
```

This is an alternative to the previous composition, not an additional editor to create unnecessarily. The Guid is a teaching identifier, not authentication. Use actual server-side identity and policy in a multi-user application. The session owns ViewModels that it creates.

## Lesson 6 - Design the View

Use the designer for your platform. Wisej.NET uses Wisej.Web controls; WinForms-NT uses System.Windows.Forms controls supplied by WinForms-NT. Keep the Model and ViewModel in the shared application project.

A customer screen could look like this:

```text
+---------------------------------------------------------+
| First  Previous  Next  Last  New  Save  Undo  Delete   |
+---------------------------------------------------------+
| Code       Name                        City             |
| 1          Ada Rossi                   Teramo           |
| 2          Bruno Bianchi               Pescara          |
+---------------------------------------------------------+
| Code   [ txtId      ]                                   |
| Name   [ txtName                     ]                  |
| City   [ txtCity                     ]                  |
| errorLabel / statusLabel                               |
+---------------------------------------------------------+
```

Add the following controls/components using your designer:

| Component | Suggested Name | Purpose |
| --- | --- | --- |
| BindingSource | editSource | Current customer's fields. |
| BindingSource | rowsSource | Grid of committed rows. |
| DataGridView | grid | Read-only record list in ordinary mode. |
| TextBox | txtId, txtName, txtCity | Input fields. |
| Label | errorLabel, statusLabel | Validation and operation status. |
| DataNavigatorBar | navigatorBar | Shared CRUD toolbar. |

Set the sources' design-time type to Customer when supported. Set the grid to ReadOnly; disable native row insertion/deletion and add columns with DataPropertyName Id, Name and City. Disable local sorting; request an ordered ViewModel query instead.

Keep separate platform-owned CustomerForm.cs, CustomerForm.Designer.cs and generated resources. The parameterless constructor calls only InitializeComponent; the application supplies resources and loads records at runtime.

```csharp
public partial class CustomerForm : Form
{
    public CustomerForm()
    {
        InitializeComponent();
    }
}
```

Do not open a session or execute SQL inside InitializeComponent. Do not manually edit designer-owned files. Building a project does not prove that the visual designer opens; use the proper installed designer and its tools.

## Lesson 7 - Connect View, ViewModel and DataNavigator

To see an existing, complete form, open the Publishers screen in PasseroDemo. Publisher is a different Model with pub_id and pub_name. Apply the same recipe to Customer.

Start the WinForms-NT demonstration:

```sh
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT
```

Or Wisej:

```sh
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.Wisej
```

For Wisej, open http://127.0.0.1:5190/Default.html. Choose Publishers in the launcher. Each demo creates a disposable SQLite fixture. For EF use `-- --ef` on WinForms-NT or set PASSERO_DEMO_ORM=EF before starting Wisej. Hybrid is available using `-- --hybrid` or PASSERO_DEMO_ORM=Hybrid.

Read these actual sources:

- [WinForms-NT PublisherForm.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/PublisherForm.cs) and its [Designer](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/PublisherForm.Designer.cs).
- [Wisej PublisherForm.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.Wisej/PublisherForm.cs) and its [Designer](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.Wisej/PublisherForm.Designer.cs).
- [Models.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo/Models.cs): Publisher and other Models.
- [DemoEditors.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs): ViewModel composition.
- [CrudPage.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/CrudPage.cs): runtime form wiring.

CrudPage is an internal helper shared by the demo hosts, not an API class included in the NuGet package.

### The main wiring

Here is a simplified adaptation of CrudPage for Customer. It assumes the designer has created the controls and the application has supplied a ViewModel from a session.

Import Passero.Framework.NT and the host-specific namespaces: Passero.Framework.NT.WinFormsNT with System.Windows.Forms, or Passero.Framework.NT.Wisej with Wisej.Web.

```csharp
var nav = navigatorBar.Navigator;
var validation = new ValidationAdapter<Customer>(vm);
validation.BindSummary(message => errorLabel.Text = message);

var entry = nav.AddValidatedViewModel(
    vm, editSource, validation, "Customers", "editor");

if (!nav.SetActiveViewModel(vm))
    throw new InvalidOperationException("Cannot activate editor.");

var rows = new CommittedRowsBinding<Customer>(vm, rowsSource);
grid.DataSource = rowsSource;

txtName.DataBindings.Add(
    "Text", editSource, nameof(Customer.Name), true,
    DataSourceUpdateMode.OnPropertyChanged);

txtCity.DataBindings.Add(
    "Text", editSource, nameof(Customer.City), true,
    DataSourceUpdateMode.OnPropertyChanged);

(await vm.LoadWithResultAsync()).ThrowIfFailed();
```

AddValidatedViewModel creates and owns the edit-buffer adapter; do not install a second BindingAdapter on editSource. CommittedRowsBinding maintains the separate committed rows. DataNavigatorBar already contains the standard CRUD buttons.

This fragment shows the core connection, not a complete form. Keep validation, navigator registration and rows alive for the lifetime of the screen; wire all controls, conversion handling and events before enabling input. Check Load's outcome. The actual demo implements the full lifecycle.

### Why two BindingSources?

If Ada is selected and the user presses New, ModelItem becomes a new default instance. The grid still shows committed customers. Using one source for both roles could make New display Ada's values or present changes as if already saved.

| Action | Text boxes (editSource) | Grid (rowsSource) |
| --- | --- | --- |
| Select Ada | Ada's values | Confirmed rows |
| New | Fresh buffer and default values | Unchanged |
| Enter a name | New input | Unchanged |
| Save succeeds | Committed database values | Inserted/updated row |
| Undo before Save | Original restored or New discarded | Unchanged |

### Input, conversion and selection

With native bindings, indicate user-originated deferred input to the navigator. In a TextChanged handler, check that the form is ready, the editor is writable, the change originated from input, and the navigator is idle. Then call:

```csharp
nav.MarkEditorPending(entry);
```

Do not mark programmatic changes from Load, Undo or navigation as user input. For numeric Id, handle native conversion errors with ValidationAdapter: invalid numeric text must block persistence and navigation that would hide the error. See the numeric handling in [MasterDetailPage.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/MasterDetailPage.cs). For explicitly typed reads, DirectBindingAdapter and BindValidated are alternatives; see [UI and binding](#presentation-development-with-wisejnet-and-winforms-nt).

In a CellDoubleClick handler, after checking readiness and valid row index, route selection through the navigator:

```csharp
await nav.SelectPositionAsync(entry, e.RowIndex, rows.Revision);
```

The index belongs to the displayed revision. For deferred events retain the original revision; stale selections are rejected. Do not set editor currency directly from grid currency. Resolve pending edits before moving.

### Status and closure

Use StateChanged and Error for status and control state. Disable editing when busy, empty, read-only or unauthorized. Disabled buttons are not a database security mechanism.

Before closing, resolve pending changes and await active operations. Detach text bindings, the grid and selection events before disposing the navigator; then release owned adapters, sources and session. Do not dispose borrowed resources. Navigator disposal does not close the ViewModel. Read CrudPage.Dispose and PublisherForm.ShutdownAsync for the actual close sequence.

### Exercise

1. Open Publishers and select an existing record.
2. Press New: the input boxes are blank and the grid is unchanged.
3. Try Save without a required code: no row should be committed.
4. Enter a unique code of at most four characters and a name; Save.
5. Change the city and Undo: the old value returns.
6. Change and Save, then Refresh to verify the committed data.
7. Delete only the test record.

The existing smoke tests check these flows. Run WinForms-NT headlessly with `-- --smoke`. Runtime smoke testing is not a visual designer test.

## Lesson 8 - Find records

A filter consists of a CLR property, a value and optionally an operator. The repository parameterizes values and selects the provider dialect.

```csharp
(await vm.LoadWithResultAsync(new QuerySpec(
    Filters: [new(nameof(Customer.City), "Teramo")],
    Sorts: [new(nameof(Customer.Id))]))).ThrowIfFailed();
```

This loads customers in Teramo ordered by Id. Use a clean editor. QBEForm (Query By Example) lets a user choose fields, operators and values graphically, without writing SQL in the form.

[DemoQueryUi.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/DemoQueryUi.cs) constructs a QBE form. This adaptation assumes a clean Customer editor and navigator with one registration:

```csharp
var definition = QbeQuery<Customer>.ForEntity();
var qbe = new QbeSession<Customer>(
    definition, vm.Repository, vm,
    canApply: () => !nav.HasPendingEditor);

using var find = new QBEForm<Customer>(qbe);
```

Show the child form on the owning UI context and keep the parent from editing or closing the session until it finishes. The demo uses ShowAsync. Search previews independently; Apply transfers criteria to the ViewModel only when allowed. Cancel leaves it unchanged if criteria have not already been applied.

For a lookup, create QbeSession without a target ViewModel and use QbeSelectionMode.Single. The dialog returns a selection rather than reloading the editor. In Sales, the Title lookup stages the selected title and proposed price for a new sale line. It does not write until Save.

## Lesson 9 - One order with many lines (Master/Detail)

```text
Order 123        (master: Salesmaster)
   |
   +-- Book A    (detail: Salesdetail, ord_num = 123)
   +-- Book B    (detail: Salesdetail, ord_num = 123)
```

Salesmaster has a database-generated ord_num. Salesdetail has a composite key consisting of ord_num and title_id. A line from another order must not appear in the detail.

The demo creates two ViewModels in one session. [DemoEditors.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs) uses MasterDetailCoordinator and ForeignKeyBinding to map the committed parent key to the child.

A master/detail form has two field groups, two grids, four BindingSources (a current-record source and a committed-rows source for each Model), but **one DataNavigatorBar**.

- Master is active initially.
- Changing the master triggers an awaited update of its detail scope.
- When entering the detail, ask the navigator to activate the detail ViewModel. If refused, keep the previous active context.
- New on the detail inherits the saved parent key. Do not ask the user to type it.
- Ordinary Save persists only the active editor.
- Resolve dirty detail changes before switching master.

The real form uses Nav.ConfigureAfterDispatch(AfterDispatchAsync) for an awaited scope refresh following master commands. Do not start another ViewModel operation from a lifecycle notification. Hide or disable stale detail data if synchronization fails.

Read [SalesForm WinForms-NT](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/SalesForm.cs), [SalesForm Wisej](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.Wisej/SalesForm.cs) and [MasterDetailPage](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/MasterDetailPage.cs).

**Exercise:** open Sales, create and save an order header. Switch to its lines, create a line, choose a title and quantity, and Save. Try changing the order with unsaved detail edits; the move should be refused until the changes are resolved.

### When to use Unit of Work

Two ordinary Save operations are two transactions. When a header and line must succeed or fail together, use an explicit UnitOfWork. This is the transaction from DemoEditors.CreateOrderWithLineAsync:

```csharp
await using var unit = _session.CreateUnitOfWork();

var parent = unit.Enqueue<Salesmaster>(
    [new(ChangeKind.Insert, header)]);

var child = unit.EnqueueDependent<Salesmaster, Salesdetail>(
    parent, 0,
    [new(ChangeKind.Insert, line)],
    new ForeignKeyBinding(
        nameof(Salesmaster.ord_num), nameof(Salesdetail.ord_num)));

var commit = await unit.CommitWithResultAsync(ct);
commit.ThrowIfFailed(); // In this service, the caller handles the exception.
if (!commit.IsCommitted) throw new InvalidOperationException(commit.ResultMessage);
if (commit.Warning) Console.WriteLine(commit.ResultMessage);
return (parent.Values.Single(), child.Values.Single());
```

The prepared header and line are detached Model instances. The generated order key is propagated inside the transaction. No successful prefix is published if a precommit write fails. If commit outcome is uncertain, verify the database before retrying. After successful commit, explicitly reload affected clean editors.

HybridRepositoryFactory follows the same contract even when Dapper handles the header and EF Core handles the lines. It shares one local connection and transaction. Two databases or independent Save operations do not provide that guarantee. See [Hybrid ORM](#hybrid-orm).

## Lesson 10 - Add a report

QBEReport lets the user choose report criteria and render output. There is no need to duplicate the screen's search logic.

In PasseroDemo, press Print in Publishers or Sales. The report uses the fixed editor scope; detail reports remain limited to the selected order. DemoQueryUi.Report configures the repository and platform presenter. The standard demo produces HTML. Optional RDLC reporting uses separate Wisej and WinForms-NT integrations; those source-only integrations are not bundled in the consolidated NuGet packages.

See [DemoQueryUi.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/DemoQueryUi.cs), [reporting and output](#qbereport-report-catalogs-and-output) and [Quickstart](#quickstart-and-examples). A successful preview or export does not certify physical printing or every possible template.

## Final checklist

- [ ] The Model is a plain C# class independent of UI.
- [ ] Validation and database constraints agree.
- [ ] ORM selection happens during composition, not inside buttons.
- [ ] Ordinary edit fields and committed rows use separate sources.
- [ ] New does not inherit values from the previous row.
- [ ] Undo before Save does not write to the database.
- [ ] Save displays authoritative committed results and does not retry unknown outcomes.
- [ ] Conversion errors are visible and not silently ignored.
- [ ] Master/detail uses one navigator and an awaited detail refresh.
- [ ] Multi-model transactions are explicit.
- [ ] QBE preview and lookup do not save; query scope is not authorization.
- [ ] The designer constructor does not access the database.
- [ ] Form closure detaches controls and disposes only owned resources.
- [ ] Test the actual hosts, ORM engines and DBMS you plan to deploy.

## Further reading

[Architecture](#architecture-and-design-principles), [editing and transactions](#application-development-and-transactions), [search and query construction](#query-construction-paging-and-qbe), [sessions and security](#sessions-dependency-injection-and-authorization), [PasseroDemo manual](#passerodemo-application-manual) and [API contracts](#api-contract-reference).

The demos use isolated SQLite. For a real application, test the actual provider, schema, authorization and concurrency in a safe test environment. Core AOT validation does not establish AOT support for all providers or the entire UI. Full WinForms-NT browser AOT remains unvalidated; database credentials must remain server-side. See [deployment and limitations](#deployment-and-compatibility).

**In short:** define data and rules in the Model, reuse ViewModel<T> or specialize only when needed, and connect your View using adapters and DataNavigator. Let the repository handle reads and writes. This is the repetitive code PasseroFramework-NT is designed to eliminate.

## Complete runnable walkthrough: Dapper and EF Core

The following is the complete entry point from the existing walkthrough project, with all operations in their original order. Its referenced customer model, project file and fixture dependencies remain in the repository; use the project as provided rather than pasting the program into an empty application. It creates a temporary SQLite database and removes it on exit. The two commands below exercise the same workflow through Dapper and EF Core. Follow the source in a debugger and inspect the state before/after each operation.

### L01 — Complete customer editor without a graphical UI

Begin from the 0.31.0 checkout. Follow factory selection, session creation, validation and save, unit of work, undo/batch, keyset paging, fixed QBE criteria, and deletion.

[Original source at 0.31.0, lines 1–128](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Walkthrough/Program.cs#L1-L128). Complete source file.

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

var engine = args.Contains("--ef") ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
var path = Path.Combine(Path.GetTempPath(), $"passero-walkthrough-{Guid.NewGuid():N}.db");
try
{
    var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
    // Teaching fixture only: create a fresh database. Never do this to a production schema.
    await using (var context = new PasseroDbContext<WalkthroughCustomer>(EfRepositoryFactory.CreateOptions<WalkthroughCustomer>(options)))
        await context.Database.EnsureCreatedAsync();

    IRepositoryFactory factory = engine == OrmEngine.Dapper
        ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
    var metadata = EntityRuntime<WalkthroughCustomer>.GetGenerated();
    await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
    var vm = session.CreateViewModel(metadata);
    var repository = vm.Repository;

    // 1. New buffer, validation and committed publication.
    (await vm.LoadWithResultAsync()).ThrowIfFailed();
    Check(vm.Count == 0 && !vm.HasCurrent, "empty load");
    vm.AddNew();
    Check(vm.AddNewState && vm.Position == -1 && vm.ModelItemShadow is null, "detached New");
    vm.ModelItem!.Id = 1;
    Check(vm.ValidateCurrent().Count > 0, "required name validation");
    vm.ModelItem.Name = "Ada";
    vm.ModelItem.City = "Teramo";
    vm.NotifyEdited();
    Check(!vm.HasErrors, "resolved validation");
    var inserted = await vm.SaveWithResultAsync();
    Check(inserted.Success && inserted.IsCommitted && vm.Count == 1 &&
        vm.ModelItemShadow!.Name == "Ada" && !vm.IsDirty, "committed insert");

    // 2. Atomic Unit of Work with detached results. No implicit editor refresh.
    await using (var unit = session.CreateUnitOfWork())
    {
        var result = unit.Enqueue<WalkthroughCustomer>([
            new(ChangeKind.Insert, new() { Id = 2, Name = "Bruno", City = "Pescara" }),
            new(ChangeKind.Insert, new() { Id = 3, Name = "Carla", City = "Teramo" })
        ]);
        Check(!result.IsCommitted, "unpublished unit of work");
        var committed = await unit.CommitWithResultAsync();
        Check(committed.Success && committed.IsCommitted && result.IsCommitted && result.Values.Select(c => c.Id).SequenceEqual([2, 3]), "unit committed");
    }
    Check(vm.Count == 1, "unit of work did not implicitly replace editor");
    (await vm.LoadWithResultAsync(new QuerySpec(Sorts: [new(nameof(WalkthroughCustomer.Id))]))).ThrowIfFailed();
    Check(vm.Count == 3 && vm.ModelItem!.Id == 1, "explicit reload");

    // 3. Edit/Undo, then update and atomic changed-column batch.
    vm.BeginEdit();
    vm.ModelItem!.Name = "Unsaved";
    vm.NotifyEdited();
    Check(vm.IsDirty && vm.ModelItemShadow!.Name == "Ada", "independent shadow");
    vm.Undo();
    Check(!vm.IsDirty && vm.ModelItem!.Name == "Ada", "undo");
    vm.BeginEdit();
    vm.ModelItem!.Name = "Ada Rossi";
    vm.NotifyEdited();
    var updated = await vm.SaveWithResultAsync();
    Check(updated.Success && updated.IsCommitted && vm.ModelItemShadow!.Name == "Ada Rossi", "update");
    var second = vm.CreateBatchEdit(1);
    var third = vm.CreateBatchEdit(2);
    second.Item.Name = "Bruno Bianchi";
    third.Item.Name = "Carla Verdi";
    ExecutionResult<int> batch = await vm.SaveBatchWithResultAsync([second, third]);
    Check(batch.Success && batch.IsCommitted && batch.HasValue && batch.Value == 2, "atomic batch");
    Check(vm.GetModelItem(1).Name == "Bruno Bianchi" && vm.GetModelItem(2).Name == "Carla Verdi", "batch publication");

    // 4. Deterministic keyset paging using explicit generated metadata.
    var firstPage = new QueryBuilder<WalkthroughCustomer>().OrderBy(nameof(WalkthroughCustomer.Id)).Seek(2).Build();
    ExecutionResult<IReadOnlyList<WalkthroughCustomer>> firstResult = await repository.QueryWithResultAsync(firstPage);
    firstResult.ThrowIfFailed();
    Check(firstResult.HasValue, "first page payload");
    var first = firstResult.Value!;
    Check(first.Select(c => c.Id).SequenceEqual([1, 2]), "first keyset page");
    var cursor = QueryBuilder<WalkthroughCustomer>.Cursor(first[^1], firstPage, metadata);
    var nextResult = await repository.QueryWithResultAsync(firstPage with { Keyset = cursor });
    nextResult.ThrowIfFailed();
    Check(nextResult.HasValue, "next page payload");
    var next = nextResult.Value!;
    Check(next.Single().Id == 3, "continuation");

    // 5. Scoped QBE preview, selection, dirty-state guard and application.
    // Fixed criteria are a UX scope, NOT an authorization boundary.
    var definition = QbeQuery<WalkthroughCustomer>.ForEntity(metadata,
        fixedQuery: new QuerySpec(Filters: [new(nameof(WalkthroughCustomer.City), "Teramo")]));
    var qbe = new QbeSession<WalkthroughCustomer>(definition, repository, vm);
    var query = definition.Build([new QbeInput(nameof(WalkthroughCustomer.Name), FilterOperator.Contains, "Ada")]);
    var preview = await qbe.PreviewAsync(query);
    Check(vm.Count == 3 && preview.Single().Id == 1, "preview did not change editor");
    Check(qbe.SelectRows(preview, [0], QbeSelectionMode.Single).Single().Id == 1, "select latest result");
    var outside = definition.Build([new QbeInput(nameof(WalkthroughCustomer.Name), FilterOperator.Contains, "Bruno")]);
    Check((await qbe.PreviewAsync(outside)).Count == 0, "fixed scope");
    vm.ModelItem!.Name = "Unsaved";
    vm.NotifyEdited();
    var blocked = false;
    try { await qbe.ApplyAsync(query); }
    catch (InvalidOperationException) { blocked = true; }
    Check(blocked && vm.IsDirty, "dirty search rejected");
    vm.Undo();
    Check(await qbe.ApplyAsync(query) == OperationOutcome.Succeeded &&
        vm.Count == 1 && vm.ModelItem!.Id == 1, "apply search");

    // 6. Delete, preserve the current query, then explicitly reset it.
    var deleted = await vm.DeleteWithResultAsync();
    Check(deleted.Success && deleted.IsCommitted && vm.Count == 0, "delete");
    (await vm.ReloadWithResultAsync()).ThrowIfFailed();
    Check(vm.Count == 0, "reload retains query");
    (await vm.LoadWithResultAsync(new QuerySpec())).ThrowIfFailed();
    Check(vm.Count == 2 && vm.ModelItems.All(c => c.Id != 1), "reset query");
    // 7. A no-op is a warning; cancellation is not an empty successful result.
    var cleanSave = await vm.SaveWithResultAsync();
    Check(cleanSave.Success && cleanSave.Warning && !cleanSave.IsCommitted, "no-op warning");
    using var canceled = new CancellationTokenSource();
    canceled.Cancel();
    var canceledRead = await repository.QueryWithResultAsync(new QuerySpec(), canceled.Token);
    Check(canceledRead.Failed && canceledRead.IsCanceled && !canceledRead.HasValue, "canceled read");
    // A missing original row is a concurrency conflict, not a committed delete.
    var stale = await repository.ApplyAndReturnWithResultAsync([
        new(ChangeKind.Delete, new() { Id = 9999, Name = "Missing" })
    ]);
    Check(stale.Failed && !stale.IsCommitted && !stale.HasValue &&
        stale.ErrorKind == ExecutionErrorKind.Concurrency, "stale delete");
    Console.WriteLine($"PASS F21.3 walkthrough ({engine})");
}
finally { File.Delete(path); }

static void Check(bool condition, string step)
{
    if (!condition) throw new InvalidOperationException($"Walkthrough assertion failed: {step}");
}

[GenerateEntityMetadata]
[Table("PASSERO_WALKTHROUGH_CUSTOMERS")]
public sealed class WalkthroughCustomer
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")]
    public int Id { get; set; }
    [Required, MaxLength(120), Column("DISPLAY_NAME")]
    public string Name { get; set; } = "";
    [MaxLength(100), Column("CITY")]
    public string? City { get; set; }
}
```

**Expected outcome:** The walkthrough prints its success marker only after validating the operations; failures stop execution.

**Run:** `dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release` and `dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release -- --ef`.

### Practice progression

1. Run L01 on both engines and intentionally make customer data invalid in a local copy. Observe the validation result, correct the input and rerun.
2. Follow P01/P02 for a Hybrid route and E01/E02 for transactional failure. Keep the original test fixtures unchanged.
3. Open the Pubs project on each host and trace D01–D04, then use U04/U05 as templates for a new editor with its own designer partial.
4. Add a scoped lookup and QBE control, exercise Q03/Q04, and check that dirty UI edits are never silently lost.
5. Apply an authorization policy and verify S01–S03 before exposing the application to a second user. Use R01/R02 for lifecycle and real Pubs output for rendering.
6. If needed, add the barcode integration O01–O05, then work through the migration/deployment checklist. Keep the production acceptance evidence separate from automated fixture evidence.

All named examples are either complete source files or explicitly identified excerpts from the actual merged 0.31.0 fixture. The documented expected outcomes come from the pinned test source and historical CI, not a claim that the F22.1 documentation run reruns the runtime suite.

### L02 — Complete two-file minimal sample

For a faster starting point, the project's two complete C# files are reproduced below. Run the existing sample project so its generated metadata and references are available. The [model](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Sample/Customer.cs) and [program](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Sample/Program.cs) are the pinned source of truth.

**Customer.cs**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Passero.Framework.NT.Sample;

[global::Passero.Framework.NT.GenerateEntityMetadata]
[Table("PASSERO_CUSTOMERS")]
public sealed class Customer
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")]
    public int Id { get; set; }
    [Required, MaxLength(120), Column("DISPLAY_NAME")]
    public string Name { get; set; } = "";
    [MaxLength(100), Column("CITY")]
    public string? City { get; set; }
}
```

**Program.cs**

```csharp
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;
using Microsoft.EntityFrameworkCore;

var engine = args.Contains("--ef") ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
var path = Path.Combine(Path.GetTempPath(), $"passero-demo-{Guid.NewGuid():N}.db");
try
{
    var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
    await using (var context = new PasseroDbContext<Customer>(EfRepositoryFactory.CreateOptions<Customer>(options)))
        await context.Database.EnsureCreatedAsync();

    IRepositoryFactory factory = engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
    var vm = new ViewModel<Customer>(factory.Create<Customer>());
    (await vm.LoadWithResultAsync()).ThrowIfFailed();
    vm.AddNew();
    vm.ModelItem!.Id = 1;
    vm.ModelItem.Name = "Sample customer";
    vm.ModelItem.City = "Teramo";
    var saved = await vm.SaveWithResultAsync();
    saved.ThrowIfFailed();
    if (!saved.IsCommitted) throw new InvalidOperationException(saved.ResultMessage);
    if (saved.Warning) Console.WriteLine(saved.ResultMessage);
    (await vm.LoadWithResultAsync(new QuerySpec(Filters: [new(nameof(Customer.City), "Teramo")]))).ThrowIfFailed();
    Console.WriteLine($"{engine}: {vm.ModelItem?.Name} ({vm.Count} rows)");
}
finally { File.Delete(path); }
```

Run `dotnet run --project samples/Passero.Framework.NT.Sample -c Release` and repeat with `-- --ef`. Inspect the saved row and console output. This is the minimal runnable persistence example; L01 is the complete workflow example.

# Architecture and design principles

## Purpose and scope

PasseroFramework-NT is an application framework for data-oriented .NET applications. It joins typed relational persistence, explicitly managed edit state and reusable presentation components. It is not a database engine, a replacement for Entity Framework, an application server, a security identity provider, or a full business application. Application code defines the domain models, database schema, business rules and authenticated host; the framework supplies a consistent boundary between those responsibilities.

The units of composition are models, repositories, ViewModels, sessions and, when needed, transactions. An application can use the persistence layer alone, implement its own UI, or adopt the standard DataNavigator, QBEForm and QBEReport. The Core library has no dependency on either GUI framework. A change to a Wisej control must not require changes in the SQL compiler; a new database dialect must not require a change to the editor's lifecycle.

This manual describes the 0.31.0 source baseline, including the additive F21.3.1 Hybrid ORM implementation and F21.3.2 distribution consolidation. It distinguishes verified runtime contracts from optional integrations and future work. The original framework in PasseroFramework.Dev is an architectural and functional reference, not a dependency that is rebuilt or patched here.

## Layering and dependency direction

The following diagram shows dependencies at module boundaries. An arrow points from a consumer to the abstraction or implementation it uses. The host chooses the concrete graph; Core does not perform runtime discovery of UI or ORM packages.

```text
             Application / composition root
             /       |        |           \
          UI host  Sessions  Reporting   Repository factory
             |       |        |           |       |       |
          adapter    |        |         Dapper   EF    Hybrid
             |       |        |           |       |       |
             +-------+--------+-----------+-------+-------+
                                  |
                             Portable Core
                        metadata / query / editor
                                  |
                             domain models
                    (application supplies models)

   SourceGenerators -> emits model metadata into consumer at build time
   Relational providers <- Dapper / EF / Hybrid implementation layer
```

The abstraction layer is intentionally narrow. IPasseroRepository is the portable persistence contract, not an abstraction over every method offered by EF DbContext or Dapper. A relational query is represented as structured criteria, sorts and paging rather than an IQueryable returned to an arbitrary GUI. This allows different engines to implement equivalent supported behavior without allowing execution to escape the trusted repository boundary. Provider-specific operations remain the application's responsibility.

| Layer | Owns | Does not own |
|---|---|---|
| Domain model | Typed scalar properties, keys, data annotations, application validation | Connection, UI control, active selection |
| Core metadata | Entity map/runtime, clone and comparison, validation metadata | Physical schema creation or EF change tracker lifetime |
| Repository | Query, changed-column persistence, original-key/token checks, committed values | Current edit buffer, active UI, user confirmation |
| Unit of Work | Explicit ordered batches, single local DB transaction, committed result handles | Automatic save of ViewModels, distributed transactions |
| ViewModel | Currency, detached buffer, shadow, command state, notifications | A platform control or a database connection |
| Session | Explicit scope and identity correlation, owned resources | Authentication or implicit database transaction |
| UI adapter | Binding, conversion, navigation dispatch, query dialogs, presentation | Trusted authorization decisions or provider-specific SQL |
| Application | Composition, policy, workflow, schema, error UX, business rules | Framework internals and automatic ownership of borrowed services |

The source modules follow these responsibilities. See [Core](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core), [Dapper](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper), [EntityFramework](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework), [Hybrid](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid), [DependencyInjection](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.DependencyInjection), [SourceGenerators](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.SourceGenerators), [Shared.UI](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI), [Wisej](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej) and [WinFormsNT](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT).

The Core dependency on EF's annotation abstractions is for common metadata attributes, not the concrete EF database runtime. The optional Hybrid module depends on the two persistence implementations; neither single-engine assembly depends on Hybrid. The three NuGet distributions embed the same independently compiled runtime DLLs plus the analyzer, while each UI edition adds only its own adapter. The optional reporting source projects are deliberately separated from normal distribution, so installing a headless or UI edition does not install an engine. See [NuGet distribution design](#nuget-distribution-and-migration).

## Composition patterns

### Console, background service or API

Construct the configured repository factory at the trusted boundary, create an appropriately scoped session, and use typed repositories directly for service-style reads or writes. Use ViewModels only when edit buffers, command lifecycle, or UI integration are useful. A service can use a Unit of Work without constructing a GUI, a BindingSource, or even a ViewModel. Propagate operation cancellation from the host, release resources asynchronously, and map errors to a stable service contract rather than exposing SQL text or internal provider details.

For an ASP.NET host, make the authenticated request or application-specific scoped workflow the source of session identity. A request may have multiple repositories that share options and identity but do not automatically share an open connection. A Unit of Work is explicitly created for each business transaction. Avoid a singleton session or editing context: one request's selected row, errors, or pending state must never become another request's state.

### Wisej.NET server-side web application

The browser interacts with the Wisej UI runtime. The application and UI state are hosted server-side, with a session context established by trusted host code. Build the actual server-side controls using the Wisej presentation package. Keep each user/editor's resources in the appropriate session scope, and do not capture one user's mutable ViewModel in global state. The browser never supplies raw SQL or trusted identity claims to the data layer.

Wisej's form and control APIs are similar to traditional WinForms, but it is a separate runtime. Desktop assumptions about file paths, local files, modal dialogs, and device access do not automatically transfer to the hosted browser. Report downloads and presentation use the host's appropriate mechanism.

### WinForms-NT application

The desktop host creates native/portable WinForms-NT forms and uses the WinFormsNT presentation package. Choose a provider supported by the deployment runtime. Secure desktop credentials as appropriate to the application threat model. A trusted desktop client with direct RDBMS access has different protection assumptions from an untrusted public web client; hiding its controls is not server-side security.

A browser deployment of WinForms-NT is a distinct topology. Keep real database operations on a trusted server behind an authenticated/authorized application API, through a repository implementing the portable contract. Do not copy DB drivers or connection strings into browser assets. PasseroFramework-NT does not supply a complete remote transport, login service, or distributed transaction coordinator by default. The existing interpreted browser smoke covers the framework UI/runtime boundary, not a production remote database gateway.

### Optional reporting composition

Build the QBE report definition with a repository-backed primary dataset, explicit named additional datasets where needed, an engine renderer, and a platform presenter. Ordinary query forms operate without a report engine. The default PasseroDemo HTML table renderer needs neither RDL nor an external PDF library. The optional RDL adapters use the separately pinned ReportViewerCore-NT source. The UI form must remain independent of engine-specific report generation; renderer and presenter injection enable this.

## The model-to-database and database-to-editor flows

For a read, application code selects a typed model and constructs QuerySpec. The configured repository compiles the structured query, validates fields, applies any mandatory authorization scope, maps CLR members to physical columns and invokes the chosen relational engine. The result is a detached typed list. ViewModel stages independent committed snapshots and selects a current buffer only when the complete load succeeds. Presentation receives row and command notifications and refreshes the applicable source.

For an edit, user input first changes a separate control or typed buffer. The binding adapter flushes valid converted values into the buffer. The ViewModel compares with the committed shadow and validates the proposed record. The repository receives an explicit Change with the proposed value and original snapshot, prepares and authorizes the write, then commits the transaction. Only committed values are returned and published. The distinction between control input, in-memory edit, database write and committed publication is fundamental: none implies the next has happened.

```text
UI control -> conversion -> current edit buffer -> validation
                                                    |
                                               Change<T>
                                               item + original
                                                    |
                        mandatory scope + original key/token checks
                                                    |
                                  write -> refresh -> commit
                                                    |
                            committed result -> row/shadow publication
                                                    |
                                    binding and command notifications
```

This approach deliberately avoids binding a live tracked EF entity directly to the GUI. A detached buffer makes Undo meaningful, permits the same behavior with Dapper, and prevents uncommitted changes from appearing as accepted grid values. It also makes failures visible as an editor state rather than a partially published tracked graph. A ViewModel is a unit of interaction, not the repository's underlying unit of transaction.

## Resource ownership and lifetimes

Separate the life of a database connection from the life of the repository, session and editor. Repositories are factory-created objects; standalone calls own their local operation resources. Unit of Work holds the transaction across its ordered writes. PasseroSession owns the resources it creates but borrows its factory. A ViewModel borrows its repository. UI adapters, navigator registrations, report components and host controls each have explicit lifetimes.

The following lifecycle is recommended for a typical editor:

1. Compose database options and scoped authorization from trusted data.
2. Construct the session and ask it for the repository or ViewModel.
3. Construct native controls (designer-owned) and attach current-item and committed-list bindings separately.
4. Load the initial scope asynchronously and select the intended active VM.
5. On each command, flush/validate input if appropriate, execute the awaited operation, inspect the outcome and update dependent views.
6. On close, resolve dirty and pending operations. Detach native bindings and grids before resetting/disposal of adapters; detach registrations, dispose adapters/coordinator and owned session outside callbacks.
7. Dispose an owned DI scope asynchronously; never await a UI-dependent callback through a synchronous blocking wait.

A factory can be reused only if the configuration and trust context are intended for that lifetime. Identity-specific authorization should not be shared across users. An editor is single-context and not thread-safe. I/O may be asynchronous, but concurrent command entry is not allowed. The application owns the UI dispatch context and must serialize commands.

## Key architectural trade-offs

| Decision | Consequence |
|---|---|
| Detached row snapshots | Predictable Undo and ORM independence; full snapshots have a cloning cost |
| Explicit metadata and typed operators | Deterministic field mapping and validation; arbitrary expression languages are not accepted |
| Structured criteria rather than UI SQL | Parameterized filters and cross-provider semantics; unsupported predicates need a trusted projection |
| One local transaction | Clear commit/result semantics and atomic cross-model writes; no distributed commit |
| Explicit session identity | Testable composition and scoped authorization; no automatic authentication or tenancy |
| Source-linked typed UI adapters | Consistent commands on two object models; designer and native behavior need platform-specific verification |
| Optional generated metadata | Reduces dynamic discovery and permits verified AOT paths; it does not make arbitrary EF/Dapper/UI code AOT-compatible |

A derived model or application VM should add business behavior through documented extension points and composition. Avoid changing internal row collections, using reflection into provider internals, performing persistence inside property setters, or calling a second command from a transition notification. When a use case needs a new feature, choose the correct boundary: a new structured query operator belongs in Core/compiler and both repository paths; a physical type conversion belongs in the provider and fixture; a screen-specific lookup belongs in application composition; a renderer-specific export belongs in the optional adapter.

## Architectural invariants to preserve when extending the framework

- A failed read does not replace a previously coherent list or selected buffer.
- An independent committed snapshot is not a mutable live list.
- A successful write is a known commit, not simply a successful SQL statement or a normal method return.
- Repositories enforce configured authorization independently of UI state.
- A batch or dependent Unit of Work cannot publish a successful prefix.
- CLR member names, physical column aliases and display captions serve different purposes.
- A bound GUI control cannot be allowed to silently replace or mutate a committed row.
- A query preview is read-only and separate from applying its criteria or selecting a row.
- No application-level package should pull a native report viewer into a headless Core deployment.
- A passing targeted deployment smoke certifies only that path, not every possible application.

These invariants are the basis for design review and regression tests throughout the remaining chapters.

## F22.1.1 — Architecture in practice: ownership and extension points

Start from an application use case, not from an ORM or control. Choose the smallest distribution that provides the required features, set up a host-owned composition root and create an editor/session per independent work scope. The session owns repository access and the ViewModel owns the edit state. A navigator coordinates active ViewModels; it is not a second transaction manager.

| Boundary | Responsibility | Never assume |
| --- | --- | --- |
| Model and metadata | Identity, mapping, validation, generated values | A property change has already reached the database |
| Repository | Query, persistence, provider-specific translation | Every database supports identical SQL or generated-value semantics |
| ViewModel | Current item, shadow state, validation and editing | A selected row is always safe to replace while dirty |
| Unit of work | Shared transactional application of changes | Two unrelated factories or connections share a transaction |
| Session and policy | Identity, lifetime, data authorization | Hiding a button grants or denies repository operations |
| UI adapter | Binding, event routing, designer and host integration | Wisej browser devices belong to the server process |
| Optional integrations | Report renderer, authentication, barcode transport | Installation or feature availability proves hardware, IdP or designer acceptance |

### Choose an execution path

- **Dapper:** use mapped SQL and parameterized custom queries where query shape matters.
- **EF Core:** use the EF repository factory while preserving the same ViewModel contract. Do not mix tracked EF objects and Passero shadow state without an explicit synchronization boundary.
- **Hybrid:** choose per-model routing and verify shared transactions on the same supported resource; do not model cross-database writes as a local atomic transaction.
- **Wisej.NET 4.1:** keep browser identity, camera and serial access within its host and browser session; server code must not assume a client COM port.
- **WinForms-NT:** use the platform host and keep OS-specific serial and graphics concerns outside the Core.

The [complete walkthrough](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Walkthrough/Program.cs) is a minimal vertical slice; the Pubs forms and PasseroDemo are UI slices using the same underlying contract. The tests cited in the following labs show specific boundaries under failure as well as success. All source links target the F21.4.9 merged SHA `be945716737207e5ef08a87598eb24f0a9054fcd`; they are not forward-looking API promises.

### Reading path

For a new developer: Models → Editing → Queries → complete walkthrough → UI binding → security → reports → deployment. For a DEV maintainer: migration checklist → API reference → RAD and designer → control-specific labs → final validation evidence. The generated API catalog is a declaration index, while these chapters explain the lifecycle and examples.

# Quickstart and examples

This guide is the current entry point. The historical phase documents retain their original version and test records; use the 0.31.0 baseline for new consumers. PasseroFramework-NT is an MIT-licensed .NET 10/C# 14 modular MVVM framework, not a binary-compatible replacement for PasseroFramework.Dev.

For a plain-language introduction with progressive exercises, see the [practical MVVM tutorial](#practical-mvvm-guide-from-model-to-view).

## 1. Choose your distribution

F21.3.2 consolidates the former eight module packages into three. Use version **0.31.0** consistently.

| Package ID | Contents |
| --- | --- |
| Passero.Framework.NT | Core, Dapper, EF Core, Hybrid, DI and SourceGenerators analyzer |
| Passero.Framework.NT.Wisej | All the above plus Wisej.NET 4.1 UI adapter |
| Passero.Framework.NT.WinFormsNT | All the above plus WinForms-NT UI adapter |

Use .NET 10 SDK. The baseline pins Wisej-4 4.1.10 and IceTeaGroup.WinForms-NT 1.0.0-preview.27; Wisej.NET 4.2 is not targeted. See [F21.1 dependency audit](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.1-NuGet-audit.md) and [Directory.Packages.props](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/Directory.Packages.props). Third-party terms remain applicable. The project creates packages in CI; this guide does not assume public NuGet publication.

Generate all three distributions from the repository root (Python 3 and .NET 10 SDK):

```sh
python3 scripts/pack-distributions.py artifacts/packages
python3 scripts/verify-packages.py artifacts/packages 0.31.0
```

For a standalone headless net10.0 executable outside the repository:

```xml
<ItemGroup>
  <PackageReference Include="Passero.Framework.NT" Version="0.31.0" />
</ItemGroup>
```

For a Wisej.NET host change the ID to Passero.Framework.NT.Wisej; for a WinForms-NT host use Passero.Framework.NT.WinFormsNT. There is only one direct Passero reference; the analyzer and all first-party modules are already included. Third-party packages restore transitively, and the optional reporting engines are still source integrations. Source modules remain independent, so the repository continues to use project references and central versions.

Restore from the absolute path to the fresh local package feed plus the required dependency sources:

```sh
dotnet restore /path/to/Consumer.csproj --source /absolute/path/to/PasseroFramework-NT/artifacts/packages --source https://api.nuget.org/v3/index.json
```

For reproducible isolated builds, map the exact Passero.Framework.NT ID and Passero.Framework.NT.* to the approved feed and use a separate NUGET_PACKAGES directory. This is particularly important because the two UI package IDs previously contained only their adapters at the same baseline version. See [consolidation and migration](#nuget-distribution-and-migration) for multi-project solutions and deployment boundaries.

## 2. Run the runnable examples

From the repository root:

```sh
dotnet run --project samples/Passero.Framework.NT.Sample -c Release
dotnet run --project samples/Passero.Framework.NT.Sample -c Release -- --ef

dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release
dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release -- --ef
```

The [minimal sample](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Sample/Program.cs) introduces repository creation and one CRUD operation. The [full executable walkthrough](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Walkthrough/Program.cs) contains the model, complete imports and actual assertions. Both create isolated temporary SQLite databases, disable pooling and delete the fixture after use. Neither modifies existing databases.

| Walkthrough step | API exercised |
| --- | --- |
| 1 — New and Save | Generated metadata, fresh edit buffer, validation, committed Shadow |
| 2 — Unit of Work | Explicit session, queued writes, commit-only results and explicit reload |
| 3 — edit and batch | BeginEdit, NotifyEdited, Undo, SaveWithResultAsync, CreateBatchEdit and SaveBatchWithResultAsync |
| 4 — keyset | QueryBuilder, typed deterministic ordering, explicit metadata cursor |
| 5 — QBE | fixed scope, independent preview, single selection, dirty-state rejection, ApplyAsync |
| 6 — delete and reload | DeleteWithResultAsync, ReloadWithResultAsync preserving the query, LoadWithResultAsync with explicit reset |
| 7 — warning and cancellation | No-op save, canceled typed query, no provisional payload |

Expected terminal result is `PASS F21.3 walkthrough (Dapper)` or `PASS F21.3 walkthrough (EntityFrameworkCore)`; a failed assertion exits nonzero. The .NET 10 CI workflow builds the sample with the solution and runs each ORM on Linux, Windows and macOS (six executions). A source-linked example, not a copy of an earlier snippet, is the executable reference. Verified at [CI at `fb14251`](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52791283880): both expected PASS markers appeared on each of Linux, Windows and macOS (6/6).

## 3. Compose your own application

The [annotated model](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Sample/Customer.cs) demonstrates ordinary DataAnnotations and physical-to-CLR column aliases. Keep provider choice in a composition root. The [walkthrough](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Walkthrough/Program.cs) illustrates `DatabaseOptions`, `DapperRepositoryFactory` / `EfRepositoryFactory`, `PasseroSession` and generated metadata. In a real application provision the actual schema separately; obtain credentials from trusted configuration/secrets, not a checked-in string. Restrict server-side access through the [authorization policy](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F16-Security.md).

Use the [API reference](#api-contract-reference) for lifecycle, ownership, query/persistence, and UI contracts. `LoadWithResultAsync()` and `ReloadWithResultAsync()` use the current query; pass a new `QuerySpec()` to explicitly reset it. Prefer the returned `ExecutionResult` or `ExecutionResult<T>`; inspect `RequiresReconciliation`, `IsCommitted`, `Success`, `Warning`, `IsCanceled` and `HasValue`. Legacy throwing methods remain supported. See [result-first recipes](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.3.4-Unified-Execution-Result.md#f22110--result-first-application-recipes).

For model-routed Dapper and EF Core in one application/session or transaction, see the [Hybrid ORM guide](#hybrid-orm). All three consolidated distributions already include both engines and Hybrid factory; install no extra Passero package. Choose the concrete factory at composition time. The previous Hybrid-only external consumer passed mixed commit and rollback tests; the consolidation CI repeats this through the single-package distributions.

## 4. Run the real UI examples

### WinForms-NT

```sh
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT -- --ef
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT -- --smoke
```

The default is Dapper; `--hybrid` selects mixed ORM routing; `--ef` selects EF Core and `--reader` activates synthetic read-only fixture permissions. `--smoke` runs the headless runtime assertions. The application includes Publishers/Authors CRUD, TitleAuthors/Royalty/Sales master-detail, lookups, QBE and reporting.

### Wisej.NET

```sh
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.Wisej
```

Open `http://127.0.0.1:5190/Default.html`. Set `PASSERO_DEMO_ORM=EF` or `PASSERO_DEMO_ORM=Hybrid` and/or `PASSERO_DEMO_READER=1` in the environment before launching to switch engine/role. The development launcher uses loopback. The comparable WinForms-NT and Wisej hosts use local disposable SQLite fixtures, not production credentials or authentication.

- [Simple CRUD / designer setup](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.4-PasseroDemo-CRUD.md)
- [Master/detail and one DataNavigator](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.5-PasseroDemo-MasterDetail.md)
- [QBE, lookups, reporting, LIVE database scope](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.6-PasseroDemo-QBE-Reporting.md)
- [Earlier Pubs demonstration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19-Pubs-demo.md)

For optional RDLC reporting, build with `-p:EnableRdl=true -p:ReportViewerCoreRoot=/absolute/path/to/ReportViewerCore-NT` and use the exact source revision pinned in the reporting CI. See the [report adapter guide](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F12-QBEReport.md) for architecture; its older verification entries are historical, superseded for the tested PasseroDemo paths by F19.2.6. Standard HTML previews do not require the optional upstream engine. Do not infer native physical printing or arbitrary template fidelity from these tests.

On Windows, use the platform's installed Visual Studio designer tooling. Wisej design-time projects expose their Windows designer TFM in Visual Studio or with `-p:PasseroWisejDesigner=true`; normal runtime/package TFM is `net10.0`. Preserve the physical `Form.cs`/`Form.Designer.cs` pair and parameterless constructor. Interactive visual designer opening is not certified by build/smoke tests.

## 5. Verify deployment boundaries

The [F21.2 deployment audit](#deployment-and-compatibility) documents Core Native AOT/trimming on three desktop operating systems, Node Core WASM AOT, and an actual interpreted WinForms-NT browser smoke on Windows. Full WinForms-NT browser AOT remains an accepted failing diagnostic (`System.Drawing.Managed` LLVM bitcode). Do not distribute DB drivers, database credentials or arbitrary SQL to a browser. Use a server-side authenticated, authorized repository transport; none is automatically supplied by Core.

This walkthrough tests ordinary JIT ORM execution, not arbitrary Native AOT or browser ORM support. Use the [migration guide](#migration-from-passeroframeworkdev) if converting an existing application.


Validated at [`25fd3ed`](https://github.com/gdelgiovine/PasseroFramework-NT/commit/25fd3ed949f6c848db43585f8ad38b7253bd30ac): **13/13 workflows and 85/85 jobs passed**. The previously failing full browser AOT case was excluded from execution by the maintainer, not counted as passed.

# NuGet distribution and migration

The eight former module-level NuGet packages are replaced by three complete distributions. The source projects, namespaces, separate assembly identities, runtime contracts and framework version are unchanged. This is a packaging change, not a merger of DLLs or a new ORM implementation.

## Choose a distribution

| Package ID | Intended host | Included Passero modules |
| --- | --- | --- |
| Passero.Framework.NT | Headless application, service, domain library | Core, Dapper, EntityFramework, Hybrid, DependencyInjection, SourceGenerators analyzer |
| Passero.Framework.NT.Wisej | Wisej.NET 4.1 application | All headless modules and Wisej UI |
| Passero.Framework.NT.WinFormsNT | WinForms-NT application | All headless modules and WinFormsNT UI |

Each host installs **one** Passero package. The analyzer is already included under analyzers/dotnet/cs, never under lib, and still generates entity metadata only for models opting in via GenerateEntityMetadata. The runtime assemblies are in lib/net10.0. All shared first-party DLLs are byte-identical across the editions built together. There is no separate Core, DI, Dapper, EntityFramework, Hybrid or SourceGenerators NuGet dependency. These names remain actual assembly/project names and C# namespaces.

The runtime dependencies of all five providers, both engines, the EF annotation abstractions, DI abstractions and the security floor remain ordinary external NuGet dependencies with the centrally pinned versions. A UI distribution additionally declares its actual UI dependency (Wisej-4 or IceTeaGroup.WinForms-NT); Wisej also transmits the Microsoft.AspNetCore.App shared framework requirement. Third-party binaries and native assets are not copied into Passero nupkgs. Their license terms, restore behavior, RID selection and compatibility still apply.

## Install from an isolated feed

From the repository root with .NET 10 SDK and Python 3:

```sh
python3 scripts/pack-distributions.py artifacts/packages
python3 scripts/verify-packages.py artifacts/packages 0.31.0
```

Use a new empty directory for each build. The distribution script builds actual Release project outputs and uses the SDK's official NuGet pack target with generated nuspec metadata. It builds common assemblies once for reuse, selects exact runtime/analyzer DLLs, includes the repository README and declares the unconditional runtime PackageReferences and framework references. Diagnostic-only private analyzer dependencies are excluded. Individual source projects are not packable; do not generate or publish the former eight modules. For an isolated target-specific feed append --distribution headless, --distribution wisej or --distribution winformsnt to the command.

In an external application choose exactly one reference, e.g.:

```xml
<PackageReference Include="Passero.Framework.NT.Wisej" Version="[0.31.0]" />
```

For headless change only the package ID to Passero.Framework.NT. For WinForms-NT use Passero.Framework.NT.WinFormsNT. No separate dependency or source generator references are necessary. NuGet will restore external third-party packages automatically. Configure source mapping for both the exact Passero.Framework.NT ID and the Passero.Framework.NT.* pattern to use a trusted local feed. The repository has not pushed these packages to an external NuGet service.

## Migration from the former eight packages

Remove references to Passero.Framework.NT.Core, .SourceGenerators, .Dapper, .EntityFramework, .Hybrid and .DependencyInjection; replace them by the distribution suitable for your host. Replace the former Wisej or WinFormsNT adapter-only package by the complete edition of the same name. Preserve C# namespaces and source code and choose the same repository factory as before. Consolidation installs both engines, but does not choose an engine automatically, open a database or alter any query.

Because the baseline remains 0.31.0 and the two UI IDs are unchanged, an earlier adapter-only 0.31.0 package may be in the local package cache. Use an isolated NUGET_PACKAGES directory or remove only the stale Passero package/version entries after backup, and restore against the newly generated feed. Do not mix the former module packages with the consolidated editions or overwrite an already published immutable package version. A distinct release version must be assigned before publishing if these IDs/versions already exist in a public feed.

One solution may have a shared domain project that references the headless distribution and separate Wisej or WinForms-NT executable projects referencing their respective distribution. All three must use the exact same version and build provenance. The packaging check compares the shared DLL bytes, and package buildTransitive targets choose one instance of the generated-metadata analyzer if both editions reach a compiler invocation. The targets also reject mixed consolidated package versions when the imported targets observe them. The external shared-domain tests build both separate UI hosts against the same generated metadata and exercise type identity. Mixing both native UI object models in the same form or host is not supported.

## Reporting and deployment boundaries

The shared QBEReport contracts and standard UI/HTML presentation remain part of the corresponding existing modules. Optional engine-specific reporting projects (ReportViewerCore-NT RDL and FastReport) remain separately built source integrations; they are not redistributed without an approved upstream/version/licensing decision. No report engine is forced into a headless consumer.

Consolidation installs both ORM stacks and all supported provider dependencies; it does not certify every provider for Native AOT or browser execution. Use repository servers for database access, not DB credentials in a browser. The Core-only generated paths exercised by existing deployment tests remain distinct from ORM or report execution. CI keeps desktop trimming/Native AOT, Node Core WASM AOT and the interpreted WinForms-NT Chromium smoke, now consuming the consolidated feed. Full WinForms-NT browser AOT remains excluded on the maintainer's instruction, because the documented System.Drawing.Managed LLVM bitcode failure has not been resolved. No compatibility claim is made for that excluded case.

## Verification

The packaging workflow retains dependency vulnerability/metadata audit for the solution and external consumers. It checks exactly three nupkgs, dependency groups, framework references, license/readme, analyzer location, no bundled third-party DLLs/native assets, and byte-identical common assemblies. Independent single-package projects execute Core generated-metadata smoke, Dapper and EF SQLite, mixed Hybrid commit and rollback (also with each UI distribution), and shared domain/host graphs. The deployment matrix separately verifies the existing Core and interpreted browser paths; the rest of the source-level ORM, DBMS, UI, reporting and documentation matrices remains enabled. Results are reported by CI, not inferred from packing alone.

# Model definition and persistence

## Defining a persistent entity

A normal model is an ordinary C# class whose persistent members describe one typed relational entity. Use public scalar properties, an accessible parameterless constructor, and a well-defined primary key. Use standard data annotations so the application need not maintain separate definitions for Dapper and EF Core. Refer to the annotated Customer and the PasseroDemo models for actually compiled examples. An illustrative application model is:

```csharp
[Table("customer")]
public class Customer
{
    [Key, Column("customer_id")]
    public int Id { get; set; }
    [Required, StringLength(100), Column("customer_name")]
    public string Name { get; set; } = "";
    [Column("city")]
    public string? City { get; set; }
    [NotMapped]
    public string DisplayName => Name;
}
```

The model, not the form, declares field names and mapped types. Use nameof(Customer.Name) for typed criteria, binding and authorization. The database column alias customer_name is used only by the mapping/compiler. A UI label such as Customer name is a caption, not an identifier. Aliases should be exact and consistent with schema quoting and database naming conventions. Treat renaming a CLR property as an application contract change as well as a possible schema mapping change.

The common model contract supports Table, Column, Key, NotMapped, DatabaseGenerated, standard validation attributes and supported EF annotations (PrimaryKey, Precision, Unicode). For a composite primary key, define the ordered tuple using validated model metadata; all components are necessary for identity, deterministic paging and original-key matching. Do not treat a partial business identifier as an actual primary key. For details of supported generated-key and concurrency rules, consult the current README shared model annotation section and EntityMap source.

Data annotations do not create or alter the database automatically as part of ordinary CRUD. Supply schema using migrations or approved DDL. Keep required/nullability, length, precision, key uniqueness, FK constraints and server-generated behavior consistent with your model. The walkthrough's temporary SQLite setup is intentionally separate from the persistence behavior. Production deployment should run versioned, controlled schema migrations before opening the editor.

## Identity, concurrency and update behavior

| Member type | On insert | On update/read |
|---|---|---|
| Assigned key | Supplied by application | Match original key; supported mutable keys can be changed explicitly |
| Explicit Int32/Int64 identity | DB assigns value | Immutable after insert; refresh committed key |
| Ordinary mapped field | Application value | Full or changed-column update; null/type respected |
| Computed member | Not assigned by user | Refreshed from persisted row, not included in SET |
| Supported concurrency version/token | Initialized/generated according to supported mapping | Original token participates in predicate; new committed value returned |
| NotMapped | Not persisted | Application-only, not a query or SQL target |

A key generated by the database is not known at AddNew. Avoid using the default zero key to load or create a dependent row until the master is committed, except when explicitly using the dependent Unit of Work's generated-key binding. For mutable assigned keys, the original committed key remains the locator for update and deletion. When the database rejects a new key because it conflicts with another record, preserve the edit buffer and tell the user why the update did not succeed. Never replace the old shadow with a proposed key before commit.

Concurrency is optimistic. The original row carries a supported concurrency token when configured; it is compared in the actual write predicate along with original key and authorization scope. A stale, missing or inaccessible row is not a successful write. A datetime field called Timestamp should not be confused with a supported concurrency token. Configure one supported numeric Int64 version or database-generated binary timestamp according to the provider and schema. Test the actual storage type and increment/refresh behavior.

Use changed-column updates when only a defined subset has changed. This does not remove the need for original-key/token matching. It is useful for large records and explicit batch edits, and helps restrict actual write member authorization. A full update may assign more fields than a changed-column update. Computed and identity fields are never ordinary user assignments. If the view displays generated columns or tokens, refresh them from the committed result instead of calculating them in the screen.

## Metadata resolution and the generated runtime

EntityMap is the stable mapping description used for field names, key information and operation preparation. EntityRuntime resolves the model's execution strategy: mapping, typed access, validation, cloning and comparison. Conventional resolution provides compatibility with ordinary models. Generated metadata is an explicit opt-in and is useful for repeatedly accessed entities and for trimming/AOT-compatible Core paths. It is not a global switch that rewrites arbitrary application reflection.

Use the SourceGenerators analyzer included as a build-time asset in each consolidated package (or reference the analyzer project in source builds), mark supported entities with GenerateEntityMetadata, and use the explicit generated runtime when constructing ViewModels or using the metadata-specific APIs. For example, the runnable walkthrough uses EntityRuntime<T>.GetGenerated() to demand the registered generated runtime rather than silently relying on a fallback. Build errors or unsupported annotation/layout diagnostics should be addressed at the model definition, not hidden by using reflection where an AOT requirement exists.

An application using custom model metadata must preserve the same essential invariants: consistent mapped names and key order, detached clones (including mutable byte arrays), reliable equality and changed member detection, correct validation and safe handling of nullable fields. Returning the same mutable object from a clone operation violates the repository, editing and reconciliation contract.

Metadata is shared/reused where possible; model instances and current edit state are not shared. Distinguish the cache of immutable mapping/access information from a cache of records. A metadata cache saves discovery; it does not cache database results or provide coherence across concurrent users.

## Repository factory selection and lifetime

Construct DatabaseOptions with the intended provider, trusted connection string and optional timeout. Use the DapperRepositoryFactory, EfRepositoryFactory or HybridRepositoryFactory at composition time. Application business code should ordinarily consume the typed repository/session interfaces, not select an ORM inside a button handler.

Dapper uses parameterized SQL with a provider dialect; EF uses its provider and mapped context, including relational paths where necessary to preserve compatible SQL and authorization semantics. Neither promises that every feature of the underlying engine is accessible through the portable API. EF tracking is not a requirement for using a Passero ViewModel, and changing Dapper to EF does not mean replacing detached editing with tracking. In hybrid mode both actual engines can be used, routing is explicit per model and composition is fixed for the factory.

A repository created for one model can perform many standalone operations. Standalone ApplyAndReturnAsync is a local transaction, not a stage in an implicit session-wide transaction. A successful return includes committed clones; it does not update the caller's original objects. Use a Unit of Work when independent model writes must succeed or fail together. See the dedicated Hybrid ORM chapter for mixed routing and shared connection details.

## Designing a relational deployment

The provider/engine matrix is tested on SQLite, SQL Server, PostgreSQL, Oracle and MySQL. SQLite is useful for a fast local disposable fixture; it is not a substitute for provider-specific integration tests. Differences include physical types, generated-key behavior, quoting, parameter binding, null ordering, timestamp conversions, collations, transactions and provider-specific constraint semantics.

| DBMS | Important verification |
|---|---|
| SQLite | Local file isolation, foreign-key constraints, identity, type affinity and transaction boundaries |
| SQL Server | Identity/computed refresh, actual concurrency token schema, trigger/output behavior, correct schema |
| PostgreSQL | Quoted aliases/case, timezone mapping; UTC DateTime for timestamp with time zone in the tested fixture |
| Oracle | Quoted aliases, provider parameter binding by name and relational generated values |
| MySQL | Exact signed/unsigned numeric mappings; byte in the fixture uses TINYINT UNSIGNED; connection-string compatibility of each engine |

The use of common annotations helps both engines understand the same application model; it does not normalize the entire SQL language or all database types. Test literal and case-sensitive searches against the chosen collation, test null comparisons, and include appropriate indexes for key and sort. Database schema constraints remain authoritative. Do not assume one DBMS's computed column syntax, timestamp semantics or identity-return clause is portable.

Use vendor-specific connection settings outside the model. The tested mixed MySQL transaction uses EF's connection provider for the shared transaction, not a second independent Dapper connection. In all provider combinations, the connection and transaction must refer to the same actual local database. Use the existing integration fixture patterns for isolation before adding application-specific DDL.

## Custom repositories and projections

When implementing IPasseroRepository for an existing API or specialized store, reproduce the portable contract rather than proxying arbitrary query text. Validate input, return independent typed results, apply cancellation at safe boundaries, and do not report a known rollback if the remote outcome is uncertain. Implement the stronger return-values and changed-column interfaces where the editor requires those capabilities. An adapter that cannot support generated return values or transactional batch writes should make that limitation explicit.

Custom read-only SQL is useful for approved joins, aggregate projections and specialized searches that do not fit single-entity criteria. Define a separate projection type and trusted SqlQuerySpec, parameterize values, specify deterministic unique ordering for composed pages, and treat it as read-only. Do not use a projection to bypass required entity member grants. In protected mode the exact approved query instance is part of the authorization contract. A provider-neutral expression API does not parse or safely authorize arbitrary SQL fragments.

## Verification checklist for new models

- Map every persistent property and key to the intended physical column; verify all required/generated fields.
- Confirm null, Unicode, length, decimal precision and date/time semantics using the real DBMS, including database-level constraints.
- Test New, Save, reload, edit, Undo and Delete; compare generated key and token values to an independent authoritative read.
- Test mutable assigned keys, stale originals and concurrent edits. Confirm that a failed write preserves the previous committed state.
- Test criteria against CLR names with physical aliases, sorting at page boundaries, and custom projections if enabled.
- Test denied reads/writes, row scopes and changed-column grants if authorization is configured.
- Run the same tests with each routed ORM and, if used, an atomic mixed Unit of Work. Include a forced rollback after multiple operations.
- Test the generated metadata route independently from conventional resolution. Test actual target deployment paths rather than inferring AOT compatibility from successful JIT tests.

For the generated metadata strategy and deployment evidence, see [AOT evaluation](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F04.1-AOT.md). For exact declarations, use the generated catalog at the end of this manual.

## F22.1.2 — Persistence recipes

### P01 — Route models through Hybrid

Use the Hybrid regression fixture with its existing mapped models and provider options. Keep routing configuration immutable for the work scope.

[Original source at 0.31.0, lines 23–40](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/HybridTests.cs#L23-L40). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var detailEngine = masterEngine == OrmEngine.Dapper ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
Dictionary<Type, OrmEngine> routes = new()
{
    [typeof(Customer)] = masterEngine,
    [typeof(VersionedRecord)] = detailEngine,
    [typeof(F08Detail)] = detailEngine,
    [typeof(F08Leaf)] = detailEngine,
    [typeof(F08Master)] = masterEngine
};
var factory = new HybridRepositoryFactory(options, routes, masterEngine);
routes[typeof(F08Master)] = detailEngine; // factory snapshot, not mutable host state
Check(factory.GetEngine<F08Master>() == masterEngine &&
    factory.GetEngine<F08Detail>() == detailEngine &&
    factory.GetEngine<CompositeRecord>() == masterEngine, "explicit and fallback routing");
Check((factory.Create<F08Master>() is DapperRepository<F08Master>) == (masterEngine == OrmEngine.Dapper) &&
    (factory.Create<F08Detail>() is EfRepository<F08Detail>) == (detailEngine == OrmEngine.EntityFrameworkCore),
    "actual repositories (not an enum-only switch)");
Check(factory.CreateSqlQuery<F08Master>() is not null, "SQL factory capability");
```

**Expected outcome:** The fixture verifies model routing and the configuration snapshot; changes to caller configuration do not silently change existing routing.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### P02 — Shared Hybrid transactions and master/detail

Use the fixture's existing Hybrid factory and initialized database. The preceding full fixture runs reuse UnitOfWorkTests and MasterDetailTests in both engine directions; the excerpt focuses on one session's linked editors and QBE.

[Original source at 0.31.0, lines 49–78](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/HybridTests.cs#L49-L78). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
// A single session owns differently routed repositories and a master/detail editor.
var context = new PasseroSessionContext(Guid.NewGuid());
await using var session = new PasseroSession(context, factory);
var master = session.CreateViewModel<F08Master>();
var detail = session.CreateViewModel<F08Detail>();
Check(master.SessionContext == detail.SessionContext &&
    master.Repository.GetType() != detail.Repository.GetType() &&
    (master.Repository is DapperRepository<F08Master>) == (masterEngine == OrmEngine.Dapper) &&
    (detail.Repository is DapperRepository<F08Detail>) == (detailEngine == OrmEngine.Dapper) &&
    session.SupportsSqlQueries && session.SupportsUnitOfWork, "one session owns both engines");
var key = new ForeignKeyBinding(nameof(F08Master.Id), nameof(F08Detail.MasterId));
using var coordinator = new MasterDetailCoordinator<F08Master, F08Detail>(master, detail,
    item => new QuerySpec(Filters: [new(nameof(F08Detail.MasterId), item.Id)]), [key]);
await master.LoadAsync();
master.AddNew();
master.ModelItem!.Mark = 100;
await master.SaveAsync();
Check(master.LastOutcome == OperationOutcome.Committed, "master saved");
await coordinator.RefreshAsync();
Check(coordinator.IsSynchronized && detail.Count == 0, "detail scope");
detail.AddNew();
Check(detail.ModelItem!.MasterId == master.ModelItem!.Id, "master key mapped");
detail.ModelItem.Mark = 101;
await detail.SaveAsync();
Check(detail.LastOutcome == OperationOutcome.Committed, "detail saved");
var qbe = QbeQuery<F08Detail>.ForEntity(fixedQuery: new QuerySpec(
    Filters: [new(nameof(F08Detail.MasterId), master.ModelItem.Id)]));
var lookup = new QbeSession<F08Detail>(qbe, detail.Repository);
var preview = await lookup.PreviewAsync(qbe.Build([]));
Check(preview.Single().Mark == 101, "mixed detail QBE");
```

**Expected outcome:** The fixture verifies dependent persistence and query behavior across routed models.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### Persistence troubleshooting

If a model cannot be written, inspect its keys, generated/computed fields and concurrency mapping before changing the ViewModel. If providers disagree, reproduce with the same model and database schema and run the complete fixture on each provider; SQLite success does not imply dialect equivalence. Keep a single authoritative model mapping, and use the generated/reflection checks for metadata parity.

# Unified Execution Result

F21.3.4 introduces one result contract for application code using repositories,
ViewModels, units of work and both navigator adapters. Baseline remains 0.31.0.
The existing throwing APIs, transaction boundaries, provider routing and
lifecycle events are retained. The result APIs are explicitly opt-in.

## Contract and migration from Dev

PasseroFramework.Dev uses Success (0), Warning (1) and Failed (2), where a
warning is still successful, and supplies a typed Value, context, message,
exception and conversion to an untyped result. NT retains those concepts with
immutable execution metadata, an explicit OperationOutcome, ErrorKind, HasValue,
CleanupError, IsCommitted, IsCanceled and RequiresReconciliation. The typed
result derives from ExecutionResult; ToExecutionResult preserves metadata and
payload, including a legitimate default/null payload. Failure does not expose
a provisional typed payload. NT does not emulate mutable Reset/Set, VB runtime
error state, or arbitrary DLL error/debug information. The original exception
is preserved for trusted diagnostics and ThrowIfFailed rethrows it with its
stack; message-only failures throw InvalidOperationException.

ResultMessage is a safe fixed summary, not a provider exception message.
Never serialize Exception, CleanupError, or arbitrary Value to an untrusted
client or write them to an unsanitized log; exception text may contain database
details and model values. The result API performs no additional query, write,
retry, or transaction; its result is not an authorization grant.

| Outcome | Severity | Meaning |
| --- | --- | --- |
| Succeeded | Success | Read or local transition completed |
| NoOp | Warning | No persistence or transition performed |
| Committed | Success (Warning on cleanup error) | Transaction committed |
| Vetoed / Canceled | Failed | Operation did not complete as requested |
| Failed / RolledBack | Failed | Failure; rollback is confirmed only when reported |
| CommitOutcomeUnknown / RollbackFailed | Failed | Do not blindly retry; reconcile first |
| CommittedNeedsReload | Failed | Database committed, local publication did not complete |

Use ErrorKind to distinguish validation, authorization, concurrency, cancellation
and other errors. Cancellation is a failed result on the new APIs, not a
successful empty payload. The older methods still propagate exceptions.
If cancellation occurs after commit is attempted, an uncertain outcome takes
precedence; cancellation cannot erase a known commit. A canceled write with
confirmed rollback reports RolledBack and IsCanceled. Cleanup failure after
a known commit is a warning, not an instruction to retry. An explicit rollback
returns the transaction's RolledBack outcome, not a successful commit.

## Repository

All repository contracts support additive extension methods. Native Dapper
and EF implement IExecutionResultRepository for exact write-boundary metadata;
Hybrid returns the same native instances according to its model routing table.
Custom repositories keep their existing interfaces and behavior; when they
throw an ordinary exception, rollback cannot be inferred. Custom SQL and
changed-column methods preserve their existing capabilities and authorization.

```csharp
var query = await repository.QueryWithResultAsync(new QuerySpec(), ct);
if (query.Success && query.HasValue)
    UseRows(query.Value!);
else
    ShowMessage(query.ResultMessage);

var saved = await repository.ApplyAndReturnWithResultAsync(changes, ct);
if (saved.RequiresReconciliation)
    RequireReload();
else if (saved.Success && saved.IsCommitted && saved.HasValue)
    UseRows(saved.Value!);
if (saved.Warning || saved.Failed)
    ShowMessage(saved.ResultMessage);
```

Other methods: QuerySqlWithResultAsync on ISqlQueryRepository, ApplyWithResultAsync
on IPasseroRepository, and ApplyChangedWithResultAsync on IPartialUpdateRepository.
Empty native writes are NoOp. Custom repositories still execute their own
implementation. Results are per invocation, never mutable shared repository
state. Typed row values retain existing repository ownership semantics.

## ViewModel and collection editing

LoadWithResultAsync, LoadSqlWithResultAsync, ReloadWithResultAsync,
ReconcileWithResultAsync, SaveWithResultAsync, DeleteWithResultAsync,
SaveBatchWithResultAsync, SaveCollectionWithResultAsync and
ExecuteWithResultAsync delegate to the established operations. Batch and
collection results carry the number of changed rows on success, including
zero for a no-op. A staged collection delete is Succeeded, not Committed.

LastExecutionResult is the last completed transition/no-op snapshot (also
accessible through IViewModel); initially null. Legacy LastOutcome,
LastOperationError, WasOperationCanceled, and event ordering/meaning remain.
TransitionFinishedEventArgs.ExecutionResult contains the same metadata snapshot.
The snapshot is set before the existing LastOutcome property notification;
there is no separate PropertyChanged event for LastExecutionResult, preserving
the established binding-notification count and ordering.
An early preflight rejection is returned by the new method without replacing
an in-flight or previously completed transition result. Cancellation requests
are not completed cancellations; await the actual operation. A failed
validation or veto does not modify committed shadows; a known commit is
published before reporting success even if a cancellation arrives late.
Reconciliation remains mandatory after uncertain persistence or publication.

## Unit of work

```csharp
await using var uow = factory.CreateUnitOfWork();
var handle = uow.Enqueue(changes);
var result = await uow.CommitWithResultAsync(ct);
if (result.RequiresReconciliation)
    RequireReload();
else if (result.Success && result.IsCommitted)
    UseRows(handle.Values);
if (result.Warning || result.Failed)
    ShowMessage(result.ResultMessage);
```

The same single-use transaction is used by Dapper, EF and Hybrid. Results on
queued handles remain inaccessible until the entire unit commits. A second
commit returns failure without replacing the original terminal result.
LastExecutionResult captures terminal commit/rollback and cleanup metadata.
Existing CommitAsync and Rollback retain their contracts.

## Presentation

Both Wisej.NET and WinForms-NT use the shared DataNavigator. Existing
ExecuteWithResultAsync and SelectPositionAsync return NavigatorResult with
the original action and disposition, plus ExecutionResult. Use
ExecuteWithExecutionResultAsync or SelectPositionWithExecutionResultAsync
for the common contract directly, and LastExecutionResult for the last
published navigator result. Unavailable actions are failed with Unavailable;
an editor-only discard/no-op or cancellation request is a warning, not a
database commit. A VM transition result, when available, is carried through
unchanged. Legacy Error and ActionFinished notifications are retained.

## Verification and deployment

Regression coverage includes no-op, typed values, validation, original exception,
concurrency rollback, cancellation, known/unknown commit, cleanup warning,
collection count, UnitOfWork publication and both shared UI adapters. The
existing SQLite and LIVE suites run the native result contract for both engines,
and SQLite additionally exercises Hybrid routing. The documentation workflow
builds the consolidated Markdown, PDF and CHM. No dependency, NuGet baseline,
designer file or deployment target is changed. Full WinForms-NT browser
WebAssembly AOT remains excluded under the accepted F21.2 limitation.

## F22.1.10 — Result-first application recipes

The 0.31.0 contract is unchanged. For new business and UI code, prefer the returned
result over inspecting a shared last-operation property. Keep throwing APIs for
explicit exception-based composition, tests of compatibility, or operations
without a result counterpart. These snippets assume the typed repository, editor,
UI/status callback or cancellation token has already been composed as shown in
the runnable walkthrough. They use public APIs only.

### R01 — Typed reads, cancellation and empty results

```csharp
ExecutionResult<IReadOnlyList<Customer>> result =
    await repository.QueryWithResultAsync(new QuerySpec(), ct);
if (result.IsCanceled)
{
    Console.WriteLine("Read canceled.");
    return;
}
if (result.Failed || !result.HasValue)
{
    Console.WriteLine(result.ResultMessage);
    return;
}
// A successful empty collection is not a failure or a canceled read.
foreach (var customer in result.Value!)
    Console.WriteLine(customer.Name);
```

Pass the operation token down through every awaited call. A cancellation request
is not a terminal result: await the original task. Do not equate
CancellationToken.IsCancellationRequested with rollback or safe retry.
A known commit or unknown commit outcome takes precedence over late cancellation.

### R02 — Inspect a save without hiding a warning or a conflict

```csharp
ExecutionResult saved = await vm.SaveWithResultAsync(ct);
if (saved.RequiresReconciliation)
{
    // Stop additional writes. Verify authoritative data with an authorized query.
    Console.WriteLine(saved.ResultMessage);
    return;
}
if (saved.IsCanceled)
{
    Console.WriteLine("Operation canceled.");
    return;
}
if (saved.ErrorKind == ExecutionErrorKind.Concurrency)
{
    // Do not overwrite another user's edits or silently discard this buffer.
    Console.WriteLine("Record changed. Compare with current database values.");
    return;
}
if (saved.Failed)
{
    Console.WriteLine(saved.ResultMessage);
    return;
}
if (saved.Warning)
    Console.WriteLine(saved.ResultMessage);
if (saved.IsCommitted)
    Console.WriteLine("Committed.");
// NoOp is a successful warning, not a database write.
```

A concurrency conflict is distinct from a busy editor. Keep the user's intended
changes, read the current authorized record and let the user resolve conflicts
against a fresh original before staging a new edit. The repository's optimistic
concurrency protection remains in force. Do not retry the same stale snapshot.

### R03 — Reconcile after an uncertain or unpublished commit

An explicit recovery action, after verifying the affected business identifier
against authoritative data and obtaining any required user decision:

```csharp
if (vm.RequiresReconciliation)
{
    ExecutionResult recovered = await vm.ReconcileWithResultAsync(ct);
    if (recovered.Failed || vm.RequiresReconciliation)
    {
        Console.WriteLine(recovered.ResultMessage);
        return;
    }
    Console.WriteLine("Editor reconciled; review the refreshed state.");
}
```

An old filtered page may not include the affected record. The explicit recovery
load is not proof of whether a previously ambiguous transaction committed; use a
separate authorized read with the relevant business key. For repository or UoW
results without a VM, reconcile through the application using a fresh authorized
scope. Do not reuse a completed Unit of Work. CommittedNeedsReload is a failed
result with IsCommitted true; do not resend the original write.

### R04 — Typed batch and collection counts

```csharp
ExecutionResult<int> batch = await vm.SaveBatchWithResultAsync(edits, ct);
if (batch.RequiresReconciliation || batch.Failed || !batch.HasValue)
{
    Console.WriteLine(batch.ResultMessage);
    return;
}
if (batch.Warning) Console.WriteLine(batch.ResultMessage);
Console.WriteLine($"Changed rows: {batch.Value}");
```

For collection editing, use SaveCollectionWithResultAsync instead, while in
collection mode. Zero with HasValue is a legitimate no-op count; zero/default
without HasValue is not a successful count. In either mode, check IsCommitted
before reporting a database change.

### R05 — Both UI adapters and the shared navigator

```csharp
navigator.ActionFinished += (_, result) =>
{
    ExecutionResult execution = result.ExecutionResult;
    if (execution.Warning || execution.Failed)
        Console.WriteLine(execution.ResultMessage);
    // Inspect result.Disposition for unavailable/cancel request/editor actions.
    // Respect navigator.RequiresReconciliation before enabling more writes.
};
```

This event-based pattern works for the one-context and multi-context navigator.
When invoking manually, await ExecuteWithResultAsync and inspect its
ExecutionResult; single-context variants also provide ExecuteWithExecutionResultAsync.
Keep the existing editor adapter, designer, validation controls and state guards.
For Wisej and WinForms-NT, do not block the UI context or dispatch recursively
from ActionFinished. Do not send raw Exception/CleanupError to the browser or
show provider diagnostics in end-user status. Keep trusted logging separate.

### R06 — Verification and audit disposition

| Surface | Preferred use / retained contract |
| --- | --- |
| Minimal sample, practical MVVM workbook and executable walkthrough | Result-based load/save/delete/reload, typed queries and batch, UoW commit; both engines; no-op/canceled query checks. |
| Models, persistence, Hybrid and query chapter | Typed repository result extension methods for new callers; native writes preserve actual engine/transaction metadata. Pinned SQL/provider regression excerpts retain original throwing calls. |
| Editing, transactions, collection | Result-based writes and counts; pinned unit/rollback regression code remains exception-based where testing legacy behavior. |
| QBE and lookups | QbeResult and its ExecutionResult for CompleteResultAsync; PreviewAsync, ApplyAsync, RecordLookup and navigator selection retain their respective specialized contracts. |
| UI and binding | NavigatorResult.ExecutionResult plus disposition; do not replace the toolbar or coordinator contract with a generic wrapper. |
| Sessions, authentication and authorization | Result-based editor loads; session creation/disposal, host authentication, policy and explicit exception tests retain their existing contract. |
| Reporting and barcode | Render/preview/export, read events and serial transport retain their existing contracts; no pretend generic success result. |
| Pubs and PasseroDemo, Wisej.NET / WinForms-NT | Shared page loads and navigator results, shared atomic service commits, scaffold smoke typed repository reads; existing smoke assertions and designers retained. |
| Operations, migration, API and quickstart | Result-first guidance, safe status, authoritative recovery and legacy compatibility. |
| Historical phase notes and pinned F22.1 source excerpts | Retained as original evidence; they intentionally include exception-throwing API tests and are not the preferred new application idiom. |

DEV's existing mutable result type was reviewed (Passero.Framework.ExecutionResult.cs).
NT already provides an immutable, richer implementation; do not port Reset/Set
or add new result factories, wrappers or runtime dependencies as part of this phase.
The manual export uses this chapter plus the updated source-backed examples.

# Application development and transactions

## Designing an editor

Start with the model and repository; an editor is a separate application concern. A typical editor has a row query, a display of committed results, a current record form, validation output, and commands. You can instantiate a portable ViewModel and operate on it without a graphical interface. The full executable walkthrough shows this sequence in a disposable database for both engines. In a UI, use the matching adapter and navigator described in the presentation chapter.

The ViewModel maintains an independent edit buffer, a committed original and a selected committed-row position. Bind the input controls to ModelItem, not to an item in ModelItems. In default single-record mode, treat ModelItems and ModelItemsShadow as detached committed snapshots. The opt-in collection mode described below instead exposes live working objects through ModelItems; ModelItemsShadow remains detached. Position is zero-based; an empty editor or New has no existing committed position. Count describes the committed list. Editing changes do not replace the committed grid row until the repository reports a successful commit.

| State | Current record | Typical operations |
|---|---|---|
| Empty | No committed selected row | Explicit load, add if authorized |
| Browsing | Selected committed row, detached buffer | Navigate, edit, add, delete, reload |
| Editing | Buffer with proposed changes | Validate, save, undo; resolve changes before navigating |
| Adding | Fresh uncommitted instance | Initialize, enter fields, validate, save or undo |
| ReadOnly | SQL projection/read-only context | Read or navigate as permitted; no persistence |

This is a conceptual state table: use CanExecute and the actual navigator result rather than coding UI enablement from this table alone. Busy, dirty, authorization and reconciliation constraints are additional dimensions. Busy describes an operation in progress rather than another durable record state. A read-only authorization grant can prevent writes even if the buffer's state is Browsing.

## Implementing the CRUD interaction

The following pseudocode illustrates the sequence; actual repository and model initialization is in the executable walkthrough. Always execute and await a command on the owning context.

```csharp
var loaded = await vm.LoadWithResultAsync(new QuerySpec(), ct);
if (loaded.Failed || loaded.Outcome != OperationOutcome.Succeeded) return;
vm.AddNew();
vm.ModelItem!.Name = "Example";
vm.NotifyEdited();
vm.ValidateCurrent();
ExecutionResult saved = await vm.SaveWithResultAsync(ct);
Console.WriteLine(saved.ResultMessage);
if (saved.RequiresReconciliation) return; // Verify and reconcile before another write.
if (!saved.Success || !saved.IsCommitted) return; // Includes no-op warnings.
```

AddNew creates a new instance and raises the supported synchronous initialization hook before publication. Set default values in model construction or the trusted new-item hook. A master/detail coordinator can supply the known parent key; do not clone the previous selected row as a default New item. For assigned keys, collect a valid key before Save. For identity keys, wait for the committed result.

For an existing row, establish the editing transition, update the current typed buffer and notify that fields changed, particularly with plain POCOs. ViewModel detects changed members by comparison with the original. When binding uses an explicit delegate adapter, the adapter stages user input and publishes it in the appropriate buffer. UI-specific conversion errors (such as invalid numeric text) must be resolved separately from model validation.

Undo is an in-memory operation. In Editing, restore the committed original; in Adding, discard the uncommitted item and return to appropriate committed state. Undo must not issue an inverse SQL update. Navigation should not silently convert dirty input into a save or overwrite it. A host should explicitly confirm user intent to save, discard or stay, then issue the corresponding operation. Reload reapplies the current query, while Load with an explicitly new QuerySpec can change scope. Do not ignore pending conversion errors in controls that have not yet written into ModelItem.

Save validates the model and delegates to the repository. On a known committed return, publish fresh generated keys, computed values, concurrency token and the committed shadow. If data access returns a committed result outside a previously filtered query, the host may need an explicit scope reload according to its business needs. Avoid inventing a second implicit write to synchronize UI state.

Delete operates against a clean current committed record and original key/token. A confirmation dialog is an application decision; it does not replace authorization or concurrency checks. If the record has children, enforce database/application deletion policy explicitly. The framework does not infer a cascade from the currently displayed details.

## Validation, outcomes and reconciliation

Use DataAnnotations and IValidatableObject for portable rules, including multi-field model constraints. Model validation helps users detect problems before attempting I/O; the repository still validates and authorizes independently of the form. A required field, a conversion error, a duplicate database key and a denied operation require different user feedback.

Inspect the returned ExecutionResult from each operation, or NavigatorResult.ExecutionResult for UI dispatch. LastOutcome remains available for legacy code. In particular distinguish these situations:

| Situation | What remains true | Appropriate application response |
|---|---|---|
| Successful Read/Move | Current state published; no write implied | Refresh dependent displays using actual position/revision |
| Successful committed Save | Database commit known | Display committed values, not the pre-save source |
| NoOp (successful warning) | No write was performed | Remain in current interaction; do not claim a commit |
| Veto (failure) | Requested action not performed | Remain in current interaction, explain the veto |
| Validation or ordinary precommit failure | Prior committed state is protected; edits may remain | Explain and permit explicit correction or cancellation |
| Cooperative cancellation | Requested operation stopped at a supported boundary | Inspect outcome, do not roll back a known commit in memory |
| Commit outcome unknown or committed result cannot be published | Local editor cannot safely infer persisted state | Block more writes, verify authoritative data and reconcile |
| Observer failure after known commit | Commit remains committed | Diagnose notification failure separately, refresh presentation |

A transition-request handler may veto synchronously; handlers should be fast and must not recursively dispatch the command. Terminal events reflect the actual terminal outcome, including unsuccessful outcomes. Observe LastObserverError separately; notification failure must not become a duplicate insert. A persistence hook is different from a UI event: it operates on trusted copies and can veto before commit, but is not a way to modify the live UI.

If cancellation or a lost database connection occurs at the commit boundary, subsequent rollback success cannot prove the original commit never happened. ReconcileWithResultAsync (or legacy ReconcileAsync) is an explicit reload/recovery operation and succeeds only when fresh staging completes. A filtered/paged query may not include the affected record, so use a separate authorized authoritative read/business identifier where necessary to determine the result. Never automatically retry an ambiguous insert. Idempotency/business request identifiers, if used, are application/database concerns.

## Batch edit of records

Batch editing is useful when a user changes a set of existing displayed records and wants one atomic operation. Stage each through CreateBatchEdit with its independent original and proposed values. Do not change the ModelItems collection directly. SaveBatchAsync validates input, rejects duplicate/stale positions, requires the appropriate partial update capability and commits the changed-column batch. A stale RowsRevision or mismatched original means the staged edit may refer to a different displayed database state; do not remap positions heuristically.

After a failed batch, keep the application staging data where safe and present the error. A new edit can be prepared from fresh rows after reconciliation or reload. If a batch has no effective changes, treat its result accordingly rather than assuming rows were updated. The single-row editor and the batch editor should not be used concurrently against the same selection.

## Native collection editing (F21.3.3)

Call BeginCollectionEdit on a clean mapped editor backed by a repository that
implements ICollectionChangeRepository. ModelItems then exposes live working
objects and ModelItemsShadow holds detached original snapshots in committed order.
New and Delete stage structural changes, Move selects without discarding other
working edits, and SaveAsync or SaveCollectionAsync commits the mixed changes
atomically. Undo discards the collection; UndoCollectionRow restores a working row
and RestoreCollectionRow restores a staged deletion by committed position. Count
describes working rows, while CommittedCount describes originals. EndCollectionEdit
requires clean state; a clean reload retains collection mode. Custom SQL and the
legacy detached batch editing API are not available in collection mode.

See the [collection editing guide](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.3.3-Collection-Editing.md) for the example,
validation, transaction ordering, recovery, authorization and grid integration.

## Multi-model transactions

Use a Unit of Work when a business action spans multiple typed models, even if they happen to have separate screens. A normal repository Save or ViewModel Save is already a transaction; sequential saves are not atomic together. Creating two repositories from one session does not enlist their standalone operations in one transaction. Explicitly queue the changes into a unit and call CommitAsync once.

```csharp
await using var uow = factory.CreateUnitOfWork();
var customer = uow.Enqueue<Customer>([new(ChangeKind.Insert, newCustomer)]);
var invoice = uow.Enqueue<Invoice>([new(ChangeKind.Insert, newInvoice)]);
var commit = await uow.CommitWithResultAsync(ct);
Console.WriteLine(commit.ResultMessage);
if (commit.RequiresReconciliation || !commit.Success || !commit.IsCommitted) return;
var committedCustomer = customer.Values.Single();
var committedInvoice = invoice.Values.Single();
```

This example assumes the caller has composed a factory implementing IUnitOfWorkFactory and supplied prepared typed records. Values are independent detached copies and accessible only after the whole unit commits. A Unit of Work is single-use; do not return it to a pool or try to enqueue new writes after it completes. On disposal while pending, queued changes are discarded without opening a connection.

### Dependent keys and explicit ordering

A dependent write can refer to an earlier result handle and one parent input index. The engine retrieves the parent's generated or assigned key internally and maps the complete primary key into the child snapshot before child validation/write. Multiple levels and fan-out are supported by explicit mappings; the unit cannot create a forward or cross-unit dependency cycle. The exact API example:

```csharp
await using var uow = factory.CreateUnitOfWork();
var orders = uow.Enqueue<Order>([new(ChangeKind.Insert, order)]);
var lines = uow.EnqueueDependent<Order, OrderLine>(
    orders, 0, [new(ChangeKind.Insert, line1), new(ChangeKind.Insert, line2)],
    new ForeignKeyBinding(nameof(Order.Id), nameof(OrderLine.OrderId)));
var allocations = uow.EnqueueDependent<OrderLine, Allocation>(
    lines, 1, [new(ChangeKind.Insert, allocation)],
    new ForeignKeyBinding(nameof(OrderLine.Id), nameof(Allocation.LineId)));
var commit = await uow.CommitWithResultAsync(ct);
Console.WriteLine(commit.ResultMessage);
if (commit.RequiresReconciliation || !commit.Success || !commit.IsCommitted) return;
var committed = allocations.Values.Single();
```

Map every primary-key component exactly once, with distinct writable mapped target members and compatible underlying CLR types. Generated/concurrency/computed targets are not valid mappings. Preserve the child's original snapshot for an update. Order deletes child-first using ordinary enqueue operations. The framework does not infer relationship navigation properties or cascade graph changes, and a dependent batch maps one parent row.

### Transaction boundaries and hybrid routing

All inputs are cloned at enqueue, not taken as mutable live editor references. Execute changes in queue order, prepare/validate each dependent record after key mapping, stage generated results, recheck authorization at the documented boundary, and commit only once. If a later insert fails, earlier inserts in the same unit are rolled back; handles cannot expose a successful prefix. On cancellation before commit, rollback is attempted without the canceled operation token. Commit itself is deliberately not cancelable. Commit failure yields an unknown outcome rather than a false rollback claim. CleanupError preserves secondary errors without replacing the primary failure.

A Dapper-only unit uses one Dapper-owned connection/transaction, and an EF-only unit uses its owning context and shared enlistment. The F21.3.1 optional Hybrid factory routes each operation to its native repository implementation within one EF-owned relational connection/transaction. The user-specified ordered execution works across model routes, including child writes that depend on a key produced by the other engine. All routes have the same trusted database options. This is not a distributed transaction, not a combination of two independent standalone commits, and not an arbitrary EF DbContext/Dapper connection enlistment service. The dedicated Hybrid chapter describes provider verification.

### Returning to the UI after multi-model work

The unit does not automatically synchronize an open master/detail editor. A result handle reflects the value at its operation's execution point, not every later update to that record within the same unit. Consume committed handles explicitly; identify affected editor queries and reload those clean contexts in an awaited order. If a user has pending editor input, resolve it before starting the business action. A successful commit with a failed reload still means the database action committed. Mark the presentation stale, diagnose the refresh failure and do not resubmit the write.

For all transactions, use a unique test data set and test both successful and failing later actions. In hybrid tests, choose a parent and child routed to different engines, verify both from fresh repositories, and force a constraint failure after a preceding successful DML. Verify no published result and no persisted partial prefix. This is stronger evidence than observing that two ORM methods returned normally.

## Result-based operations

Use SaveWithResultAsync, SaveCollectionWithResultAsync, SaveBatchWithResultAsync and CommitWithResultAsync for explicit transaction outcomes. Check IsCommitted, HasValue and RequiresReconciliation; a no-op is a successful warning, not a commit. Existing throwing APIs are retained. See [Unified Execution Result](#unified-execution-result).

## F22.1.3 — Safe editing and transactional recipes

### E01 — Commit multiple models atomically

Use the unit-of-work fixture, its seeded entities, and the same unit-of-work factory for the participating models. Queue snapshots first; commit once.

[Original source at 0.31.0, lines 60–89](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/UnitOfWorkTests.cs#L60-L89). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var customer = new Customer { Id = 6001, Name = "F07 customer", City = "Rome" };
var version = new VersionedRecord { Name = "F07 generated" };
var composite = new CompositeRecord { Tenant = 6001, Code = 1, Label = "F07 composite" };
Customer committedCustomer;
VersionedRecord committedVersion;
CompositeRecord committedComposite;
await using (var uow = factory.CreateUnitOfWork())
{
    var a = uow.Enqueue<Customer>([new(ChangeKind.Insert, customer)]);
    var b = uow.Enqueue<VersionedRecord>([new(ChangeKind.Insert, version)]);
    var c = uow.Enqueue<CompositeRecord>([new(ChangeKind.Insert, composite)]);
    Check(!a.IsCommitted && !b.IsCommitted && uow.State == UnitOfWorkState.Pending, "pending results hidden");
    await Expect<InvalidOperationException>(() => Read(a));
    customer.Name = "Caller mutation";
    await uow.CommitAsync();
    Check(uow.State == UnitOfWorkState.Committed && a.IsCommitted && b.IsCommitted && c.IsCommitted, "all results published");
    committedCustomer = a.Values.Single();
    committedVersion = b.Values.Single();
    committedComposite = c.Values.Single();
    Check(committedCustomer.Name == "F07 customer" && committedVersion.Id > 0 && committedVersion.Version == 1 &&
        version.Id == 0 && version.Version == 0, "input snapshot and generated propagation");
    var copy = b.Values.Single();
    copy.Name = "Mutation";
    Check(b.Values.Single().Name == "F07 generated", "results are detached");
    await Expect<InvalidOperationException>(() => uow.CommitAsync());
}
Check((await customerRepo.QueryAsync(new(Filters: [new(nameof(Customer.Id), 6001)]))).Single().Name == committedCustomer.Name &&
    (await versionRepo.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Id), committedVersion.Id)]))).Single().Version == 1 &&
    (await compositeRepo.QueryAsync(new(Filters: [new(nameof(CompositeRecord.Tenant), 6001)]))).Single().Code == 1,
    "cross-ORM committed multi-model visibility");
```

**Expected outcome:** The test verifies atomic changes, detached committed snapshots and generated values.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### E02 — Stale concurrency and rollback

Continue the same fixture after the successful commit. A stale concurrency value is intentional; do not bypass it.

[Original source at 0.31.0, lines 91–110](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/UnitOfWorkTests.cs#L91-L110). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
// Update queued customer, then force a stale-version failure in a different model.
var edit = EntityMap<Customer>.Instance.Clone(committedCustomer);
edit.Name = "Must rollback";
var stale = EntityMap<VersionedRecord>.Instance.Clone(committedVersion);
stale.Name = "Stale";
var winner = EntityMap<VersionedRecord>.Instance.Clone(committedVersion);
winner.Name = "Winner";
await versionRepo.ApplyAsync([new(ChangeKind.Update, winner, committedVersion)]);
var currentVersion = (await versionRepo.QueryAsync(new(Filters: [new(nameof(VersionedRecord.Id), committedVersion.Id)]))).Single();
await using (var uow = factory.CreateUnitOfWork())
{
    var a = uow.Enqueue<Customer>([new(ChangeKind.Update, edit, committedCustomer) { UpdateMode = UpdateMode.ChangedColumns }]);
    var generated = new VersionedRecord { Name = "Rollback generated" };
    var b = uow.Enqueue<VersionedRecord>([new(ChangeKind.Insert, generated), new(ChangeKind.Update, stale, committedVersion)]);
    await Expect<DBConcurrencyException>(() => uow.CommitAsync());
    Check(uow.State == UnitOfWorkState.RolledBack && !a.IsCommitted && !b.IsCommitted &&
        generated.Id == 0 && generated.Version == 0, "cross-model rollback and hidden generated values");
    await Expect<InvalidOperationException>(() => Read(b));
    await Expect<InvalidOperationException>(() => uow.CommitAsync());
}
```

**Expected outcome:** The regression exercises rejection of stale writes; inspect the full fixture for assertions and recovery.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### E03 — Undo and batch changes in the walkthrough

Run the complete walkthrough in the Practical MVVM chapter. These operations act on the already initialized customer editor.

[Original source at 0.31.0, lines 54–71](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Walkthrough/Program.cs#L54-L71). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
// 3. Edit/Undo, then update and atomic changed-column batch.
vm.BeginEdit();
vm.ModelItem!.Name = "Unsaved";
vm.NotifyEdited();
Check(vm.IsDirty && vm.ModelItemShadow!.Name == "Ada", "independent shadow");
vm.Undo();
Check(!vm.IsDirty && vm.ModelItem!.Name == "Ada", "undo");
vm.BeginEdit();
vm.ModelItem!.Name = "Ada Rossi";
vm.NotifyEdited();
await vm.SaveAsync();
Check(vm.LastOutcome == OperationOutcome.Committed && vm.ModelItemShadow!.Name == "Ada Rossi", "update");
var second = vm.CreateBatchEdit(1);
var third = vm.CreateBatchEdit(2);
second.Item.Name = "Bruno Bianchi";
third.Item.Name = "Carla Verdi";
Check(await vm.SaveBatchAsync([second, third]) == 2, "atomic batch");
Check(vm.GetModelItem(1).Name == "Bruno Bianchi" && vm.GetModelItem(2).Name == "Carla Verdi", "batch publication");
```

**Expected outcome:** Undo restores staged state; batch changes use the existing persistence path.

**Run:** Both walkthrough commands in the Practical MVVM chapter.

### Failure handling

Distinguish validation, veto, cancellation, concurrency and ambiguous commit using the operation result and editor state. Preserve the staged changes when an operation fails; reconcile ambiguous outcomes with a new authoritative read before retrying. Do not turn a warning into a second insert by blindly repeating Save.

# Query construction, paging and QBE

## Query design

A data-oriented UI normally needs a list query and an exact selection operation. Build the list query as a typed QuerySpec instead of concatenating SQL. Separation between query construction and execution means a query definition can be created, validated, stored or passed between application components without exposing a physical connection. The repository applies any mandatory authorization filters before paging. The filter field is the CLR member name (including case as required by the mapping), not a SQL expression or UI caption; values must be typed for the member.

Filter operators in the public enum and Criterion helpers express comparisons, membership, ranges, null checks and string searches. Refer to the source catalog for all overloads. Compound AND/OR groups allow a tree of criteria rather than forcing each filter into a single global Boolean match. Choose the operator carefully: literal Contains, StartsWith and EndsWith have a different contract from a deliberate LIKE pattern. Validate user input with registered QBE fields; never treat arbitrary field names or SQL fragments as accepted options.

The QueryBuilder<T> API supports typed query construction, explicit ordering, Page for offset/limit and Seek for continuation. Default query limits protect the interactive editor from uncontrolled reads. Application-defined ordering must be deterministic. The engine appends keys as needed to disambiguate equal sort values; this is important even when a user sorts by a non-unique name. A cursor includes the effective ordering, not only the displayed first sort value.

## Offset versus keyset paging

Use offset paging for an ordinary accessible finite result set when the user needs a positional page and the database cost is acceptable. A large offset can become expensive; concurrent changes may shift page boundaries. Use keyset paging for sequential traversal where the ordering/key tuple is stable. Obtain a continuation cursor from the last row of the previous result using its query and metadata, and preserve the same effective ordering and filters for follow-up pages. Mixing a different ordering with an existing cursor is invalid. The framework's cursor is not a guarantee of transaction snapshot consistency across pages.

The walkthrough contains executable code for keyset navigation, typed query and the metadata cursor. Construct a fresh cursor after a query change, model change or explicit reset. If a user changes criteria, reset the page and start a new search rather than applying stale position or cursor state. Index the typical scope and ordering fields on the physical database and measure query plans under realistic conditions. A query with multiple sort fields requires the complete order tuple to move the correct number of records.

## Exact lookup versus search

RecordLookup<T> is a separate service for typed exact equality lookups. A result distinguishes empty, not found, found and ambiguous; do not arbitrarily choose the first record when the business key is not unique. Compound filters allow multiple key components. An exact lookup never parses free-form SQL or silently applies a different filter. For interactive searching or multi-row selection use a QBE form. A successful lookup may display additional information or stage a mapped value into the current edit; it is not a Save.

When a lookup updates more than one field (e.g. sales line title and unit price), stage the mapping atomically against the expected current record via the documented edit/selection API. Check current context again on return from an asynchronous search or modal dialog. A response for the old current item must not mutate the item selected in the meantime. Respect the application restriction that price adoption is on a New sales line, not an implicit change of historical sales prices.

## Query-by-example: architecture

QbeQuery<T> defines the field allowlist, value types, permitted operators and any fixed criteria. A QbeSession<T> joins a definition and repository and optionally a compatible target ViewModel, plus flush/guard callbacks. The user's input is parsed into structured criteria; fixed criteria are ANDed with the user expression. This is independent of the trusted authorization policy which further restricts actual repository execution. A UI fixed criterion is a useful business filter, not an access rule.

A preview is read-only and separate from the loaded editor query. Selecting a result returns detached selected rows; Apply loads a compatible clean target with the query after the required guard. Do not confuse these operations, even when both are exposed in a modal form. Selection positions refer to the current authorized preview; a stale selection or changed query must be rejected. A selection made in a detail pane of a master/detail page should not reload the detail's scope directly, because the coordinator owns that relationship.

## User workflows

1. Open Find on the standard DataNavigator or a specific application command. Define the allowed fields and fixed scope.
2. Enter rules in the query grid or nested builder, choose operators and values, and run Search. Invalid conversion or invalid field/operator combinations must produce validation feedback, not raw database errors.
3. Examine the preview. Change criteria or ordering as needed. Limit the result to a reasonable size; report output is not an unlimited export API.
4. Either apply the verified query to the clean target, accept the chosen record(s) as a lookup, or close/cancel. Cancel is non-mutating.
5. On return, preserve the original editor's ownership rules. For master search, refresh the dependent scope via the coordinator. For lookup adoption, stage the permitted field mapping and ask the user to Save normally.

The QBE grid and expression builder provide different interaction modes with the same typed core. Grid presets may be persisted and reloaded as supported JSON rules; don't persist arbitrary SQL from a form. Presets must be validated against the current registered fields and operators each time. Treat saved criteria as untrusted input, not a saved authorization grant. Export only the currently authorized preview rows and handle reports/exports according to the host's data-handling policy.

## Detailed portable QBE field and rule contract

Two independent filter editors feed the same portable QBE engine:

- QueryGrid: field allowlist, enabled flag, typed operators and values, explicit
  NULL, IN (one value per line), BETWEEN, literal contains/start/end and LIKE.
  AND/OR choice applies to grid rules only.
- QueryBuilder: the same full port of the PasseroFramework.Dev
  QueryBuilderControl, GroupEditor, RuleEditor and JsonEditorForm concepts on
  both Wisej.NET 4.1 and WinForms-NT. Both support every operator and field
  type registered by QbeField, nested AND/OR groups, optional lookup captions,
  drag/drop group transfer, and a shared JSON preset with Load/Save events.
  IN is a JSON array of strings in the rule editor (no ambiguity for commas
  or newlines); BETWEEN has separate bounds. Invariant text editors preserve
  numerical and date/time precision. The rule editor exposes no SQL or provider
  interfaces. Wisej 4.2 is not targeted.
- WinForms-NT additionally offers its native QueryBuilder as an alternative
  editor. Its native field/operator repertoire is smaller: no BETWEEN, IN,
  EndsWith, LIKE, precise times or custom lookup catalogs. Switching is
  transactional: an incompatible tree remains in the full editor, and
  switching back retains the native tree. The full editor is the default
  on **both** platforms, ensuring functional parity without removing features.
  Native date input is day-only. Unsupported native operations are available
  in the full editor on both platforms.

Source reference: PasseroFramework.Dev commit
`a5c503dd691abfe39c8657aef15fb6ab5caee5e4`,
`Passero.Framework.Controls/QueryBuilder/`. The recursive editor,
column/operator binding, value and lookup handling, snapshot/restore, drag
transfer and JSON dialog are adapted to the shared NT UI. The legacy direct SQL
generator, SQL parser, Dapper dependencies, reflection-based ViewModel
discovery and Windows-only graphics measurement are deliberately not ported.
Portable JSON uses the Dev condition/rules/field/operator/value/value2 schema;
NT emits arrays for IN and imports Dev comma-separated IN literals. Operators
not defined by the NT Core are rejected rather than approximated. Presets
are bounded and validated against current field metadata before replacement.

## Use

```csharp
var definition = QbeQuery<Customer>.ForEntity();
var session = new QbeSession<Customer>(definition, vm.Repository, vm,
    flushEditors: navigator.FlushEditors,
    canApply: () => !navigator.HasPendingEditor);
using var form = new QBEForm<Customer>(session);
form.ShowDialog();
```

For a multi-VM navigator the host must also verify that the target is still
active, e.g. `canApply: () => navigator.ActiveViewModelIs(vm) &&
!navigator.HasPendingEditor`. Bind the session to a specific VM; there is no
implicit switch. ShowDialog ownership/lifetime is host-specific; use the
platform's modeless callback pattern where appropriate.

Search runs on the repository and shows independent read-only preview values.
Apply runs the current criteria through the target VM's normal load lifecycle,
honoring cancellation, veto and dirty/reconciliation/permission guards. It is
not an implicit save. The host can provide explicit pending-editor/identity
checks. Refresh of a target uses the resulting QuerySpec. Security is enforced
by the repository policy: fixed UI criteria are not an authorization boundary.

A trusted fixed QuerySpec may supply filters and sort defaults; fixed criteria
are ANDed with user criteria. Explicit UI sorting uses registered fields only.
The limit is 1–1000; the headless builder API supports offset. Grid edits are
culture-aware; builder literals are invariant. Provide lookup values using the optional
`lookupItems` argument of `QbeField<T>.Create` or its constructor. The QueryBuilder supports a
bounded tree of 100 nodes/rules and max depth eight.

For custom SELECT/DTO results, use `QbeQuery<T>.ForProjection(fields)` with
explicit typed accessors and construct a SQL QbeSession with the trusted
SqlQuerySpec and DatabaseProvider. A projection needs an explicit unique sort
(or fixed sort). Composition delegates to F04, retaining parameters and timeout;
the repository authorization policy may reject the composed SQL unless approved.
Only a compatible full mapped row may be applied to a ViewModel. Entity searches
cannot silently replace a current custom SQL context.

The screen owns no repository or ViewModel. Cancel propagates through the
session; closing while executing requests cancellation and keeps the form alive.
Errors remain available to the host without displaying raw SQL or connection data.

## Approving custom SQL

Some read requirements are projections on joins or aggregates rather than single entity queries. Build the base SQL at a trusted boundary with named typed parameters. Define a typed projection with an explicit unique ordering, then compose only registered structured filters into that projection. SQL dialect behavior, query aliasing and ordering still have to be tested on the intended provider. If authorization is enabled, register the final exact trusted instance for the projection and identity; approval of a base query is not approval of any composed derivative.

Never give untrusted clients a text box for arbitrary database SQL, even if the API is described as read-only. Read-only SQL validation is not a general sandbox, and read operations can still expose restricted data. Use the database's own restricted credentials, appropriate views/permissions and application authorization defense in depth. SQL-backed ViewModel load is read-only; Reload retains its query context. Explicitly exit the projection context using a normal entity load when editing is intended.

## Test cases for query features

Use a fixture with duplicate sort values, nulls, strings containing wildcard characters, physical column aliases and a composite key. Compare first/next pages with the expected qualified result set; verify literal string searches do not unexpectedly act like wildcards. Exercise AND across mandatory scope and user OR, nested groups, typed IN/range, empty and invalid values, and deterministic sorting. Change the scope after a preview and verify stale selections are rejected. Test the same projection definition and parameterization with both engine implementations as well as approved-query rejection in protected mode. Performance tests should use the actual target provider, data shape and indexes, not a synthetic empty database.

## F22.1.4 — Queries and QBE recipes

### Q01 — Parameterized joined projection

Run the fixture with its seeded data and mapped projection. The query defines the SQL shape; caller filters and parameters stay typed.

[Original source at 0.31.0, lines 55–84](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/CustomSqlTests.cs#L55-L84). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
const string input = "O'Reilly; -- literal";
var repo = factory.Create<Customer>();
await repo.ApplyAsync([new(ChangeKind.Insert, new() { Id = 901, Name = input, City = "Rome" }),
    new(ChangeKind.Insert, new() { Id = 902, Name = "Partner", City = null })]);
var dialect = new SqlDialect(provider);
string Q(string name) => dialect.Quote(name);
string P(string name) => dialect.Parameter(name);

// Keyless DTO with computed projection and a real join.
var projections = ((ISqlQueryRepositoryFactory)factory).CreateSqlQuery<CustomerJoinResult>();
var join = new SqlQuerySpec($"""
    SELECT a.{Q("ID")} AS {Q(nameof(CustomerJoinResult.CustomerId))},
           a.{Q("DISPLAY_NAME")} AS {Q(nameof(CustomerJoinResult.CustomerName))},
           b.{Q("DISPLAY_NAME")} AS {Q(nameof(CustomerJoinResult.PartnerName))},
           b.{Q("CITY")} AS {Q(nameof(CustomerJoinResult.PartnerCity))}
    FROM {Q("PASSERO_CUSTOMERS")} a
    JOIN {Q("PASSERO_CUSTOMERS")} b ON b.{Q("ID")} = {P("partner")}
    WHERE a.{Q("ID")} = {P("id")} AND a.{Q("DISPLAY_NAME")} = {P("name")}
      AND (b.{Q("CITY")} = {P("city")} OR {P("city")} IS NULL)
    """,
    [new("partner", 902, DbType.Int32), new("id", 901, DbType.Int32),
        new("name", input, DbType.String, Size: 120), new("city", null, DbType.String, Size: 100)], 20);
var row = (await projections.QuerySqlAsync(join)).Single();
Check(row.CustomerId == 901 && row.CustomerName == input && row.PartnerName == "Partner" && row.PartnerCity is null,
    "JOIN, projected aliases, bound literal and typed NULL");

var composedJoin = new QueryBuilder<CustomerJoinResult>()
    .Where(Criterion.Where(nameof(CustomerJoinResult.CustomerName), "O'Reilly%", FilterOperator.Like))
    .OrderBy(nameof(CustomerJoinResult.CustomerId)).Seek(1).Compose(join, provider);
Check((await projections.QuerySqlAsync(composedJoin)).Single().CustomerId == 901, "Outer QBE over base JOIN");
```

**Expected outcome:** The fixture validates the custom query through its existing repository/provider setup.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### Q02 — CTE query shape

Use the same fixture; a CTE is an explicit provider-compatible custom query rather than a replacement for the global authorization boundary.

[Original source at 0.31.0, lines 86–97](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/CustomSqlTests.cs#L86-L97). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var cte = new SqlQuerySpec($"""
    WITH selected_rows AS (
        SELECT {Q("ID")}, {Q("DISPLAY_NAME")}, {Q("CITY")}
        FROM {Q("PASSERO_CUSTOMERS")} WHERE {Q("ID")} = {P("id")}
    )
    SELECT {Q("ID")} AS {Q(nameof(Customer.Id))}, {Q("DISPLAY_NAME")} AS {Q(nameof(Customer.Name))},
           {Q("CITY")} AS {Q(nameof(Customer.City))} FROM selected_rows
    """, [new("id", 901, DbType.Int32)]);
// Mapped entity has different physical column names from CLR property names.
var mapped = (ISqlQueryRepository<Customer>)repo;
var customer = (await mapped.QuerySqlAsync(cte)).Single();
Check(customer.Id == 901 && customer.Name == input && customer.City == "Rome", "Mapped entity SQL alias and CTE");
```

**Expected outcome:** The regression checks the CTE projection.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### Q03 — QBE preview with item results and mapped target

The source method uses an existing seeded customer repository and a destination ViewModel, with fixed query scope.

[Original source at 0.31.0, lines 163–198](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/QbeFormTests.cs#L163-L198). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
private static async Task RunResultModesAsync(IPasseroRepository<Customer> repo)
{
    var definition = QbeQuery<Customer>.ForEntity(fixedQuery: new QuerySpec
    { Criteria = Criterion.Between(nameof(Customer.Id), 911, 915) });
    await using var target = new ViewModel<Customer>(repo);
    var session = new QbeSession<Customer>(definition, repo, target);
    var query = definition.Build([]);
    var preview = await session.PreviewAsync(query);
    var mapping = new QbeTargetMapping<Customer, Customer>(
        QbePropertyMapping<Customer, Customer>.Create(x => x.Id, x => x.Id),
        QbePropertyMapping<Customer, Customer>.Create(x => x.City, x => x.City));
    var destination = QbeResultTarget<Customer>.ForQuery(target, mapping,
        new QuerySpec { Criteria = Criterion.Between(nameof(Customer.Id), 912, 915) });
    int callbacks = 0;
    async Task Observe(QbeResult<Customer> result, CancellationToken token)
    {
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        callbacks++;
    }
    var single = await session.CompleteResultAsync(QbeResultMode.SingleRowItem, preview, [2], callback: Observe);
    var multiple = await session.CompleteResultAsync(QbeResultMode.MultipleRowsItems, preview, [4, 1], callback: Observe);
    var all = await session.CompleteResultAsync(QbeResultMode.AllRowsItems, preview, callback: Observe);
    Check(single.Value!.Rows.Single().Id == 913 && multiple.Value!.Rows.Select(r => r.Id).SequenceEqual([912, 915]) &&
        all.Value!.Rows.Count == 5 && callbacks == 3 && target.Count == 0, "item result modes are read-only and ordered");
    var bad = await session.CompleteResultAsync(QbeResultMode.SingleRowItem, preview, [0, 1], callback: Observe);
    Check(bad.Failed && !bad.HasValue && callbacks == 3, "invalid count must not invoke observer");
    var selected = await session.CompleteResultAsync(QbeResultMode.MultipleRowsSQLQuery, preview, [0, 1, 4], target: destination);
    Check(selected.Success && selected.Value!.TargetApplied && selected.Value.Query is not null &&
        target.ModelItems.Select(x => x.Id).SequenceEqual([912, 915]), "mapped SQL AND/OR and fixed scope");
    selected = await session.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, preview, [4], target: destination);
    Check(selected.Success && target.ModelItem!.Id == 915, "single mapped SQL");
    selected = await session.CompleteResultAsync(QbeResultMode.AllRowsSQLQuery, preview, target: destination);
    Check(selected.Success && target.Count == 4, "all mapped preview rows");
    selected = await session.CompleteResultAsync(QbeResultMode.AllRowsSQLQuery, query: query);
    Check(selected.Success && target.Count == 5, "all SQL current query");
```

**Expected outcome:** Single/multiple/all result modes follow selection order and constraints; the destination remains untouched for item-only results.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### Q04 — Bound controls, dirty targets, veto and cancellation

Continue Q03 with the same preview and target. This excerpt intentionally attempts stale/invalid operations.

[Original source at 0.31.0, lines 199–230](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/QbeFormTests.cs#L199-L230). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
    var edit = new QbeTargetMapping<Customer, Customer>(
        QbePropertyMapping<Customer, Customer>.Create(x => x.Name, x => x.Name));
    var bound = QbeResultTarget<Customer>.ForEdit(target, target.ModelItem!, edit);
    var result = await session.CompleteResultAsync(QbeResultMode.BoundControls, preview, [4], target: bound);
    Check(result.Success && target.IsDirty && target.ModelItem!.Name == preview[4].Name &&
        (await repo.QueryAsync(new QuerySpec { Criteria = Criterion.Where(nameof(Customer.Id), 911) })).Single().Name == "Alpha",
        "bound edit stages without saving");
    result = await session.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, preview, [4], target: destination);
    Check(result.Failed && target.IsDirty, "dirty destination is preserved");
    target.Undo();
    int controlValue = 0;
    result = await session.CompleteResultAsync(QbeResultMode.BoundControls, preview, [1],
        target: QbeResultTarget<Customer>.ForControls(r => controlValue = r.Id));
    Check(result.Success && controlValue == 912, "explicit control callback");
    var next = await session.PreviewAsync(query);
    Check((await session.CompleteResultAsync(QbeResultMode.AllRowsItems, preview)).Failed, "stale preview");
    using var cancel = new CancellationTokenSource();
    cancel.Cancel();
    Check((await session.CompleteResultAsync(QbeResultMode.AllRowsItems, next, ct: cancel.Token)).IsCanceled &&
        !session.IsBusy, "cancellation releases result operation");
    result = await session.CompleteResultAsync(QbeResultMode.AllRowsItems, next,
        callback: (_, _) => Task.FromException(new InvalidOperationException("observer")));
    Check(result.Warning && result.HasValue && result.Value!.CallbackError is not null, "observer failure preserves completion");
    target.TransitionRequested += (_, e) => { if (e.Transition == ViewModelTransition.Load) e.Veto(); };
    result = await session.CompleteResultAsync(QbeResultMode.SingleRowSQLQuery, next, [0], target: destination, callback: Observe);
    Check(result.Outcome == OperationOutcome.Vetoed && callbacks == 3 && !result.HasValue, "veto prevents callback");
    var noRows = await session.PreviewAsync(definition.Build([new(nameof(Customer.Id), FilterOperator.Equal, "0")]));
    Check((await session.CompleteResultAsync(QbeResultMode.AllRowsItems, noRows)).Value!.Rows.Count == 0 &&
        (await session.CompleteResultAsync(QbeResultMode.AllRowsSQLQuery, noRows, target: destination)).Failed,
        "empty rows cannot produce unfiltered reload");
    Console.WriteLine("PASS F21.3.5 seven QBE modes, typed mapping, guarded target, asynchronous observer and cancellation");
}
```

**Expected outcome:** Bound edits are staged, dirty destinations survive, stale previews fail, and cancellation releases busy state. Empty results cannot generate an unfiltered reload.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### When a search returns no data

Verify fixed criteria and authorization scope before altering caller filters. Preview before applying to an editor and handle dirty-state veto. Never strip fixed criteria to make a demonstration return more records.

# QBEForm Result Modes and Target Mapping

Baseline: 0.31.0. Both UI adapters use the same QBE implementation. Existing
QBEForm constructors, QbeSelectionMode, PreviewAsync, SelectRows, ApplyAsync,
and QBEReport continue to work unchanged.

| QbeResultMode | Completion |
| --- | --- |
| BoundControls (0) | One selected row; stage a typed edit in a destination ViewModel, or invoke an explicit control adapter. |
| SingleRowSQLQuery (1) | One selected row; load the destination using mapped equality criteria. |
| AllRowsSQLQuery (2) | Apply the current QuerySpec to the original session target; with an explicit mapped destination, use every row of the latest preview. |
| MultipleRowsSQLQuery (3) | Selected rows; load the destination with OR groups of ANDed property comparisons. |
| MultipleRowsItems (4) | Return the selected rows in preview order. |
| SingleRowItem (5) | Return precisely one selected row. |
| AllRowsItems (6) | Return all rows of the latest preview (including an empty result). |

The numeric values follow Dev. The item modes do not run a new query or mutate
a destination. All mapped modes accept only the latest successful preview.
A mapped query with no rows is rejected, never converted into an unrestricted
load. AllRowsItems and explicit mapped AllRowsSQLQuery operate on the bounded
preview, not on unseen database rows. Direct AllRowsSQLQuery retains the
existing QBE page limit and fixed search scope.

## Typed lookup examples

```csharp
var mapping = new QbeTargetMapping<Customer, Order>(
    QbePropertyMapping<Customer, Order>.Create(c => c.Id, o => o.CustomerId));
var destination = QbeResultTarget<Customer>.ForQuery(orderViewModel, mapping,
    new QuerySpec { Criteria = Criterion.Where(nameof(Order.TenantId), tenantId) });
using var dialog = new QBEForm<Customer>(customerSearch,
    QbeResultMode.MultipleRowsSQLQuery, destination,
    async (result, ct) => await OnAcceptedAsync(result.Rows, ct));
dialog.Show();
```

For a lookup into the current order editor, use
`QbeResultTarget<Customer>.ForEdit(orderViewModel, orderViewModel.ModelItem!, mapping)`
with BoundControls. The existing editor buffer identity must still match;
the edit is staged using ViewModel.EditCurrent, and normal validation, Undo,
and Save apply. Generated identity/computed/concurrency members cannot be
edited. For unbound controls use ForControls with an explicit typed action;
the host owns the action's side effects (no automatic rollback).

Destination property expressions must name direct mapped properties with exactly
matching types. The source accessor is a typed delegate and may explicitly
convert values. Multiple mapping members use AND within each selected row,
and row groups use OR, preserving composite keys and null comparisons.
The destination scope is ANDed with the selection, including its legacy filters.
No SQL text is concatenated. Dapper, EF Core and Hybrid use the same QuerySpec
contract. QueryCompiler's existing limits (100 children per group, 400 nodes,
1–1000 page size) apply; oversized selections are rejected, not silently truncated.

## Completion, authorization and cancellation

The form exposes CompleteResultAsync, LastResult and AcceptedResult. The
headless QbeSession.CompleteResultAsync returns ExecutionResult<QbeResult<T>>.
Apply uses the target ViewModel result API and respects authorization, dirty or
stale buffers, reconciliation, lifecycle veto and cancellation.
Optional flushEditors/canApply delegates integrate pending editor checks.
The callback runs once after successful completion, on the captured UI context,
with the linked cancellation token. Callback exceptions (including callback
cancellation) preserve the successful payload as a warning with CallbackError;
a destination may already have changed and must not be blindly retried.
A failed/vetoed/canceled destination does not invoke the callback.
No automatic database write is introduced.

UI and headless tests cover selection modes, scope, mapped query execution,
guarded edits, callbacks and cancellation. The existing CI matrix exercises
both persistence engines, both UI adapters and the two Hybrid routing directions.
The accepted full WinForms-NT browser WASM AOT exclusion remains unchanged.

# Sessions, dependency injection and authorization

## Designing an application scope

An explicit session puts resource lifetimes and identity correlation at the application boundary rather than in a static current-user service or global editor. Decide whether the scope represents a screen, workspace, user session or request before composing repositories. A service can use one session to create multiple editors without exposing their buffers to each other. A session is not an implicit transaction: construct a new Unit of Work when an actual multi-model operation requires it.

## Contracts and boundaries

- Core remains independent of UI frameworks and DI containers. `PasseroSessionContext` is immutable correlation context supplied by trusted host code, not authentication or authorization. Its subject and tenant identifiers must not be used as automatic access-control filters; configured repository authorization policies define access.
- A session is an explicit owner of edit/persistence resources for a user, workspace or edit window. Distinct scopes must use distinct context identifiers and fresh factories (a stateless, non-disposable factory may be shared). No ambient session, global current user, service locator or shared edit buffer.
- `CreateRepository<T>()` and `CreateSqlQuery<T>()` return actual repositories, preserving optional provider capabilities and F13 interceptors. The session owns factory-created resources (including identity-deduplicated disposal); the factory itself is borrowed. Do not separately dispose owned repositories; raw repository callers must await their work before session teardown.
- `CreateViewModel<T>()` creates a fresh editor; the explicit metadata overload supports generated metadata without runtime discovery. The ViewModel is owner-context confined, including disposal. It borrows its repository. Session shutdown cancels outstanding ViewModel operations, awaits terminal publication, detaches subscribers, waits for tracked UoW commits and disposes resources. Caller owns the tasks and must observe their exceptions. No editor may be used after disposal.
- `CreateUnitOfWork()` retains F07/F08/F13 semantics. Pending work is discarded on scope teardown; cancellation before commit rolls back; once the transaction commit starts, its actual outcome remains authoritative. No automatic save, retry, or editor synchronization. Close outside lifecycle/interceptor callbacks; never synchronously block the owner context waiting for disposal.
- Direct existing factory, repository, ViewModel and UoW construction remains supported. Optional scoped context properties are null for unscoped instances.
- Session lifetime is explicit, never automatically tied to a UI window, request, or browser transport. The host chooses scope boundaries and is responsible for serializing editing calls. Separate scopes do not automatically provide database tenant isolation.

## Optional Microsoft DI adapter

Reference `Passero.Framework.NT.DependencyInjection` in the composition root, not in Core.

```csharp
services.AddPasseroSession(
    sp => new PasseroSessionContext(Guid.NewGuid(), subjectId, tenantId),
    sp => new DapperRepositoryFactory(options with
    {
        PersistenceInterceptor = sp.GetRequiredService<MyScopedInterceptor>()
    }))
    .AddPasseroViewModel<Customer>();

await using var scope = provider.CreateAsyncScope();
var session = scope.ServiceProvider.GetRequiredService<PasseroSession>();
var editor = scope.ServiceProvider.GetRequiredService<ViewModel<Customer>>();
var loaded = await editor.LoadWithResultAsync(ct: session.LifetimeToken);
loaded.ThrowIfFailed();
```

The example assumes host-provided identity and a registered scoped interceptor.
Context, factory and session are scoped; typed editors are transient. Use async scopes and enable ValidateScopes/ValidateOnBuild when building the container. Factory delegate can use scoped dependencies, which remain alive until session disposal. Avoid captive dependencies; do not capture one user's identity in a singleton factory. A DI-resolved editor is disposed by the container and session idempotently. Register the factory once; do not separately register disposable repository aliases. For a container-free host instantiate `PasseroSession(context, factory)` with `await using` and manage the factory separately.

Dapper and EF Core remain interchangeable via the factory delegate; Hybrid can be chosen for explicit model routing. For remote/WebAssembly UI use a suitable remote repository implementation rather than embedding connection secrets. No UI, transport, security policy, or ORM Native AOT certification is introduced here.

## Trusted data authorization

Do not equate authentication with authorization. A trusted host authenticates the user, establishes a session context and supplies policy. The framework's opt-in data authorization evaluates model, operation, member and supported scope grants at repository boundaries. It does not provide a login system, an automatic tenant resolver, or generic row-level security for arbitrary external SQL. If authorization is null, the compatibility mode deliberately remains unprotected. This must be an explicit architecture decision, not an accidental omitted setting.

## Trusted boundary

F16 adds opt-in repository enforcement to the built-in ORM factories, including configured Hybrid routing. Configure
`DatabaseOptions.Authorization = new DataAuthorization(sessionContext, policy)`
in a trusted server/desktop composition root. The host authenticates the user
and creates the context; neither F14 identity nor a client-supplied tenant is
authentication. The factory exposes its bound identity and PasseroSession
rejects a conflicting context. Resolve identity/policy per scope, not globally.
The default null configuration is the explicit legacy/unprotected compatibility
mode. Do not expose raw database credentials, unprotected factories, DbContext,
or arbitrary SQL to untrusted callers. Custom repository implementations must
implement their own enforcement; command hints are not a security boundary.

```csharp
services.AddPasseroSession(
    sp => trustedIdentity.CreateSessionContext(), // authenticated host
    sp => new DapperRepositoryFactory(options with
    {
        Authorization = new DataAuthorization(
            sp.GetRequiredService<PasseroSessionContext>(),
            sp.GetRequiredService<IDataAuthorizationPolicy>())
    }));
```

The same registration works with EfRepositoryFactory. Register policy and
trusted identity appropriately; this example is composition-root pseudocode.

## Grant semantics

- `IDataAuthorizationPolicy.GetGrant(identity, modelType, operation)` returns
  a grant or null (deny). Exceptions/unsupported mappings fail closed. A grant
  explicitly chooses all rows or nonempty mandatory integral equality scopes
  (`int/long/short/byte`, matching mapped CLR type, non-generated/non-token).
  Compound scopes are ANDed. Numeric keys avoid differences in collation and
  string comparison among DBMS. Arbitrary expressions, text/nullable-null scope,
  dynamic joins and database RLS are not implemented. Policies can be updated by
  the trusted host; no ambient mutable identity.
- Query filters and QBE are ANDed with the mandatory row scope before sorting,
  offset or keyset paging. Repository reads return full entities; member read
  grants that exclude any mapped member deny the full read (no silent masking).
  Use a separately approved projection for reduced fields. Write member grants
  restrict actual INSERT/SET fields; managed versions are not user assignments.
  Full-row return values require read permission as well as operation permission.
- Dapper and EF apply read/write scope plus original keys and existing concurrency
  predicates in the actual UPDATE/DELETE. The proposed row must also satisfy the
  scope. EF uses its existing parameterized relational path for scoped updates
  and deletes, retaining tracked insert/identity handling. Protected writes
  check the persisted row in the same transaction before publishing; protected
  refresh is scoped, including generated values. A nonexistent/stale/out-of-scope
  stored row produces the same concurrency failure; no cross-tenant existence probe.
- Batch and UoW authorize each prepared entry after dependency FK binding, and
  roll back all preceding writes on denial. After the F13 BeforeCommit hook,
  grants are re-evaluated just before the commit boundary; changed/denied grants
  cause rollback, not ambiguous commit. There is no atomic revocation guarantee
  across an external policy store and database transaction, nor automatic
  revocation of already-delivered data. No implicit retries.
- `IRepositoryAuthorization.CanAccess` and ViewModel command availability are
  advisory. Direct repository calls and direct ViewModel persistence calls are
  enforced independently. UI adapters must refresh command hints on host-reported policy changes; repository enforcement is authoritative.

## Custom SQL

SQL projection authorization is separate from entity CRUD. In protected mode
`GetApprovedSql(identity, projectionType)` returns trusted immutable query
instances built by server code. Only those exact instances can execute; a
caller-provided equivalent SQL text/object, composed derivative or different
projection/identity is denied. Bind scalar parameters at creation; the host
registers the *final* query, including all mandatory row/member restrictions
before joins, aggregates, sorting/paging, and any allowed caller input. No
automatic rewriting of arbitrary SQL, no SQL guard as a sandbox, and no
authorization inferred from SQL text. Database privileges/RLS are recommended
as defense in depth. F03 unprotected SQL compatibility is unchanged.

## Designing a policy for an application

Start from an operation-and-model matrix. For each role and scope, decide whether Query, Insert, Update, Delete, and approved projection operations are allowed. Define the allowed members and whether the row restriction is all rows or mandatory integral equality values. A read grant that excludes one member is not a request for automatic redaction of full entity reads. Use an independently approved projection when a reduced field set is needed. A view's display column list or hidden field is not an authorization grant.

In a multi-tenant example, a host can supply an authenticated identity tied to a numeric tenant key. The mandatory equality scope is combined with the requested criteria before paging. For writes, an original row of a different tenant must not become writable by supplying a forged original; the actual predicate and proposed row must be in scope. For a dependent insert, grant evaluation follows the trusted parent-key mapping. Test that scope is present after a user OR, that full returned values remain authorized, and that policy changes before commit roll back the entire queued unit.

A policy is evaluated repeatedly at specified operation boundaries. It can change between read and write, so don't assume that a disabled button or a previous positive check guarantees later persistence. The host can refresh presentation state when the policy changes. Do not provide a cross-tenant record-existence oracle through different messages for denied/not-found/stale rows. Inspect the error at the trusted boundary and present a safe user message.

Use least-privilege database credentials and database constraints as defense in depth. In a server deployment, keep secrets out of client payloads, logs and CHM/PDF examples. For an approved SQL projection, allow only the immutable final trusted object and bind user values explicitly; do not approve a base unrestricted query expecting later UI criteria to narrow it. Build your external authentication and API security separately.

## Persistence interceptors and lifecycle extension

Interceptors are trusted integration hooks, not an alternate write API. BeforeWriteAsync<T> sees independently cloned proposed/original values before provider validation, after dependent FK assignment. AfterValidationAsync<T> signals a successfully prepared batch before SQL DML. BeforeCommitAsync runs once per nonempty transaction after all writes/staging; it may abort prior to commit. Configured grants are reevaluated at the documented boundary. Completed reports the correlation and terminal outcome/errors after cleanup. The ObserverFailed path records observer exceptions without rewriting a known terminal outcome.

Good interceptor applications include recording trusted diagnostic context, enforcing an application rule that can be checked before commit, and measuring operation stages without exposing confidential data. Do not enqueue a new write or reenter the active scope inside a hook. Never assume a hook owns a live ViewModel, a provider connection or database transaction. A callback that performs external side effects is not implicitly atomic with the database; an outbox/idempotency mechanism requires explicit application design. Use notification hooks for observation, not independent commit inference.

Transition events are separate from persistence events. A UI transition can be vetoed before repository execution; a row move/Undo can complete without any persistence. ViewModel publication isolates observer exceptions. Avoid blocking on tasks within request/finished events; return appropriately and use host-managed asynchronous sequencing. The operation completion record is the source of truth for diagnostic outcomes. For custom UnitOfWorkTransaction overloads, implement the explicit validation callback if your integration depends on it.

## Test matrix for application security

| Scenario | Required behavior |
|---|---|
| Unknown role, missing/throwing policy | Deny; no unsafe default when authorization configured |
| User query with nested OR and scope | Mandatory scope remains ANDed before paging |
| Member read exclusion | Full entity read denied; only independently approved projection may expose reduced fields |
| Forged key/original or out-of-scope proposal | Actual scoped write fails without exposing another tenant's existence |
| Changed-column authorization | Only allowed actual assignments accepted; returned read is still checked |
| Parent-generated dependent write | Scope re-evaluated after binding; denial aborts prior queued writes |
| Revocation in precommit hook | Whole transaction rolls back without publishing prefix |
| Arbitrary SQL or derivative | Protected execution denied unless that exact instance is approved |
| Disabled UI then direct API | Independent repository policy still enforces |
| Different sessions/contexts | No cross-user resource reuse or identity mismatch |

Repeat relevant tests across each routed engine/DBMS, with generated and conventional metadata when supported. A successful authorization smoke does not certify external identity providers, remote gateways, policy stores or native database RLS; these are integration responsibilities.

## F22.1.6 — Security recipes and threat boundaries

### S01 — Trusted principal, role/group/user policy and tenant scope

Use the test's known issuer, claim mapping, clock and synthetic principals. In production these come from a trusted host authentication process, never request parameters supplied by an anonymous caller.

[Original source at 0.31.0, lines 59–101](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/HostAuthenticationTests.cs#L59-L101). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine,int a,int b)
{
    IRepositoryFactory Factory(DatabaseOptions o) => engine == OrmEngine.Dapper ? new DapperRepositoryFactory(o) : new EfRepositoryFactory(o);
    var catalog = new PermissionCatalog([
        new(HostPrincipalKind.Role,"reader","record.read",Issuer:"idp"),
        new(HostPrincipalKind.Role,"editor","record.read",Issuer:"idp"),
        new(HostPrincipalKind.Role,"editor","record.insert",Issuer:"idp"),
        new(HostPrincipalKind.Group,"warehouse","warehouse.open",TenantId:a.ToString(),Issuer:"idp"),
        new(HostPrincipalKind.User,"user","tenant.a",TenantId:a.ToString(),Issuer:"idp")
    ]);
    DataGrant Grant(HostIdentity id) => new(false,[new(nameof(CompositeRecord.Tenant),
        int.Parse(id.TenantId!,System.Globalization.CultureInfo.InvariantCulture))]);
    var sql = new SqlQuerySpec("SELECT 1", []);
    var policy = new PermissionAccessPolicy(catalog,[
        new(typeof(CompositeRecord),DataOperation.Read,"record.read",Grant),
        new(typeof(CompositeRecord),DataOperation.Insert,"record.insert",Grant)
    ],[new(typeof(SecurityProjection),"tenant.a",_ => [sql])]);
    var clock = new Clock();
    var expiry = clock.Now.AddHours(1);
    var principal = Principal(a);
    // Unauthenticated supplemental claims must not become grants.
    principal.AddIdentity(new ClaimsIdentity([new Claim(ClaimTypes.Role,"editor",ClaimValueTypes.String,"idp")]));
    using var reader = HostAuthorizationScope.Open(principal,policy,expiry,_ => true,Mapping,clock);
    using var editor = HostAuthorizationScope.Open(Principal(b,"editor"),policy,expiry,_ => true,Mapping,clock);
    Check(reader.Can("record.read") && !reader.Can("record.insert") && reader.Can("warehouse.open") &&
        reader.Can("tenant.a") && !editor.Can("tenant.a") && !editor.Can("warehouse.open") &&
        !reader.Can("Record.Read"),"exact scope, group, user and role mapping");
    ((ClaimsIdentity)principal.Identities.First()).AddClaim(new(ClaimTypes.Role,"editor",ClaimValueTypes.String,"idp"));
    Check(!reader.Can("record.insert"),"immutable snapshot");
    Check(reader.Authorization.Policy.GetGrant(editor.Context,typeof(CompositeRecord),DataOperation.Read) is null,
        "foreign authorization context");
    Check(ReferenceEquals(reader.Authorization.Policy.GetApprovedSql(reader.Context,typeof(SecurityProjection)).Single(),sql) &&
        editor.Authorization.Policy.GetApprovedSql(editor.Context,typeof(SecurityProjection)).Count == 0,"SQL approval identity");
    await Denied(() => Task.FromResult(HostAuthorizationScope.Open(new ClaimsPrincipal(new ClaimsIdentity()),policy,expiry,_ => true,Mapping,clock)));
    var ambiguous = Principal(a);
    ambiguous.AddIdentity((ClaimsIdentity)Principal(b).Identity!);
    await Denied(() => Task.FromResult(HostAuthorizationScope.Open(ambiguous,policy,expiry,_ => true,Mapping,clock)));
    var foreignIssuer = Principal(a);
    ((ClaimsIdentity)foreignIssuer.Identity!).AddClaim(new(ClaimTypes.Role,"editor",ClaimValueTypes.String,"other"));
    await Denied(() => Task.FromResult(HostAuthorizationScope.Open(foreignIssuer,policy,expiry,_ => true,Mapping,clock)));
    await Denied(() => Task.FromResult(reader.CreateSession(_ => Factory(options))));
    await using var aSession = reader.CreateSession(auth => Factory(options with { Authorization=auth }));
    await using var bSession = editor.CreateSession(auth => Factory(options with {
```

**Expected outcome:** Unauthenticated supplemental claims do not grant rights; immutable identity and exact issuer/tenant/permission checks are enforced.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### S02 — Revoke a session before commit and verify no write

Continue S01 with the test interceptor and revocation clock. Production code supplies a host-controlled validity callback.

[Original source at 0.31.0, lines 101–121](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/HostAuthenticationTests.cs#L101-L121). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
await using var bSession = editor.CreateSession(auth => Factory(options with {
    Authorization=auth, PersistenceInterceptor=new RevokeBeforeCommit(editor) }));
var ra = aSession.CreateRepository<CompositeRecord>();
var rb = bSession.CreateRepository<CompositeRecord>();
Check((await ra.QueryAsync(new())).Count == 2 && (await rb.QueryAsync(new())).Single().Tenant == b,
    "real repository tenant scope");
await Denied(() => ra.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=a,Code=95 })]));
await Denied(() => rb.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=a,Code=95 })]));
await Denied(() => rb.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=b,Code=95 })]));
Check(!editor.IsActive,"precommit revocation");
await Denied(() => rb.QueryAsync(new()));
using var verify = HostAuthorizationScope.Open(Principal(b),policy,expiry,_ => true,Mapping,clock);
await using var verification = verify.CreateSession(auth => Factory(options with { Authorization=auth }));
Check((await verification.CreateRepository<CompositeRecord>().QueryAsync(new())).Count == 1,"no committed revoked write");

bool current = true;
using var revocable = HostAuthorizationScope.Open(Principal(a),policy,expiry,_ => current,Mapping,clock);
current = false;
Check(!revocable.Can("record.read"),"host revocation");
current = true;
Check(!revocable.Can("record.read"),"no resurrection");
```

**Expected outcome:** Cross-tenant and revoked writes are rejected, no revoked write is committed, and revocation is irreversible within the scope.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### S03 — Tenant filter before paging and mixed-batch rollback

Use the fixture's two seeded tenants. The deliberately open factory is for fixture setup only; never expose it to an authenticated application request.

[Original source at 0.31.0, lines 44–93](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/SecurityTests.cs#L44-L93). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine)
{
    IUnitOfWorkFactory Factory(DatabaseOptions o) => engine == OrmEngine.Dapper ? new DapperRepositoryFactory(o) : new EfRepositoryFactory(o);
    var open = Factory(options);
    const int a = 16001, b = 16002;
    var idA = new PasseroSessionContext(Guid.NewGuid(), "Alice", a.ToString());
    var idB = new PasseroSessionContext(Guid.NewGuid(), "Bob", b.ToString());
    var policyA = new Policy();
    var policyB = new Policy();
    var optsA = options with { Authorization = new(idA, policyA) };
    var fa = Factory(optsA);
    var fb = Factory(options with { Authorization = new(idB, policyB) });
    await Expect<PasseroAuthorizationException>(() => Task.FromResult(new PasseroSession(idB, fa)));
    await using var sa = new PasseroSession(idA, fa);
    await using var sb = new PasseroSession(idB, fb);
    var raw = open.Create<CompositeRecord>();
    var ra = sa.CreateRepository<CompositeRecord>();
    var rb = sb.CreateRepository<CompositeRecord>();
    await ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = a, Code = 1, Label = "A1" }),
        new(ChangeKind.Insert, new() { Tenant = a, Code = 2, Label = "A2" })]);
    await rb.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = b, Code = 1, Label = "B" })]);
    Check((await ra.QueryAsync(new())).Count == 2 && (await rb.QueryAsync(new())).Single().Tenant == b, "two identities");
    await HostAuthenticationTests.RunProviderAsync(options, engine, a, b);
    var or = new QuerySpec(Filters: [new(nameof(CompositeRecord.Tenant), b), new(nameof(CompositeRecord.Code), 2)], Match: FilterMatch.Any)
    { Criteria = Criterion.Any(Criterion.Where(nameof(CompositeRecord.Tenant), b), Criterion.Where(nameof(CompositeRecord.Code), 2)) };
    Check((await ra.QueryAsync(or)).Single().Tenant == a, "mandatory AND with caller OR and criteria");
    Check((await ra.QueryAsync(new(1, 1))).Single().Code == 2, "scope before paging");
    var seek = new QueryBuilder<CompositeRecord>().OrderBy(nameof(CompositeRecord.Tenant)).OrderBy(nameof(CompositeRecord.Code)).Seek(1).Build();
    var page = (await ra.QueryAsync(seek)).Single();
    Check((await ra.QueryAsync(seek with { Keyset = QueryBuilder<CompositeRecord>.Cursor(page, seek) })).Single().Code == 2, "scope before keyset");
    await Expect<PasseroAuthorizationException>(() => sa.CreateRepository<Customer>().QueryAsync(new()));
    policyA.DenyMemberRead = true;
    await Expect<PasseroAuthorizationException>(() => ra.QueryAsync(new()));
    policyA.DenyMemberRead = false;
    var original = (await ra.QueryAsync(new())).First();
    var map = EntityMap<CompositeRecord>.Instance;
    var edit = map.Clone(original);
    edit.Label = "A modified";
    var partial = (IPartialUpdateRepository<CompositeRecord>)ra;
    await partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, edit, original)]);
    var moved = map.Clone(edit);
    moved.Tenant = b;
    await Expect<PasseroAuthorizationException>(() => partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, moved, edit)]));
    moved = map.Clone(edit);
    moved.Code = 3;
    await Expect<PasseroAuthorizationException>(() => partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, moved, edit)]));
    await Expect<PasseroAuthorizationException>(() => ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = b, Code = 9 })]));
    await Expect<PasseroAuthorizationException>(() => ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = a, Code = 9 }),
        new(ChangeKind.Insert, new() { Tenant = b, Code = 9 })]));
    Check((await ra.QueryAsync(new())).Count == 2, "mixed batch rollback");
```

**Expected outcome:** Authorization is combined with caller criteria before paging; mixed authorized/unauthorized batches roll back.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### Production checklist

Authenticate in the host, construct the immutable identity from trusted claims, select a fail-closed data policy, and give the session only factories carrying that authorization. Validate tenant, issuer, expiration, revocation and object/member rights. Treat UI field policy as usability and defense in depth, never the sole security gate. Do not log raw tokens, credentials, connection strings or device payloads containing sensitive data. Test two users concurrently and test revocation during a transaction. The synthetic fixture is not certification of an external identity provider.

# Hybrid ORM

The independent ORM projects remain unchanged in their public API and references. In the original F21.3.1 distribution, Hybrid was the eighth optional NuGet package. Beginning with [F21.3.2 consolidation](#nuget-distribution-and-migration), the Hybrid assembly is included in all three packages; use the Hybrid factory only when model routing is needed. Core/DI/UI have no runtime assembly dependency on Hybrid.

## Model routing and session

In the trusted composition root, choose the engine by model type. The routing table
is copied when the factory is constructed; unspecified models use the explicit
default (Dapper if omitted). Routing is identical for typed repositories, SQL
projections and queued Unit of Work entries.

```csharp
using Passero.Framework.NT;
using Passero.Framework.NT.Hybrid;

var factory = new HybridRepositoryFactory(options,
    new Dictionary<Type, OrmEngine>
    {
        [typeof(Salesmaster)] = OrmEngine.Dapper,
        [typeof(Salesdetail)] = OrmEngine.EntityFrameworkCore
    });

await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
var master = session.CreateViewModel<Salesmaster>();
var detail = session.CreateViewModel<Salesdetail>();
await using var unit = session.CreateUnitOfWork();
var order = unit.Enqueue<Salesmaster>([new(ChangeKind.Insert, header)]);
var line = unit.EnqueueDependent<Salesmaster, Salesdetail>(order, 0,
    [new(ChangeKind.Insert, detailInput)],
    new ForeignKeyBinding(nameof(Salesmaster.ord_num), nameof(Salesdetail.ord_num)));
await unit.CommitAsync();
var committedHeader = order.Values.Single();
var committedLine = line.Values.Single();
```

The example uses the PasseroDemo models and host-provided options and detached
inputs. Use the same identity in session and DatabaseOptions.Authorization.
For DI, supply this factory in the existing AddPasseroSession registration.
The session returns native repositories, preserving partial-update, SQL query and
authorization capabilities. Ordinary SaveAsync is an independent transaction;
it does not implicitly join a pending UnitOfWork. Reload the editors explicitly
after a successful unit. No automatic save/cascade or cross-database commit.

## Atomicity and driver ownership

Hybrid UnitOfWork opens one connection through the EF provider, starts one local
relational transaction, and runs entries sequentially in queue order. Dapper
uses this exact DbConnection and DbTransaction; per-model EF contexts borrow
the connection and enlist with UseTransactionAsync. In MySQL the EF-owned
driver is used even for Dapper transaction entries, avoiding attempts to enlist
a MySqlConnector transaction in a different driver. Standalone Dapper uses
its original provider. Oracle uses BindByName for Dapper statements.

The existing Core UnitOfWork alone stages results, propagates generated keys,
handles cancellation, rolls back failures, rechecks both ORM authorization
grants after the interceptor, and commits once. No provisional identity or
partial publication, distributed transactions, transactional reads, arbitrary
raw writes or retries of unknown commit outcomes. Single DBMS, connection
string, authorization policy and interceptor per factory. This is ordinary
JIT relational execution; no new Native AOT or browser ORM certification.

## Demonstration and verification

WinForms-NT: `dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT -- --hybrid`
(add `--smoke` for headless tests). Wisej.NET: set `PASSERO_DEMO_ORM=Hybrid` and
launch the existing demo. Publisher/Salesmaster and Titleauthor/Roysched use
Dapper, Author/Title/Salesdetail use EF Core; the existing forms, DataNavigator,
QBE, report and atomic sales workflow remain shared and exercise both engines.
No designer layout changes. Standalone Dapper and EF modes remain in the CI
matrices, along with Hybrid editor/reader jobs. Live demo covers all four server
DBMS and all three modes. Existing optional RDL matrices stay as regressions;
hybrid smoke exercises the default HTML report.

The portable suite reuses F07/F08 rollback, partial update, concurrency and
generated-key tests in both routing directions on SQLite and all server DBMS.
It also tests model routing, session ownership, master/detail CRUD, QBE,
cross-engine authorization revocation before commit and the absence of partial
results. The packaging workflow checks all eight packages, and an external
NuGet-only consumer references Hybrid alone and executes commit and rollback.
Validated at [`25fd3ed`](https://github.com/gdelgiovine/PasseroFramework-NT/commit/25fd3ed949f6c848db43585f8ad38b7253bd30ac): **13/13 workflows and 85/85 jobs passed**. The previously failing full browser AOT case was excluded from execution by the maintainer, not counted as passed.

| Verification | Result | Evidence |
| --- | --- | --- |
| .NET 10 solution, SQLite and both metadata modes | 3/3 operating systems | [CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871455) |
| LIVE database integration, both hybrid routing directions | 4/4 server DBMS | [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871397) |
| PasseroDemo LIVE schema, CRUD, QBE, master/detail and atomic sales | 12/12 DBMS/mode combinations (4 Hybrid) | [Demo LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871395) |
| Wisej.NET Chromium, all modes and roles | 12/12 (4 Hybrid) | [Wisej CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871410) |
| WinForms-NT headless controls, all modes and roles | 18/18 (6 Hybrid) | [WinForms-NT CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871377) |
| Package contents, dependency audit and external consumer | 8 packages, 6 consumer projects | [NuGet](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871396) |
| F21.2 deployment (excluding full browser AOT) | 5/5 | [Deployment](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871540) |
| Optional RDL reporting (standalone Dapper and EF) | 10/10 | [Reporting](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871432) |

Hybrid ORM is validated for SQLite, SQL Server, Oracle, PostgreSQL and MySQL in ordinary JIT execution. Both transaction routing directions, dependent generated values, rollback and concurrency passed. The optional RDL matrices use standalone ORM modes; the hybrid demo verifies the default HTML report. Visual Studio interactive designers, hybrid full-browser AOT and production deployment are not certified.

Deployment CI retains the interpreted WinForms-NT browser smoke, Node Core WASM AOT, desktop Native AOT, trimming and analyzer checks. The already-known full WinForms-NT browser AOT LLVM bitcode failure is excluded from execution at the owner's request; see [F21.2 follow-up](#deployment-and-compatibility). No compatibility claim or successful test is inferred for that deferred path.

# SerialBarcodeReader Desktop RAD

## Differential audit

DEV [SerialBarcodeReader and webserialbarcodecore.js](https://github.com/gdelgiovine/PasseroFramework.Dev/tree/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.Controls/BarcodeReader) use a separate browser scanner per Wisej control, `navigator.serial.requestPort()`, baud rate, VID/PID filtering, connect/disconnect and scan events. DEV has no desktop COM property or shared port registry. NT baseline 099e9c6 already contains the portable frame decoder, bounded queue, WinForms-NT System.IO.Ports async enumeration, and Wisej/WebAssembly browser transport. The existing transport and event payload are reused; no change to DEV, package dependencies, distribution count or decoding rules.

## Desktop design time and use

Reference the existing optional Barcode.WinFormsNT project. Drag SerialBarcodeReader from the toolbox onto the form/component tray or create it with the form's IContainer. No device opens at design time or construction.

| Property | Default |
| --- | --- |
| PortName | empty (explicit selection required); dropdown lists local ports, editable for deployment |
| BaudRate | 9600 |
| DataBits | 8 |
| Parity | None |
| StopBits | One |
| Handshake | None |
| IdleMilliseconds | 300 (0 disables idle framing) |
| Utf8 / AssumeGs1 | false |
| IsConnected | read-only runtime state; not serialized |
| LastError | runtime exception from event-mode transport |

```csharp
var scanner = new Passero.Framework.NT.Barcode.WinFormsNT.SerialBarcodeReader(components);
scanner.PortName = "COM3"; // Linux/macOS: e.g. /dev/ttyUSB0 or /dev/cu.usbserial-...
scanner.BaudRate = 9600;
scanner.OnConnect += (_, _) => statusLabel.Text = "Connected";
scanner.OnBarcodeScanned += (_, e) => productCodeTextBox.Text = e.Scan.Value;
scanner.ScanError += (_, _) => statusLabel.Text = scanner.LastError?.Message;
scanner.OnDisconnect += (_, _) => statusLabel.Text = "Disconnected";
// In an async UI handler:
await scanner.ConnectAsync();
// Before closing the owning form:
await scanner.DisconnectAsync();
```

Connect() and Disconnect() are asynchronous Task aliases, not blocking calls. Await them in UI handlers, including handling startup errors (invalid settings, occupied port, unsupported platform, cancellation). Call ConnectAsync on the UI synchronization context to receive events there; without a context, callbacks may run on worker threads. Never synchronously wait for a lifecycle task from an event callback. Settings are snapshotted at connection start; reconnect to apply changes. Dispose cancels without blocking the UI; await DisconnectAsync before disposal for deterministic closure. Open errors are reported by ScanError and the connect task; a failed opening does not publish OnConnect/OnDisconnect. The same BarcodeScanEventArgs and event names as NT Wisej are used. Serial I/O is on the existing dedicated worker with finite read timeout, bounded queue, CR/LF and idle framing.

Existing ReadScansAsync(SerialScanOptions, CancellationToken) remains available and does not publish component events. The async enumerator owns its instance lifetime; cancel and dispose it to allow another session on that instance. DisconnectAsync also cancels this mode and awaits transport shutdown, not consumption of the enumerator.

## Multi-instance and exclusivity

Desktop uses a process-wide, thread-safe port reservation before opening, shared by both API modes. Windows names are case-insensitive (including the device prefix); Unix paths are normalized and symlinks resolved when possible. Multiple different ports can be used concurrently. A failed open, disconnect, cancellation, disposal or worker failure releases the reservation after the transport is disposed. The operating system/driver still arbitrates physical aliases and access by other processes. No cross-process sharing or automatic reconnect.

Browser core shares object-identity reservations among scanner instances in the same JavaScript realm, even if Wisej embeds the script for each control. It releases on close or failed open. This is not a hardware identity registry across tabs, browsers or processes; native browser/OS exclusivity remains authoritative. Permissions, secure context, direct user gesture, authorized reconnect and browser-local device access are unchanged; no server COM access or VID/PID-based identification of identical devices.

Windows/Linux/macOS use System.IO.Ports; WebAssembly uses the existing BrowserSerialReader/Web Serial path, not this desktop component. Mobile/unsupported desktop targets continue to reject serial access. No hardware drivers or generic device protocol changes.

## Verification

Existing barcode/GS1 tests remain intact. Added hardware-free managed tests exercise designer metadata, design-time guard, settings snapshot, event delivery, contention between instances/API modes, distinct ports, release, cancellation, dispose and failed opening. Node tests use mocked SerialPort to cover same-object contention, different ports and release after failure. [PR #60 full quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53189249334) succeeded in all 46 jobs, including the managed and Node barcode/serial test steps on all three OSes. The Linux log explicitly reported PASS F21.4.8.8. See [final acceptance record](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.9-Final-Validation.md). Physical scanner and interactive designer acceptance require a real device/IDE; no hardware certification claimed.

# Residual DEV utility, control and RAD parity

Baseline 0.31.0; post-PR #58 NT commit `4e0dfbc6c4f65c22b77af1130694025076dbb0b3`.
No change to DEV, the three consolidated distributions, dependencies, repository authorization or provider contracts.

## Differential audit

The complete [F21.4.1 inventory](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.1-Dev-NT-parity.md) covers 320 DEV and 156 NT
C# files at fixed revisions. DEV's current head remains `8216578db6e71c28e4afcda629a01074dd710c99`,
so that audited source inventory is unchanged. The NT [35-commit delta](https://github.com/gdelgiovine/PasseroFramework-NT/compare/aa1bc3e8542bfadfcb267a234efddcf173a5ff5c...4e0dfbc6c4f65c22b77af1130694025076dbb0b3)
contains 147 changed paths, including 54 production C# files. All 113 changed
non-documentation paths were acquired from the fixed revision; the existing
capability register is reassessed below against the delta, source and phase
documentation. This is a capability-level differential review, not a fresh
compiler-certified enumeration of every exported signature or runtime behavior.
See [source delta inventory](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/audits/F21.4.8.7-NT-delta.md).
 
| F21.4.1 area | Current assessment / F21.4.8.7 decision |
| --- | --- |
| M01 Model | Existing generated/cached POCO metadata; no mandatory DEV inheritance. |
| M02 DTO | ModelDtoMap and staged RAD mapping (F21.4.2). |
| M03 Contexts | Explicit factory/session/UoW, intentional alternative. |
| M04 EF6 | Obsolete for .NET 10; not reproduced. |
| M05 DB objects | SchemaPlanner/Administration F21.4.5; DB2, arbitrary stored procedures and mutable context façade excluded. |
| M06 CRUD | VM-owned row/position/shadow; stateless repository retained. |
| M07 Transactions | UoW and Hybrid complete at capability level. |
| M08 Results | Immutable ExecutionResult; legacy mutable carrier intentionally not reproduced. |
| M09 VM RAD | Core lifecycle and navigator per-action followups; explicit nested coordinators rather than automatic arbitrary registry. |
| M10 Binding | RadBinding and ModelComponent F21.4.2; typed choice/UI helpers added here. |
| M11 ACL/auth | Host authentication/DEV ACL F21.4.8.5 and restrictive field policies F21.4.7; external providers/manual admin acceptance pending. |
| M12 Lookup | DbLookUpTextBox/N and LookupSession F21.4.3. |
| M13 Navigator | Configurable toolbar, shortcuts, row identity and grid/collection helpers F21.4.4; native repeater layout remains platform-owned. |
| M14 QBE | Seven modes, typed dates/code, presets, nested rules; per-editor operator caption resolver added. Raw SQL reverse parsing deliberately excluded. |
| M15 Reporting | ReportOutputPolicy/catalog F21.4.7, native/RDL adapters; engine-specific printing/export fidelity remains manual acceptance. |
| M16 Designer model | ModelComponent F21.4.2. |
| M17 Layout | ResponsiveFieldPanel F21.4.7; centering helper added. Native layout replaces global recursive DPI scaler. |
| M18 Control helpers | GridEditorNavigation and identity helpers exist; typed TreeView and ComboBox utilities added. Native TreeViewComboBox, repeater and global form/page registry not emulated. |
| M19 Text controls | TextBoxFramed F21.4.8.6; GDGTextBox metadata and restrictive RAD binding added. |
| M20 Barcode | Reader and AIM/GS1 F21.4.8.1; generation/font factory outside clarified reader scope. |
| M21 Serial/media | Reader-specific serial desktop/browser integration F21.4.8.1/2; generic device protocols and camera/media acquisition/secure transfer remain separate work requiring host/device acceptance. |
| M22 Business metadata | Explicit SystemName/ObjectName attributes and bounded-by-input catalog hierarchy added; no security grants. |
| M23 Configuration | DatabaseOptions/DI and standard configuration; no mutable global config. |
| M24 Schema/export | SchemaPlanner/Administration, TabularData, FileUtilities F21.4.5. |
| M25 SQL | QuerySpec, authorized SqlQuerySpec, whitelisted builder; no arbitrary SQL rewriting. |
| M26 Reflection/cloning | Cached/generated model metadata and detached snapshots retained; no arbitrary late-bound invocation/cloning. |
| M27 General utilities | ScalarConversion, ChoiceList, FileUtilities, TabularData already present; DEV string lists and fixed-width code sequence added. Ordinary BCL operations stay BCL. |
| M28 Cryptography | Host authentication uses PBKDF2 and standard primitives; no duplicate cryptography façade. |
| M29 HTTP/JWT | ASP.NET optional host module F21.4.8.5; validated signed JWT, external identity deployment not certified. |
| M30 Scaffolding | FormScaffolder F21.4.6 and generated Store example; VSIX wizard not ported. |
| M31 Demo models | Shared annotated entities; legacy test-only projections remain demo-specific. |
| M32 Demo forms | Existing paired demo forms, generated Store and runtime fixtures; not a full port of every DEV sample or visual designer. |
| M33 Tests/tooling | Existing NT headless, live DB, AOT and browser CI; preserve all tests. |
| M34 Shims | Old framework resources/compiler shims obsolete. |
| M35 Enum/localization | ChoiceList.FromEnum explicit caption delegate; native typed choice binding and per-editor QBE localization added, no global resource resolver. |

## Newly ported contracts

### String lists and code sequences

Adapted from DEV [ControlStringListHelper.cs](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.Controls/ControlStringListHelper.cs)
and [StringHelper.cs](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework/Passero.Framework.StringHelper.cs).
`StringListHelper.ConvertToList` trims and discards empty entries; `ConvertToString`
joins with commas. This is metadata syntax, not CSV quoting or a security list.
`CodeSequence.Next("AZ-99")` returns BA-00; uppercase letters/digits carry and
wrap, other characters are fixed. The masked overload requires equal lengths,
using 0 for digits, A for uppercase letters, F for fixed characters.
It rejects invalid masks/inputs rather than silently normalizing them.
It is not a unique identifier generator or a concurrency-safe database sequence.

### Business hierarchy

Adapted from DEV [BusinessAttributes.cs](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.BusinessSystem/BusinessAttributes.cs).
Class and property annotations identify a descriptive business catalog.
`BusinessAttributes.Describe<T>()` is an explicit opt-in metadata reflection
operation on a known type, annotated for the trimmer; use explicit descriptors
instead for reflection-free execution. No assembly scanning, property value
reads, inferred permissions or global registry. `BuildBusinessHierarchy`
returns a read-only tree with distinct paths and rejects ambiguous names.

### Native controls utilities

Adapted from DEV [ControlsUtilities.cs](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework/Passero.Framework.ControlsUtilities.cs)
and [EnumHelper.cs](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework/Passero.Framework.EnumHelper.cs).
Use the same API in each platform namespace. TreeViewLoad validates the entire
typed tree before replacing nodes, including duplicate/missing parents,
cycles and limits (10,000 nodes, 128 levels by default). Node.Tag is the typed
key, Name is its invariant string, Text is caller-provided. No DataTable.Select
expressions, numeric key coercion or unbounded recursion.
LoadChoices populates an unbound ComboBox from existing ChoiceList entries;
TryGetSelectedChoice retrieves a typed value without reflective member lookup.
CenterControlInParent is a one-time native location calculation, not a global
layout/scaling engine. Existing GridEditorNavigation remains the traversal API.

```csharp
ControlsUtilities.TreeViewLoad(tree, new[]
{
    TreeItem<int>.Root(1, "Customers"),
    TreeItem<int>.Child(2, 1, "Active")
});
ControlsUtilities.LoadChoices(combo, ChoiceList.Boolean("Yes", "No"));
combo.SelectedIndex = 0;
if (ControlsUtilities.TryGetSelectedChoice<bool>(combo, out var active))
{
    // Use active in the normal staged RAD/VM path.
}
```

### GDGTextBox and QBE localization

DEV [GDGTextBox](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.Controls/GDGTextBox/GDGTextBox.cs)
is a native textbox with business metadata and legacy visibility/editability
metadata. NT provides this class in both UI libraries with toolbox/binding and
designer metadata. Legacy lists and flags never grant rights. The explicit
`BindSecurityPolicy(binding, member)` requires a caller-owned RadBinding
with a restrictive presentation policy and delegates entirely to that
existing binding; do not bind the same control independently. Call
`ApplySecurityRules()` to refresh it. Dispose/detach the RAD binding before
disposing its controls. An unbound GDGTextBox behaves as an ordinary TextBox.
The repository remains the authorization boundary.

DEV [QueryBuilderLocalizer](https://github.com/gdelgiovine/PasseroFramework.Dev/blob/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.Controls/QueryBuilder/QueryBuilderLocalizer.cs)
provides a custom resolver. NT `QbeQueryBuilder<T>.SetOperatorCaptions` is
per-editor/session rather than process-global, supports explicit culture,
falls back to enum names and refreshes existing labels without changing rules.
Native WinForms-NT subset builder labels are platform-owned.

## Validation and limits

New Core tests and both existing UI binding suites cover these contracts,
invalid tree/metadata inputs, no-policy security rejection, revocation,
designer metadata and unchanged QBE rule JSON during localization.
No test cases removed. Validated at `0cfd080`: [PR #59 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53185391618) completed successfully (30/30 jobs inspected), including Linux, Windows, macOS, Core/UI regression and packaging. Interactive designer/visual validation,
external devices, full browser AOT and the remaining optional integrations
are not certified. This PR does not start F21.4.9.

# TextBoxFramed

## DEV-first audit and compatibility

Source: [PasseroFramework.DEV, TextBoxFramed at 8216578](https://github.com/gdelgiovine/PasseroFramework.Dev/tree/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.Controls/TextBoxFramed).
DEV derives directly from Wisej.Web.TextBox, with an empty designer initialization;
its Paint handler draws the configurable vertical lines and its MaxLength setter
fits the width. NT had no equivalent control. This port retains the native
TextBox rather than wrapping it or creating another binding adapter. The
original DEV repository is not modified.

| Property | Default |
| --- | --- |
| MaxLength | 10 (minimum 1) |
| VerticalLineHeight | 100 (0 hides separators) |
| PenColor | LightGray |
| PenSize | 1 (finite, positive) |
| PenStyle | Solid (standard dash styles; Custom requires a pattern and is rejected) |
| VerticalLineStep | 1 (minimum 1) |
| Font | Courier New, 12 pt |
| AutoFitWidth | true (new optional opt-out) |
| ToolSlotWidth (Wisej only) | 40 (estimated width per visible tool) |

The two adapters share separator geometry and drawing; major boundaries use
PenStyle, intermediate group boundaries use dots. The original drawing and
automatic sizing semantics are retained with corrections: font metrics are
recomputed on font changes, tool widths are reset and assigned to the correct
side, centered alignment is supported, and the drawing enumerates only visible
boundaries rather than allocating MaxLength-sized arrays and measuring prefixes.
Automatic width is capped at 32767 pixels. Native text, keyboard, validation,
read-only state, BindingSource and RAD binding remain inherited.

## Usage and design-time

Use `Passero.Framework.NT.Wisej.TextBoxFramed` with Wisej.NET 4.1, or
`Passero.Framework.NT.WinFormsNT.TextBoxFramed` with WinForms-NT.

```csharp
var code = new TextBoxFramed
{
    MaxLength = 16,
    VerticalLineStep = 4,
    VerticalLineHeight = 35,
    PenColor = Color.SteelBlue
};
// Alternatively bind through the normal native Text binding or RAD binding.
code.DataBindings.Add("Text", source, "Code", true, DataSourceUpdateMode.OnPropertyChanged);
```

The public parameterless control has ToolboxItem, DefaultBindingProperty,
Category, Description and DefaultValue metadata and inherits the platform
TextBox designer. Add the control to the toolbox from the corresponding UI
assembly. No custom designer or extra dependency is required; existing Wisej
Windows designer TFM support is unchanged. Set AutoFitWidth to false when
Dock/Anchor or a responsive layout should control the width. Set the font
first where possible. After changing tool visibility, adding/removing tools,
changing padding or changing the theme's tool widths, call RefreshFrameLayout;
ToolSlotWidth can be set to match the theme. Wisej uses the original background
Paint mechanism; WinForms-NT uses its native OnPaint hook, without Win32/GDI
interop.

Framing is for single-line, monospaced fields; proportional fonts and RTL
text do not guarantee character-to-line alignment, and multiline text retains
native editing without separators. Exact font and theme metrics depend on the
platform. Visual acceptance (desktop, browser, DPI, theme and interactive
Visual Studio designers) remains separate from automated tests.

## Regression coverage

Both existing UI binding test programs exercise default values and serialization
metadata, native editing, validation, fitting and clipping, repeat layout,
left/right/center geometry, group and height rules, extreme lengths, RAD
BindingSource editing and field presentation policy using the new native subclass.
No Core, database, authentication or scanning changes, package additions,
version increase or subsequent F21.4.8.7 work are included.

## CI binding smoke hang

Run 53128761943 showed a long-running WinForms-NT binding smoke after the
TextBoxFramed and F09 success markers. The F10 cancellation and F10.1 follow-up
cases contain genuinely asynchronous waits; the console fixture did not pump a
UI synchronization context after native control creation. The WinForms-NT test
host now reuses the established F18 headless pump pattern, runs the same shared
cases on the owning thread and checks thread affinity after asynchronous waits.
A five-minute fixture watchdog and a ten-minute CI step timeout on Linux,
Windows and macOS fail rather than hang; per-suite start markers aid diagnosis.
Wisej continues to execute the same shared tests without the WinForms host.
No test cases or business behavior were removed. The [quality gate for commit `80daae0`](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53135015882) completed successfully; the full builds and both UI binding/navigator suites passed on Linux, Windows and macOS. Linux logs confirm the cancellation, F10.1 follow-up and owner-thread message-pump regression checks passed.

# Host authentication and authorization

## DEV-first source audit

Baseline: PasseroFramework.Dev commit `8216578db6e71c28e4afcda629a01074dd710c99`.
The original PR only provided a host identity bridge; this revision ports the existing DEV subsystem rather than replacing it with a reduced model.

| DEV source | NT disposition |
| --- | --- |
| Passero.Framework.Base.Security.cs | Port ACL, deny-overrides, resource defaults/exceptions, user/role/group JSON, built-ins, local authentication, password hashing, CRUD, retry throttling, lockout and last-admin protection into DevSecurity.cs |
| Passero.Framework.Base.SecurityComposition.cs | ClaimsSecurityPrincipalProvider and DEV ACL to explicit NT policy adapter; resource aliases support migration of old model and view-model IDs |
| AuthenticatedSecuritySession | Explicit HostAuthorizationScope; no ambient/global login, bounded lifetime and account-version revocation |
| JwtAuthHandler, JwtUrlAuthenticationMiddleware, JwtProtectedPreWisejCommandHandler | Standard named ASP.NET Core JWT bearer handlers, separate stateless REST command delegate and interactive URL-to-cookie middleware |
| DEV Startup.cs | Optional cookie, JWT and OIDC configuration for Microsoft / Google; normal host middleware and routing |
| LoginPage, AuthenticationAdministrationForm | Optional Wisej.NET 4.1 and WinForms-NT runtime forms with native controls, masked password input and command-level authorization |
| MVC/System.Web / .NET Framework host | Not ported; NT targets .NET 10 |
| PreWisejCommandRouter | Native ASP.NET Core routing, arbitrary endpoint paths; no duplicate legacy router or diagnostic legacy URL requirement |

The three existing default distributions and Core are unchanged. The four optional source projects are Authentication, Authentication.AspNetCore, Authentication.Wisej, Authentication.WinFormsNT. Only the server companion references the optional standard JwtBearer and OpenIdConnect packages. The UI modules are runtime-built reusable forms, not changes to demo/tester or their designers.

## Local identity and ACL storage

The DEV JSON schema and its case-insensitive principal ID matching are preserved, including role:/group:/user: prefixes, group roles, system accounts, explicit entries, wildcard/namespace defaults, resource exceptions and $currentUser. Native source-generated System.Text.Json replaces Newtonsoft.Json. Existing PBKDF2-SHA256 hashes are verified using their stored iteration count (100,000–2,000,000); new hashes use 600,000 iterations, random salt and fixed-time comparison. No default password is installed. Restrict store files to the trusted process using host filesystem ACLs. Use one identity provider instance per file/host process; a JSON store is not a distributed authentication database. For multi-instance deployment implement a shared backend and security-version service under the provider contracts. Reload a singleton explicitly after trusted external changes. Never expose the store's raw write APIs to untrusted callers.

Bootstrap offline from a secured directory, not from a public startup endpoint:
```csharp
JsonSecurityPrincipalProvider.Save(path, new JsonSecurityIdentityDocument());
var store = new JsonSecurityPrincipalProvider(path);
store.SetUserPassword(AuthenticationBuiltinIds.AdministratorUser, secretFromSecureProvisioning);
store.SetUserStatus(AuthenticationBuiltinIds.AdministratorUser, true, false);
```
Only do the initial save for a new file; it overwrites the given path by design. Configure HTTPS, rate limiting, protected storage and secret rotation at deployment. Account retry throttling in the JSON provider is process-local; use upstream rate limiting as well.

Configure a JSON ACL (or migrate DEV's existing ACL JSON). Explicitly grant the Application/Method/UIObject/View/Report resources used by the app. A DEV ACL's Model and Repository entries must both allow the requested operation; a configured ViewModel resource must also allow. Resource aliases permit old DEV identifiers. A DEV allow does not grant unrestricted rows: an explicit NT DataGrant must be returned for each mapped operation. Unknown grants deny. Preserve existing per-field UI and report-policy contracts; they are not replaced by ACLs.

```csharp
using Passero.Framework.NT;
using Passero.Framework.NT.Authentication;
using Passero.Framework.NT.Dapper;

var acl = new JsonAccessControlListProvider(aclPath);
var policy = new DevAclAccessPolicy(acl, "local-app", [
    new("security.admin", SecurityScope.Application, "security.admin"),
    new("sales.open", SecurityScope.View, "Sales")
], [
    new(typeof(Customer), DataOperation.Read, id =>
        int.TryParse(id.TenantId, out var tenant)
            ? new DataGrant(false, [new(nameof(Customer.TenantId), tenant)]) : null,
        ModelResourceId: "Legacy.Customer",
        RepositoryResourceId: "Legacy.Customer")
]);
// Tenant is resolved by a trusted server/desktop host, not a browser form.
using var scope = store.OpenLocal(userName, password, "local-app", policy,
    DateTimeOffset.UtcNow.AddHours(1), tenantId: serverSelectedTenant);
await using var session = scope.CreateSession(auth =>
    new DapperRepositoryFactory(databaseOptions with { Authorization=auth }));
```

OpenLocal snapshots the effective principal IDs and local account revision. Password, status, role/group and effective membership changes revoke existing scopes, even if a change is later undone. The snapshot is specific to the store instance; no password hash in the claims or UI. Explicit logout revokes the scope; old already-delivered data is not retracted. F16 independently checks authorization before commits and rolls back denied writes. Revocation is not an atomic distributed transaction with a remote IdP. External principals use HostAuthorizationScope.Open or AuthenticatedRequest.OpenAsync with a mandatory thread-safe current-session check; never infer or construct a trusted identity from client data. DEV ACL principal comparisons remain case-insensitive: configure an issuer with case-insensitive unique subject identifiers or map external identities to unique canonical IDs on the trusted server. Use independent ACL/tenant policy configuration where tenants should have different permission assignments.

## UI

Reference Authentication.Wisej or Authentication.WinFormsNT. Both provide AuthenticationLoginForm and AuthenticationAdministrationForm; the host supplies login callback and takes ownership of the scope. For federated login, supply optional Microsoft/Google callback that begins the host's configured challenge (system browser/authorization code flow on desktop, no embedded credential collection). An optional guest callback is only for public UI; JsonSecurityServiceFactory.CreateAnonymous exposes DEV anonymous ACL hints, not an authenticated repository scope. Administration uses a permission-checking facade:
```csharp
var admin = new AuthorizedAuthenticationUserStore(store, scope, "security.admin");
new AuthenticationAdministrationForm(admin).Show();
```
The raw store is trusted infrastructure; only the facade is passed to the form. It checks every read and write, including password changes. A local host must own the JSON store; a browser/WASM client must instead use a trusted backend login and management API. The login form takes a callback returning HostAuthorizationScope; do not make a client-created scope authoritative. The existing WisejEditSession and WinFormsNtEditSession accept scope.Authorization via OpenAuthorized. Host closes protected windows and clears visible data at logout/revocation. Native designer and runtime form interaction still require platform acceptance.

## ASP.NET Core JWT and OIDC

```csharp
builder.Services.AddAuthentication()
    .AddPasseroCookie()
    .AddPasseroJwt(jwtIssuer, jwtAudience, secretKey: jwtSecret)
    .AddPasseroOidc("Microsoft", microsoftTenantAuthority, microsoftClientId,
        microsoftClientSecret, "/signin-microsoft")
    .AddPasseroOidc("Google", "https://accounts.google.com", googleClientId,
        googleClientSecret, "/signin-google");
```
Register only configured providers; store secrets securely. A certificate can replace the HMAC secret. JWT validation uses standard signed-token handlers with explicit issuer, audience, required expiry, signature and algorithm. Configure JWT bearer and payload mapping `new HostIdentityOptions("sub", RoleClaimType: "role", RequiredIssuer: jwtIssuer)` (and appropriate group/tenant claims). The optional X-Payload-Token has a separate named handler; invalid, mismatched subject/issuer/tenant or expired tokens are rejected. No raw bearer or payload token is persisted. Ordinary API endpoints can use JwtRequestAuthorization.Protect with an explicit current-session validator and request-local policy/handler. Register REST dispatch before Wisej and the JWT URL bootstrap. REST requires HTTPS plus the bearer header regardless of any browser cookie; it never creates a cookie/session. ASP.NET Core route matching replaces the DEV PreWisej router. On the interactive side, UsePasseroJwtUrls requires an explicit route predicate, HTTPS and GET when a bearer is present, creates an expiring encrypted cookie ticket no longer than the JWT (maximum 30 minutes), preserves the original application URL and never captures HttpContext. Register before UseWisej only for interactive routes. Protect cookie/IdP callbacks with the host's authentication middleware, configure logout/revalidation and challenge endpoints; no open redirect from input. Host handles OAuth/OIDC configuration, external account linking and durable server/session revocation. Desktop native OIDC requires a host-controlled system-browser callback flow; the server OIDC adapter is not a desktop token acquisition library.

## Verification

The provider regression suite now checks DEV JSON roundtrip, role/group memberships, default/exception ACL rules, deny precedence, unauthorized administration, local hashing, last-admin protection, password and status revocation, actual tenant-scoped repository queries and denied writes. Real signed JWT tests exercise standard handlers, expiration, audience, invalid payload, subject mismatch and successful REST authorization. The pre-existing NT tests cover snapshot isolation, precommit revocation and SQL approval. CI passed at `1f5cc08` ([quality gate / PR #57](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53123488317); 30/30 inspected jobs succeeded). Linux output explicitly confirms DEV ACL and host authentication parity for SQLite with Dapper and EF Core, also in reflection mode. Windows/macOS builds and package audit passed; the vulnerable transitive Microsoft.Bcl.Cryptography 10.0.2 was replaced by 10.0.16. Actual external Microsoft/Google login, interactive Wisej/WinForms-NT authentication and administrator UI, distributed store and full WASM/AOT UI acceptance remain unverified. No credentials or provider secrets are supplied in the repository.

# Barcode Reader and GS1

Baseline 0.31.0. Optional source projects, excluded from the three consolidated distributions.
This phase concerns **reading** barcodes, not generating or drawing them.

## Design

- `Passero.Framework.NT.Barcode`: no platform or third-party dependency. Immutable scan result, AIM recognition and bounded GS1 parsing.
- `Passero.Framework.NT.Barcode.Wisej`: bridges the existing Wisej.NET 4.1.10 `Wisej.Web.Ext.Barcode.BarcodeReader` (camera, image, scan mode and browser permission remain native). No duplicated ZXing dependency in the Wisej module. The DEV-style SerialBarcodeReader uses the shared browser Web Serial transport.
- `Passero.Framework.NT.Barcode.WinFormsNT`: designable component with managed ZXing.Net 0.16.11 (Apache-2.0), native WinForms-NT keyboard-wedge input, grayscale frame and Drawing-NT bitmap decoding. No P/Invoke or Windows-only imaging library in the reader code. Optional desktop serial access uses System.IO.Ports 10.0.16; browser access uses the shared JS module.

Reference the wanted project in the host, or pack it and its portable dependency explicitly with `dotnet pack`. The standard three-distribution script and Core package dependency graph are unchanged. No optional package is published by this change.

## Wisej.NET

Place the native BarcodeReader and Camera on the form, configure camera permission and ScanMode (Manual, Automatic, AutomaticOnce) in the native component. Keep the bridge in a form field, dispose it on form disposal. The camera extension is a host opt-in, not part of Passero.

```csharp
var bridge = new Passero.Framework.NT.Barcode.Wisej.WisejBarcodeReader(barcodeReader1);
bridge.ScanSuccess += (_, e) =>
{
    if (e.Scan.Gs1Error is null)
        textBoxCode.Text = e.Scan.GetAiValue("01") ?? e.Scan.Value;
};
// Native reader.ScanImage() requests a camera scan in Manual mode.
// bridge.ScanImage(bitmap) decodes a caller-owned image.
// bridge.Dispose() unsubscribes; the form owns the original reader.
```

Wisej returns decoded text, not guaranteed AIM or format metadata. Use AssumeGs1 only with a known GS1 source; normal QR text is not automatically treated as an element string.

## WinForms-NT

```csharp
var reader = new Passero.Framework.NT.Barcode.WinFormsNT.BarcodeReader(components);
reader.Input = scannerTextBox; // optional, focused keyboard-wedge with Enter terminator
reader.ScanSuccess += (_, e) =>
{
    if (e.Scan.Gs1Error is null)
        productCodeTextBox.Text = e.Scan.GetAiValue("01") ?? e.Scan.Value;
};
// reader.ScanImage(bitmap); // caller-owned Drawing-NT Bitmap
// reader.ScanFrame(new BarcodeFrame(width, height, grayBytes));
// await reader.CaptureAsync(hostFrameSource, cancellationToken);
```

The source owns the data and permissions. ScanFrame expects tightly packed Gray8 (one byte/pixel); maximum 4,194,304 pixels. ScanImage composites transparency over white and is intended for single images; for live streams use Gray8 directly. No scan returns null without a success event. Use UI-context calls, one in-flight capture per reader. Cancellation is checked between asynchronous acquisition and synchronous decoding; the ZXing CPU call itself is not interruptible. The keyboard textbox remains unchanged; the app can explicitly clear it when appropriate. No automatic Model writes or repository updates; use existing typed binding or explicit ViewModel commands.

| Environment | Supported reader path | Capture boundary |
| --- | --- | --- |
| Windows/Linux/macOS | USB HID wedge, virtual COM/RS232 using System.IO.Ports, bitmap, packed frame | Host-provided camera acquisition |
| Browser/WebAssembly | Web Serial, managed frame decoder and focused keyboard input (requires runtime validation) | Host-provided browser camera permission and frame transport |
| Android/iOS | Managed decoder source design; not tested | Host-provided mobile camera acquisition |
| Wisej.NET | DEV-style Web Serial scanner, native reader camera and image, explicit text submission | Existing native Camera and browser permissions |

WinForms-NT live camera drivers and actual browser/media capture integration are **not implemented** here; no documented common WinForms-NT camera API was established. IBarcodeFrameSource is the explicit acquisition seam, not a camera driver. Barcode-specific serial transport is integrated with F21.4.8.2; general device protocols and media acquisition remain follow-ups. No full-browser AOT certification.

## DEV-style serial scanner

Source reference: DEV SerialBarcodeReader.cs and webserialbarcodecore.js. The active DEV resource uses Web Serial in the client browser, not the Wisej server's serial ports. The NT implementation replaces the permissive DEV framing with a bounded transport. It keeps ASCII 29 (GS) as a byte through Base64 rather than substituting é. Latin-1 is the compatibility default; select Utf8 for a UTF-8 device. Frames end on CR/LF (CRLF coalesces), or after configurable idle (default 300 ms, zero disables idle). Configure the scanner to send CR or LF to separate rapid consecutive barcode scans reliably. Maximum 8192 bytes/frame. In the browser oversized frames are discarded until the next boundary with an error; desktop overflow terminates the current acquisition explicitly. No implicit reconnection to an ambiguous identical VID/PID device.

### Wisej client-local reader

Add the Passero.Framework.NT.Barcode.Wisej.SerialBarcodeReader button control to your form. Configure BaudRate, IdleMilliseconds, UsbVendorId, UsbProductId, Utf8 and AssumeGs1 before control creation. Click the button directly to open the browser port picker; click again to disconnect. Events OnConnect, OnDisconnect, OnBarcodeScanned and ScanError are per instance. DeviceId is informational only, not an authorization grant. Reconnect() uses only the same previously authorized port instance in the current client lifetime. Hiding/removing the widget closes the device; explicitly disconnect on owner teardown. Browser must support Web Serial in a secure context; device selection requires user activation.

```csharp
serialBarcodeReader1.OnBarcodeScanned += (_, e) =>
{
    if (e.Scan.Gs1Error is null)
        productCodeTextBox.Text = e.Scan.GetAiValue("01") ?? e.Scan.Value;
};
```

### WinForms-NT desktop

For the design-time component, properties, events and exclusive multi-instance lifecycle see [F21.4.8.8 — Desktop RAD](#serialbarcodereader-desktop-rad). The existing pull-based API remains available. Use System.IO.Ports via the optional WinForms-NT assembly. Enumerate ports, choose one explicitly, and hold the cancellation token for the owning form. The async enumeration returns on the caller's context if that context is present; never update controls from a worker context. Dispose the enumeration/cancel before closing the form. Reconnect by starting a new explicit enumeration after termination. A full bounded scan queue fails rather than silently discarding data.

```csharp
var scanner = new Passero.Framework.NT.Barcode.WinFormsNT.SerialBarcodeReader();
var ports = Passero.Framework.NT.Barcode.WinFormsNT.SerialBarcodeReader.GetPortNames();
var options = new Passero.Framework.NT.Barcode.WinFormsNT.SerialScanOptions(selectedPort);
await foreach (var scan in scanner.ReadScansAsync(options, formCancellationToken))
{
    if (scan.Gs1Error is null)
        productCodeTextBox.Text = scan.GetAiValue("01") ?? scan.Value;
}
```

### WinForms-NT browser

Copy Browser/serial-core.js and Browser/serial-browser.mjs from the portable Barcode project into the browser host's static web assets, in the same folder (e.g. wwwroot/passero). Load the module before user interaction. Call ConnectAsync during a real client gesture; if the host event loses transient activation, connect from the browser JS host gesture instead. Poll from the UI context for connected, disconnected, error and scan events; dispose the reader when the form closes. This is a real JS interop implementation but actual WinForms-NT WASM browser verification remains pending.

```csharp
var scanner = await Passero.Framework.NT.Barcode.WinFormsNT.BrowserSerialReader
    .CreateAsync("./passero/serial-browser.mjs");
// In a direct gesture: await scanner.ConnectAsync();
// In a UI timer: var evt = scanner.Poll();
// On close: await scanner.DisposeAsync();
```

## GS1 scope

Source audit: DEV `AimBarcodeDecoder.cs` and `Gs1ApplicationIdentifier.cs` in `Passero.Framework.Controls/BarcodeReader`. This is a new bounded interpretation contract rather than copying the old permissive map. It preserves raw text, recognizes selected AIM prefixes, ASCII GS/FNC1, HRI parentheses and GS1 Digital Link with 01/00/414 primary keys. Legacy replacement of Unicode é and literal escape sequences is **opt-in**. No URI is opened. Unknown/truncated/duplicate AIs return Gs1Error without partial fields; variable fields are not split by guessing. Supported identifiers: 00, 01, 02, 10–13 (except undefined), 15–17, 20–22, 30, 37, 240, 241, 250, 251, 400, 401, 410–416, 420, 422, 3100–3105, 3200–3205, 3300–3305, 390x, 392x. Check digits for GTIN/SSCC/GLN and numeric lengths are validated; no full GS1 specification/character-set/date/qualifier certification. The host validates business keys and authorization before persistence.

## Verification

CI builds both optional UI projects and runs managed scan/GS1 tests on Linux, Windows and macOS, with a specific Windows Wisej designer-target compile. Tests use synthetic QR, Code128 and DataMatrix matrices (quiet-zone fixture and pure DataMatrix fallback), framing and binary GS round trips. Node tests use mocked SerialPort and cover framing, overflow, picker cancellation, missing API and disposal. Initial PR #56 commit 36756a5 compiled on all three platforms but failed the DataMatrix test; the revised algorithm and fixture were subsequently validated by the full [PR #60 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53189249334) (46/46 jobs, barcode/serial tests passed on Windows, Linux and macOS). No peripheral claims. Hardware/camera, interactive designer, actual WASM execution for this module and full GS1 conformance remain pending. Physical hardware, camera and actual serial browser acceptance remain separate from this automated CI evidence.

References: [Wisej Barcode 4.1](https://docs.wisej.com/extensions/extensions/barcode/), [ZXing.Net](https://www.nuget.org/packages/ZXing.Net/0.16.11), [DEV source](https://github.com/gdelgiovine/PasseroFramework.Dev/tree/8216578db6e71c28e4afcda629a01074dd710c99/Passero.Framework.Controls/BarcodeReader).

# Reporting, UI security and responsive controls

Baseline: 0.31.0. Shared contracts and native UI implementations for WinForms-NT
and Wisej.NET 4.1. No new packages or replacement of the repository authorization
pipeline.

## Report catalog and output authorization

Supply a trusted, session-specific `IReportOutputPolicy` to the extended
`QbeReport<T>` constructor, passing the existing secondary datasets and parameters
(or null) and the policy as the final argument. The original constructor remains
available. The policy receives the report name, action and format and must explicitly
allow each combination. Exceptions fail closed.

- `Preview`: rendered PDF or HTML; the UI selects a supported and allowed format.
- `Export`: any format advertised by the renderer. The original core
  `RenderAsync` is the export boundary; `RenderForAsync` accepts an explicit action.
- `NativePreview`: access to the native viewer and its capabilities, including
  any viewer-provided print/export affordances. Grant only to authorized users.

Use `AvailableFormats(action)` and `CanOutput(format, action)` to populate choices.
The core checks access before querying, before rendering and before publishing
rendered output. The UI refreshes permitted choices and removes revoked cached
results when `RefreshOutputOptions()` is called. No policy means the legacy
unrestricted output behavior for supported formats; portable previews remain
limited to PDF/HTML. An explicit output policy disables the inherited raw grid
export to prevent bypassing the report's output decisions.

For catalog visibility and activation:

```csharp
manager.Register("Sales", CreateSalesReport, () => CanOpenSalesReport());
manager.RefreshReports();
reportForm.RefreshOutputOptions();
```

The catalog checks permission again at activation, including after factory creation.
Policy decisions are synchronous; use trusted host state rather than a remote call
on each UI event.

These are application-level restrictions, not DRM or replacement for row/column
authorization. Trusted callbacks and native viewers receive data; previously
downloaded, printed or presented data cannot be recalled. Use repository permissions
and authorized projections for confidential data. Authentication, user/role
administration and vendor-specific viewer lockdown remain host responsibilities.

## RAD field presentation

Implement `IFieldPresentationPolicy.GetPresentation` to return Hidden, ReadOnly
or Editable for the session identity, model, member and current edit operation.

```csharp
var binding = component.Attach(viewModel, validation, fieldPolicy);
binding.BindText(nameTextBox, nameof(Customer.Name));
binding.RefreshState();
```

The opt-in policy intersects existing metadata and repository permissions. Hidden
controls are cleared and hidden; read-only controls cannot write. A pending edit
whose permission is revoked cannot be flushed, even if permission is subsequently
restored, until the editor is reset/undone. Exceptions fail closed. Call
`RefreshState()` when external policy state changes. Bind after the parent is visible
so native effective visibility is captured correctly.

Only direct RAD bindings are supported with this policy: native BindingSource
could repopulate restricted controls, so combining it with a field policy is
rejected. It does not redact the underlying model, another control or an existing
client-side copy. Enforce data access independently in the repository.

## ResponsiveFieldPanel

Use this native FlowLayoutPanel subclass in either UI namespace. Add one container
per label/editor group; the panel owns their widths and margins, not their heights.
The layout adapts to available logical client width, wrapping and scrolling using
the platform layout engine.

```csharp
var fields = new ResponsiveFieldPanel
{
    Dock = DockStyle.Fill,
    MinimumItemWidth = 240,
    Spacing = 8,
    MaximumColumns = 3
};
fields.Controls.Add(customerGroup);
fields.Controls.Add(addressGroup);
```

The pure `ResponsiveLayout.Calculate` helper exposes deterministic breakpoints for
testing. The panel also exposes `CurrentPlan` and `Reflow()`. No custom paint or
repeated DPI scaling is required. Fixed child minimum widths should be chosen to
fit narrow layouts. Interactive designer certification and the optional
TextBoxFramed port are not included.

## Validation

Core/ORM regressions cover output decisions, revocation and renderer failure;
shared binding tests cover hidden/read-only fields, revoked pending edits and
resize behavior in both UI libraries. Existing RDL runtime smoke includes output
and catalog revocation; demo smoke exercises the portable HTML path.

# Form scaffolding and code generation

Baseline: 0.31.0. DEV offers model analysis and separate repository, ViewModel,
form and designer templates through its code generator and Visual Studio
extension. NT now supplies deterministic, dependency-free development-time
scaffolding using the existing entity metadata (including Source Generator
metadata), rather than introducing a second ORM or copying the DEV VSIX.
The existing compile-time metadata generator is unchanged.

## Generate from an existing model

In a developer console project referencing the existing model assembly and
PasseroFramework-NT Core (or the consolidated package):

```csharp
using Passero.Framework.NT;
using MyApplication.Models;

var scaffold = FormScaffolder.Generate<Customer>(new(
    ScaffoldPlatform.WinFormsNT, "MyApplication.Editors"));
foreach (var file in scaffold.Files)
    Console.WriteLine($"{file.Name}: {file.Content.Length} characters");
foreach (var warning in scaffold.Warnings) Console.WriteLine(warning);

// Review the preview first. Target an authorized, empty output directory.
scaffold.WriteNewFiles(outputDirectory);
```

Select `ScaffoldPlatform.Wisej` for the Wisej.NET 4.1 target; both variants use
physical source files, with no linked designer or conditional platform imports.
The optional Name overrides the generated class/file prefix. The result is
five files:

| File | Purpose |
| --- | --- |
| CustomerForm.cs | Asynchronous runtime initialization, validation, navigator, committed-row selection and close guards |
| CustomerForm.Designer.cs | Static controls, BindingSources, ModelComponent, DataNavigatorBar, grid columns and editor layout |
| CustomerViewModel.cs | Specialized ViewModel created through the caller's PasseroSession |
| CustomerRepository.cs | Factory returning the actual session repository without hiding its capabilities |
| Customer.Scaffold.props | SDK-style Compile Update item metadata for the Form and Designer |

Place the files in the owning UI project. Copy the project's ItemGroup
metadata from the props fragment (adjust the Update paths for a subdirectory),
or import the props fragment when the generated files are at the project root.
Reference the matching existing UI package and keep the original model
assembly reference. Wisej visual projects must expose their Windows designer
TFM alongside their portable target; WinForms-NT uses plain net10.0. View
Designer opens the form's code-behind, not the Designer.cs file.

The parameterless constructor only calls InitializeComponent. Bindings are
attached in InitializeAsync to an existing authorized session, on the owning
UI context. The host owns the session and database lifetime; each form uses a
fresh editor scope. Close/dispose the form before awaiting session disposal.
Do not dispose an active form during initialization or a save. Example
(the host supplies an authorized factory/session; use the platform's
asynchronous display/lifetime pattern):

```csharp
await using var session = CreateAuthorizedSession();
using var form = new CustomerForm();
var loaded = await form.InitializeAsync(session, ct);
if (!loaded.Success)
    return; // result is safe for display; inspect trusted diagnostics separately
// Show the form; keep the session alive until the form closes.
// Use the platform's actual UI lifetime/await pattern.
```

The generated editor reuses ModelComponent, RadBinding, DataNavigatorBar,
ValidationAdapter and CommittedRowsBinding. It never writes directly through
native bindings or bypasses repository authorization. Explicit primary keys
are writable on New, existing keys are protected, and identity/computed/version
fields are read-only. Non-nullable Boolean uses CheckBox; nullable Boolean,
numeric, enum, Guid and date/time fields use culture-aware TextBox. Strings
respect metadata length, grid columns bind CLR member names, and database
column aliases remain the repository's responsibility. The generator does not
infer a relationship or lookup from matching property names. Binary fields
produce an explicit warning and require a custom editor. Text input follows
RAD conversion semantics (nullable non-string blank becomes null; string
empty text is not automatically null).

The generation API is synchronous and database-free. It produces only source
text and the project fragment, with no build scripts, credential handling,
database mutations, source edits or provider-specific SQL. Output is never
overwritten; a race or I/O failure may leave partial output, so generate into
a new directory. Paths are caller-authorized. The initial template supports
public concrete non-generic top-level model types, simple ASCII C# names and
up to 48 mapped members; the three-column scrolling static layout is a
starting point for subsequent designer customization.

## PasseroDemo generated Store editor

Both demo UI projects physically contain the generated Store form, designer,
ViewModel, repository and props fragment in Generated/; no existing designer
was overwritten. The UI projects explicitly include the designer metadata.
Regenerate into a **new** root directory for review:

```sh
dotnet run --project tests/Passero.Framework.NT.Tests -c Release -- --generate-demo-scaffolds /path/to/empty/output
dotnet run --project tests/Passero.Framework.NT.Tests -c Release -- --verify-demo-scaffolds .
```

The test harness compares these artifacts against the generator. The existing
WinForms-NT demo runtime smoke includes the actual Store editor. Wisej's
disposable-fixture browser smoke additionally supports
PASSERO_DEMO_SMOKE=1 and PASSERO_DEMO_SCAFFOLD=1. The actual generated controls
are exercised for New, Save, Update, Undo, Delete, initial key protection and
read-only authorization, with Dapper, EF and Hybrid routing in CI. The generated
repository remains a session capability-preserving factory. Existing demo
editors and their normal launch paths are unchanged.

For detached projections, use the existing ModelDtoMap and TabularData APIs;
scaffolding a CRUD editor does not make an arbitrary DTO or custom SQL
projection writable. See [RAD Binding and Model/DTO Mapping](#rad-binding-and-modeldto-mapping)
and [Library functions and DB schema tools](#library-functions-and-db-schema-tools).

## Qualification and boundaries

Tests cover deterministic generated/reflection parity, platform imports,
identifier validation, invalid/unsupported fields, safe output writes and
designer metadata, and compile/runtime smoke against actual generated files.
No new NuGet dependency or package. VSIX/IDE menu integration, hand-customized
lookup/relationship editors, additional demo entity workflows and manual
open/edit/save certification in both visual designers are not included in
this first portable generator. The full CI matrix, including Windows designer
target and Wisej browser test, must be verified before merge.

# Library functions and DB schema tools

Baseline: 0.31.0. This phase implements the portable subset of the DEV utility
inventory in the existing Core assembly, without new packages or UI dependencies.
No changes to DEV or the repository CRUD contracts are required.

## Application utility functions

- **ScalarConversion**: typed or Type-based conversion, invariant culture by
  default or explicit application culture, nullable/DBNull handling, enum,
  Guid, date/time and Base64 conversion. TryConvertTo returns false for supported
  conversion errors. Fractional-to-integral conversions and non-finite numeric
  results are rejected, rather than silently rounded.
- **ChoiceList**: typed values and captions for enum, Boolean and arbitrary
  lists. Enum aliases are deduplicated; localization is an explicit caption
  delegate, not reflection over display attributes.
- **TabularData**: explicit typed projections, or mapped scalar model columns
  using NT metadata accessors; optional mapped column names. ToDataTable
  retains declared nullable types, stores enums as their integral type and copies
  arrays. WriteCsvAsync streams caller-provided rows or a DataTable, with explicit
  delimiter/culture, ISO date/time formatting, quoting and formula-prefix
  protection. Neither helper obtains repository data nor bypasses authorization.
- **FileUtilities**: bounded asynchronous file reads, atomic unique file creation
  using CreateNew (no overwrite), and portable leaf filename sanitization.
  Paths and filesystem access must be authorized by the host. A sanitized name
  does not establish access rights or guarantee a filesystem-specific length.

```csharp
using System.Globalization;
using Passero.Framework.NT;

var culture = CultureInfo.GetCultureInfo("it-IT");
if (ScalarConversion.TryConvertTo<decimal>("12,50", out var amount, culture))
    Console.WriteLine(amount);
var choices = ChoiceList.Boolean("Sì", "No");

// Rows are supplied by the already-authorized application query.
var fields = TabularData.EntityColumns<Customer>(
    [nameof(Customer.Id), nameof(Customer.Name)], useMappedNames: true);
using var table = TabularData.ToDataTable(customers, fields);
await using var output = FileUtilities.CreateUniqueFile(exportPath);
await using var writer = new StreamWriter(output);
await TabularData.WriteCsvAsync(writer, customers, fields, ';', culture, ct);
```

CSV is a text export, not an exact typed round trip: null and empty text both
export as an empty quoted field, and formula-like text intentionally receives
a leading apostrophe. Cancellation or an I/O failure can leave partial output;
the caller owns streams and cleanup. For large inputs prefer streaming CSV
over DataTable or an in-memory file. A generated metadata accessor avoids
property reflection, but DataTable and provider-specific operations do not
establish full Native AOT compatibility.

## Schema planning and administrative execution

`SchemaPlanner` emits one immutable create-only plan, independently of a
database connection, from generated or reflection entity metadata. It respects
physical table/schema and column names, required/nullability, primary/composite
keys, identity, max length, Unicode and precision/scale. The administrator
should inspect the statement and warnings before executing it.

| DBMS | Namespace creation | Table generation | Identity | Concurrency |
| --- | --- | --- | --- | --- |
| SQL Server | CREATE SCHEMA | CREATE TABLE | IDENTITY | Int64 version, ROWVERSION |
| Oracle | Pre-provision user/schema | CREATE TABLE | GENERATED BY DEFAULT AS IDENTITY | Int64 version |
| MySQL | CREATE SCHEMA (database) | CREATE TABLE | AUTO_INCREMENT | Int64 version |
| PostgreSQL | CREATE SCHEMA | CREATE TABLE | GENERATED BY DEFAULT AS IDENTITY | Int64 version |
| SQLite | Open/provision database or ATTACH separately | CREATE TABLE | INTEGER PRIMARY KEY AUTOINCREMENT | Int64 version |

```csharp
var plan = SchemaPlanner.CreateTable<Customer>(DatabaseProvider.PostgreSql);
Console.WriteLine(plan.Statement);
foreach (var warning in plan.Warnings) Console.WriteLine(warning);

// Both the policy and the factory are provided by the trusted application host.
// The factory returns a fresh, closed administrative DbConnection.
var admin = new SchemaAdministration(DatabaseProvider.PostgreSql,
    makeAdministrativeConnection, sessionIdentity, schemaPolicy);
ExecutionResult probe = await admin.PingAsync(ct);
ExecutionResult result = await admin.ExecuteAsync(plan, ct);
if (result.RequiresReconciliation)
{
    // Inspect the DB catalog and reconcile before any repeat operation.
}
```

`ISchemaAuthorizationPolicy.IsAllowed` receives the host session context and
a structured provider/operation/schema/table/model request. It is independent
of ordinary repository authorization, and is checked before connecting and
immediately before dispatch. The host must enforce the least privileged
database account and target-specific policy; the framework does not infer a
grant from session identifiers or accept arbitrary administrative SQL.
Connections and commands are owned and disposed by the administration object
for each invocation. Ping is a read-only provider-specific query. After DDL
dispatch an exception can mean an unknown commit outcome, including on DBMSs
with implicit commits; no retries or multi-statement transactions are assumed.

### Deliberate limits

- Initial creation only: no automatic migrations, destructive DDL, database
  or user provisioning, schema discovery/diff, constraints beyond keys and
  nullability, foreign keys, indexes, arbitrary store-type overrides, defaults,
  triggers or computed expressions. Existing objects are not silently accepted
  using IF NOT EXISTS.
- SQL Server's byte-array Timestamp maps to ROWVERSION. Other computed and
  timestamp columns require provider-specific DDL outside this portable API.
- Portable mappings reject unsupported types and unsafe facets instead of
  guessing. Provider charset, index/composite-key limits, identifier case,
  time semantics, and existing schema configuration must be reviewed.
  SQLite uses TEXT for lossless decimal storage; server-side numeric ordering
  and length/precision enforcement differ. PostgreSQL timestamp with time zone
  requires UTC-compatible values and does not preserve the original offset.
  Date/time, Guid and binary plans do not imply all provider/ORM value-conversion
  combinations have been qualified in a live round trip.
- Legacy DEV file/UI helpers involving OS dialogs, desktop processes, Office,
  Excel-specific formatting or unrestricted DB administration are intentionally
  not copied. The portable alternatives support both UI stacks without changing
  their designer files or adding dependencies.

## Regression coverage

Core tests cover typed conversions, nulls, formula-safe CSV, bounded/non-overwrite
file operations, all five SQL dialects, generated/reflection parity, quoted
identifiers, identity/composite keys, unsupported computed mappings, authorization
revocation, cancellation and DDL failure reconciliation. SQLite performs actual
table creation and Dapper/EF cross-ORM operations. Existing disposable LIVE test
suites also exercise DDL creation, ping, generated identities, managed versions,
nullable columns, decimals and composite keys on the four server providers.
No production databases are used.

# Navigator, QBE and UI utilities

Baseline 0.31.0. The shared Wisej.NET 4.1 and WinForms-NT adapters provide
additive RAD APIs; no changes to the legacy DEV repository, package dependencies
or persistence contracts.

## Configuring a navigator toolbar

The default toolbar, button names and commands remain unchanged. The runtime
generic and multi-ViewModel bars accept an ordered list of built-in action names
or registered custom ids. Omitted buttons are hidden, and the optional status
label can be hidden. Compact mode uses a single scrolling row rather than
wrapping. Captions are explicit strings so applications can localize them.

```csharp
bar.RegisterCustomAction("Inspect", "Inspect", () => ShowDetails());
bar.ConfigureButtons([
    new("Previous", "Previous", Keys.F6),
    new("Next", "Next", Keys.F7),
    new("New", "New", Keys.F2),
    new("Save", "Save", Keys.F10),
    new("Undo", "Undo", Keys.F9),
    new("Inspect", "Inspect", Keys.F8)
], showStatus: true, compact: true);
```

Pass null to restore the default order and remove configured shortcuts.
Duplicate ids or shortcuts and unknown commands are rejected before applying
the layout. F1–F12 and their Shift/Ctrl/Alt combinations are supported. The
application explicitly forwards its owning control's KeyDown (or equivalent
platform keyboard route) to the bar:

```csharp
editor.KeyDown += async (_, e) => await bar.HandleShortcutAsync(e);
```

Wire a given shortcut through only one owning event route. Handled events are
not dispatched twice; unavailable commands and disabled bars do not dispatch
a configured shortcut. No form-wide/browser key interception is installed by
default. A configuration applies to the whole toolbar regardless of active
ViewModel. Standard buttons and shortcuts use the existing navigator dispatch
and permission, pending-editor, busy, cancellation and reconciliation guards.
Custom host actions are synchronous application-owned callbacks with the
same clean-state and editor-flush checks as Find/Print/Close. They do not
implicitly save, undo or change the current record; application code still
owns authorization and lifecycle for custom effects. Exceptions are reported
through LastHostActionError. Omitted buttons are only presentation changes,
not authorization boundaries.

Multi-ViewModel navigators can additionally register one awaited follow-up
per standard action with ConfigureAfterDispatch(action, callback). The
existing global follow-up runs first; both receive the captured registration
and result, and a failure is reported separately without changing the primary
outcome. Commands and activation stay blocked until follow-ups finish.
CancelOperation does not invoke follow-ups. A callback can examine the result
and decide whether to update dependent presentation state.

## Bound grids and repeaters

CommittedRowsBinding and CollectionRowsBinding expose TryResolvePosition
and SelectRowAsync. Pass the original bound row object (for example
grid.Rows[e.RowIndex].DataBoundItem) and the displayed revision, not the
visual row index. Resolution uses reference identity in the owned list;
stale snapshots, replaced rows, wrong/replaced sources, inactive or foreign
ViewModels and disposed bindings are rejected. The helper dispatches via
the multi-ViewModel navigator with its existing editor/permission guards.
This supports sorted visual grids and repeated controls without assuming
their visible order matches the ViewModel. It does not reorder the stored
collection or persist data. PasseroDemo's shared CRUD page demonstrates
bound row selection and a clean-state Clear selection custom button.

GridEditorNavigation.FindNextEditableCell(grid, row, column, backwards)
returns a candidate in visual column order, skipping hidden and read-only
rows/columns/cells and new-row placeholders. Use (-1, -1) to start at an edge.
It neither changes selection nor flushes a cell; the host validates and
moves explicitly. There is no wrap at the end.

## QBE dates, codes and culture

Relative dates are opt-in and typed. Configure the work-date provider once
on the definition (before constructing the editor) or on QBEForm at runtime:

```csharp
var query = QbeQuery<Order>.ForEntity([
    QbeField<Order>.CreateCode(nameof(Order.Code), x => x.Code),
    QbeField<Order>.Create(nameof(Order.OrderDate), x => x.OrderDate)
], fixedQuery: tenantScope);
query.WorkDateProvider = () => DateOnly.FromDateTime(DateTime.Today);
var spec = query.Build([
    new(nameof(Order.OrderDate), FilterOperator.Between, "CM", "T"),
    new(nameof(Order.Code), FilterOperator.Equal, "abc-01")
], culture: CultureInfo.GetCultureInfo("it-IT"));
```

The work date is captured once per build. T/TODAY and W/WORKDATE resolve to
that date, CM to the first of its month, CY to January 1 and CW to the Monday
of its week (including Sunday boundaries). DateOnly receives a DateOnly and
DateTime receives midnight with unspecified kind; equality does not imply
an entire-day timestamp range. DateTimeOffset/TimeOnly have no relative
tokens. Standard literals retain the selected culture (the complete query
builder and portable JSON presets use invariant culture). Both range and IN
values may use tokens; saved rules retain symbolic values for future builds.
The native WinForms-NT builder cannot represent symbolic date expressions;
use the complete shared builder for these rules.

CreateCode is for string columns whose stored codes are uppercase. Grid
shorthand uses exact matching and the parsed parameters are uppercased
invariantly, including explicit patterns and IN values. ExactText is an
independent opt-in for equality in the cell editor without normalization.
No SQL is concatenated, no function is applied to the database column,
and fixed criteria and authorization stay intact. Case-insensitive matching
of arbitrary mixed-case database values remains provider/collation-specific;
legacy raw SQL, automatic SQL reverse parsing and multi-atom cell grammar
are not added. Use the existing nested builder for AND/OR groups.

## Validation

Core tests cover typed dates, Sunday boundaries, date snapshot, exact
uppercase codes, culture, fixed criteria and round-tripped presets.
Shared UI tests cover configurable shortcuts, duplicate keys, action hooks,
dirty/pending guards, row identity/revision, active registration and bounded
editable cell traversal. The full regression gate builds and tests the
supported platforms and ORM/provider matrix and builds the Markdown, PDF
and CHM manual. Native interactive designer certification, platform-wide
keyboard interception and full browser WASM AOT are not claimed.

# DbLookUp controls

Baseline 0.31.0. DEV's DbLookUpTextBox and DbLookUpTextBoxN support exact
value/display matching, dynamic sources, search and clear tools, lookup-on-edit,
mapped controls and completion notifications. NT uses the same typed implementation
in Wisej.NET 4.1 and WinForms-NT, rather than porting DEV's SQL string construction
or reflection-based control assignment.

## Runtime attachment

Drag DbLookUpTextBox or DbLookUpTextBoxN from the toolbox after building the
appropriate platform project. Both are composite editors with native textbox,
search and optional clear button. Standard mode uses the same value/display
member; enhanced mode separates them. The control is not a binary-compatible
subclass of DEV's textbox. Its runtime-only properties are not serialized.
Attach only after constructing your session and ViewModel; the control does not
own their lifetimes.

```csharp
lookup.ValueMember = nameof(Publisher.pub_id);
lookup.DisplayMember = nameof(Publisher.pub_name);
lookup.ShowClearTool = true;
lookup.Attach(session.CreateRepository<Publisher>());
lookup.Value = "P001";
await lookup.RefreshValueAsync();
```

Search text is processed as an exact match against DisplayMember (or
ValueMember when DisplayMember is omitted). Enter resolves input; F4 or the
search tool opens an optional asynchronous host-owned picker, otherwise it
resolves the input. LookUpOnEdit is opt-in. Assigning Value publishes no query:
RefreshValueAsync asynchronously resolves a bound key without editing the
destination. The ReadOnly state prevents user searches and clear operations.
Refresh still observes repository read authorization.

For dynamic sources use the Attach overload taking a typed repository factory.
The source is resolved once per operation and remains borrowed. An optional
QuerySpec provides trusted fixed filters/criteria; the exact equality key is
ANDed with them, the limit is two, and offset/keyset scopes are rejected.
Composite lookup keys can be supplied through additionalKey; a picker defaults
to the mapped primary key and may supply explicit selectedKey filters. Selection
is re-read under the same source and scope; a picker cannot inject a fabricated
display value or select an unauthorized record.

## Mapping and binding

Use a typed QBE callback returning a selected Model, or null when canceled.
Use captureTarget to capture the destination before the await, for example
LookupTarget.ForEdit with ModelDtoMap and explicit source-to-DTO projection.
The mapping checks the expected buffer, optional availability predicate,
member-level permissions and generated-member restrictions. Clear mapping is
opt-in; without it a mapped editor vetoes clear. Save is always explicit.
Do not combine a mapping that replaces the edit buffer with direct writes to the
same destination through another binding.

For a simple foreign-key editor with staged RAD binding, supply a typed adapter:

```csharp
binding.BindValue<string?>(lookup, nameof(Title.pub_id),
    () => lookup.ReadValue<string?>(), v => lookup.Value = v,
    h => lookup.ValueChanged += h, h => lookup.ValueChanged -= h,
    writable => lookup.ReadOnly = !writable);
```

Resolve display text explicitly after loading an externally assigned key.
Unaccepted user input raises a conversion error on ReadValue; it cannot silently
flush a previous key. A missing or ambiguous match does not modify the target.
Explicit clear sets null; required/non-nullable destinations remain subject
to validation. BindValue requires the exact mapped CLR type.

LookUpCompleted provides ExecutionResult and LookupOutcome (empty, missing,
ambiguous or found). LastResult holds current completion metadata, while Model
and ValidLookUp describe the resolved row. Missing/ambiguous/empty are no-op
warnings, not arbitrary success selections. Authorization and conversion
failures retain the ExecutionResult classification. Superseded requests are
canceled, obsolete results are discarded, and the same lookup session serializes
access to avoid overlapping EF queries. A picker should honor its cancellation
token; a host modal that cannot cancel may delay the next request until it closes.
Dispose or detach the control to cancel its work. UI calls belong on the owning
presentation context. No implicit database writes or raw SQL are introduced.

## Verification and migration boundaries

Core tests cover exact and composite lookup, trusted scope, ambiguous and
missing keys, denied reads, stale concurrent requests, canceled requests,
picker revalidation and typed staged target edits. Both UI binding suites
exercise the native composite controls, refresh, pending input, completion,
clear, stale result suppression and permission changes. PasseroDemo database
tests exercise the session on Dapper, EF and Hybrid; the existing sales detail
QBE path revalidates the selected title before mapping. Existing designer
layouts are unchanged. Interactive Visual Studio toolbox/designer validation and
full browser WASM AOT are not certified. DEV-specific untyped DataSource,
raw SQL, reflection assignment APIs and mutable dictionary result contracts
are not copied; use typed repositories, QuerySpec and explicit mappings.

# RAD Binding and Model/DTO Mapping

Baseline 0.31.0. Shared Core and shared UI implementation for Wisej.NET 4.1 and WinForms-NT; Dapper and EF provide field-level authorization hints, and Hybrid uses the routed repository. No dependency, schema, package or deployment change.

## Editor metadata and controls

`ViewModel<T>.Metadata` exposes the exact entity metadata (including generated metadata). `CanEditMember` checks current editor state, operation permission, optional repository member authorization, generated/computed/concurrency fields and key policy. Explicit keys are editable on New; existing-key editing is opt-in. Repository authorization, including row scope and actual write fields, is always independently enforced.

`ModelComponent` is a nonvisual component with a designer BindingSource reference and a runtime `Attach` method. Construction is database-free; the host retains the VM, source and validation lifetime. `RadBinding<T>` binds existing TextBox/CheckBox controls, automatically applies metadata maxlength and read-only state, and stages culture-aware conversion and edits on explicit Flush. String, nullable numeric, date/time, Boolean, enum and Guid text are supported; use `BindValue` for explicitly typed custom editors. Unknown or duplicate mapped members and duplicate control bindings are rejected.

For new controls set Tag to `passero:CustomerId` or call `BindText` / `BindCheck`. For designer-authored Text and Checked bindings already targeting the component's dedicated BindingSource, call `BindDesignerControls`. It retains native display binding and temporarily sets its write-back mode to Never, so conversion and mutation cannot bypass the staged path. Unsupported controls, other binding sources and unrelated tags are not automatically adopted. Do not separately attach a second BindingAdapter or navigator binding to the same BindingSource. Native direct write-back remains supported by the existing unmodified BindingAdapter for applications that do not opt into RAD managed bindings.

```csharp
using var validation = new ValidationAdapter<Customer>(vm);
using var model = new ModelComponent { DataSource = editSource, Name = "Customer" };
var binding = model.Attach(vm, validation);
binding.BindDesignerControls(form); // existing designer Text/Checked bindings
binding.BindControls(form);         // optional separate passero: tags
using var nav = new DataNavigator<Customer>(vm, binding.Flush, binding.WriteControls);
nav.AttachValidation(validation);
binding.EditorPending += (_, _) => nav.MarkEditorPending();
```

Use one registration per control/member. With a multi-VM navigator use AddValidatedViewModel with the same Flush/WriteControls delegates and mark the specific active registration pending. Resolve pending edits before opening other workflows; call the existing navigator Undo to discard pending values, or replace the current editor buffer. The component does not own the ViewModel or save automatically. Dispose the navigator before detaching the component; detach controls from native sources before disposing forms. Call RefreshState after an external policy change. Form designer files are unchanged.

The Publisher/Author sample editors now adopt the native bindings through this component rather than manually writing control privilege state. Existing committed grid isolation and navigator persistence are retained.

## Model / DTO projection

```csharp
var mapping = new ModelDtoMap<Customer, CustomerDto>(
    model => new CustomerDto(model.Name),
    ModelDtoMember<Customer, CustomerDto>.Create(m => m.Name, d => d.Name));
var expected = vm.ModelItem!;
var dto = mapping.ProjectCurrent(vm);
// Edit caller-owned DTO; resolve any other pending editor values first.
ExecutionResult result = mapping.Apply(vm, expected, dto);
if (result.Success && !vm.HasErrors)
    await vm.SaveWithResultAsync();
```

Projection uses a detached Model clone. Reverse mapping is explicitly typed per direct mapped property; arbitrary DTO convention-based copying is not used. Apply checks the captured editor identity, permissions and cancellation, reads all DTO values first, and publishes one staged candidate through EditCurrent with standard validation. Byte arrays are copied. Forbidden generated fields, stale buffers, failed conversions and denied members do not publish partial edits. Validation errors are exposed through the VM; an accepted staging operation is not a committed write. No parallel synchronized DTO ViewModel and no hidden repository roundtrip.

## Validation

Tests cover metadata and explicit key policy, bidirectional projection and byte-array isolation, stale/canceled/denied/failed conversion paths, member permission hints on both ORM engines, and shared UI tests for tag and designer-native bindings, conversion atomicity, New/Save, revocation and detach. Existing sample smoke exercises the adopted bindings. CI results must be verified before merge. Interactive Visual Studio designer opening is not certified. Full browser WASM AOT remains excluded.

# Presentation development with Wisej.NET and WinForms-NT

## Building an actual form

Use the package matching the host: Wisej for Wisej.NET 4.1 and WinFormsNT for WinForms-NT. Both build the shared adapter code with platform-specific controls and namespaces. Do not mix types from the two adapters within one form. The purpose is to preserve the same functional editing and navigation contracts, not cross-assignability of platform controls or guaranteed visual pixel parity.

Create a normal form using the platform's designer and project conventions. Keep the physical Form.cs and Form.Designer.cs pair (and resources, when required) for each platform. The designer-generated partial declares controls, components, layout, and InitializeComponent. The other partial contains the parameterless designer constructor, overloads or explicit initialization for application resources, host-specific messages, asynchronous event handlers and disposal logic. Do not open the database or require a session in the designer constructor. The designer may instantiate forms without a live application context. The PasseroDemo forms deliberately keep separate physical designer files for each platform and share only runtime glue.

A typical CRUD form contains text/numeric/date controls, a read-only grid with committed row snapshots, one input BindingSource and one grid BindingSource, a validation summary and navigator. Layout placement, labels, localization and confirmations belong to your application. For an identity/generated primary key, use a display-only editor. Fields that map to a committed master key should be read-only on the detail page unless the application explicitly supports a safe reassignment.

| Stage | Responsibility |
|---|---|
| Design time | Native controls, labels, layout, components and static bindings supported by host |
| Runtime construction | Session/editor, source adapter, row adapter, validation, navigator registration and commands |
| Initial load | Await typed query, record displayed revision and establish intended active context |
| Input | User-originated events mark pending, validation reads/converts values, changes stage in buffer |
| Command completion | Inspect actual result, update displayed row ID and dependent views outside notifications |
| Close | Resolve dirty/busy state, detach native controls, dispose registrations and owned scope |

A form's layout can be serialized independently of a live repository. In Visual Studio on Windows, use the installed matching designer tooling. Wisej visual projects expose net10.0;net10.0-windows (portable first) in Visual Studio, Windows design-time evaluation or with PasseroWisejDesigner=true; normal runtime builds target net10.0. Select the Windows target for design-time if needed; local launch profiles set both hosting environment variables to Development without changing Production. See [F22.1.12](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F22.1.12-Wisej-Development-Designer.md). The WinForms-NT Designer.cs files in the current demonstration were generated directly to the platform's conventions, not opened visually in Visual Studio. Build and runtime smoke passing are not a guarantee of designer serialization/opening functionality.

## Binding rules and the data ownership boundary

Use separate binding contexts: current edit buffer for input and committed row snapshots for the grid. A single BindingSource for both roles mixes independent currency and can cause AddNew to display an existing row or cause edits to appear committed prematurely. Native binding source lists must be managed by the adapters, not overwritten with a second DataSource by the host. A grid should display VM order; if the user requests sorted data, change the query and reload through the VM rather than simply sorting its positional display list. Selection relies on the pair of row index and revision, not the grid-control currency alone.

## Current edit buffer

Use a dedicated BindingSource for the form fields (never a grid's source).
BindingAdapter binds only the actual detached ModelItem, or an empty list.
Each buffer replacement (load, movement, AddNew, Undo, committed Save)
replaces the currency list; AddNew gets a new instance and no Shadow. List
structure is adapter-owned; use the VM to insert/delete rows. Dispose the
adapter before disposing its source or VM. Sources and VM are not owned by
the adapter. Do not share or independently reconfigure its DataSource.

ItemChanged notifications from notifying entities update VM edit/validation
state when idle. For plain POCOs or deferred control updates, call EndEdit
explicitly before commands; ensure the UI has already validated and pushed
pending control values. On Undo, discard rather than flush. Native conversion/error display and command enablement are covered by the validation and navigator sections below. Configure editors as read-only for SQL projections; the
BindingList AllowEdit flag is a UI hint, not a security boundary.

## Committed rows source

```csharp
using var editor = new BindingAdapter<Customer>(vm, formBindingSource);
using var rows = new CommittedRowsBinding<Customer>(vm, gridBindingSource);
(await vm.LoadWithResultAsync()).ThrowIfFailed();
// Grid is read-only and in ViewModel order (no local sort/filter).
// In an explicit user-selection handler:
editor.EndEdit();
rows.SelectPosition(selectedIndex, displayedRevision);
```

Record Revision with displayed rows. SelectPosition rejects stale revisions;
VM guards dirty navigation. It does not listen to BindingSource currency
changes: grid position is not the VM's position, especially for AddNew (-1).
Host coordinates selection and highlights vm.Position outside lifecycle
callbacks. Grid rows are independent mutable POCO copies intended only for
display; structural mutations are blocked, property mutations cannot change
committed data. Navigate/edit/save through the VM; refresh the grid if a
host modified a display copy.

F20 RowsChanged drives Reset on load/reload, one-row insert/remove/replace
and batched replacements. Unaffected row objects and the list identity survive
incremental updates. All batch replacements are installed before ItemChanged
events. No full snapshot is read for navigation, local edits, Undo or failed
persistence. Missed revisions trigger reset; Refresh is available for explicit
recovery. Do not execute VM operations from list/binding notification callbacks.

## Editable collection grid (F21.3.3)

For deferred multi-row editing, explicitly call BeginCollectionEdit and bind
CollectionRowsBinding<T> to the grid instead of CommittedRowsBinding<T>. The
working grid displays live ModelItems; ModelItemsShadow remains committed.
Use the normal DataNavigator to stage New/Delete, navigate, commit all rows
with Save, or undo all edits with Undo. The host must flush and validate native
cell input before dispatch, prohibit local row sorting/add/remove and use the
working revision for selection. CommittedRowsBinding continues to display only
committed rows and is not a working-position selector in this mode.

See [collection editing guide](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.3.3-Collection-Editing.md) for full wiring
and ownership rules.

## Explicit delegate bindings

Use instead of BindingSource for controls requiring custom read/write:
```csharp
using var fields = new DirectBindingAdapter<Customer>(vm);
fields.Bind(c => c.Name, value => textName.Text = value,
            () => textName.Text, (c, value) => c.Name = value, "");
fields.Bind(c => c.Id, value => labelId.Text = value.ToString());
(await vm.LoadWithResultAsync()).ThrowIfFailed();
fields.ReadControls(); // controls -> buffer, then NotifyEdited
var saved = await vm.SaveWithResultAsync();
// Display the safe summary, including warnings; never retry implicitly.
Console.WriteLine(saved.ResultMessage);
if (saved.RequiresReconciliation || !saved.Success || !saved.IsCommitted) return;
```
WriteControls copies VM -> controls, including configured empty values with
no current row, and runs on ModelItem notifications. ReadControls stages all
control reads before assigning model fields, so a failed read/conversion does
not partially set fields; application-provided setters must be non-throwing
and must not initiate VM operations. It rejects busy/empty/read-only or
reconciliation-required state. Call explicitly for plain POCO edits, and
WriteControls for in-place programmatic model changes. Keep both adapters
and callbacks on the same owning context as the VM. No dispatcher/thread
safety, UI permission enforcement or AOT certification is implied.

## DataNavigator: command and ownership contracts

The single-VM navigator is the standard portable controller connected to either caller-owned designer buttons or a runtime bar. It coordinates normal CRUD commands rather than implementing a second data layer. The multi-context navigator builds on this contract, keeping a single visible toolbar for a master/detail page.

## Designer buttons and ready-to-use toolbar

```csharp
using var navigator = new DataNavigator<Customer>(vm, formBindingSource);
navigator.Connect(btnNew, NavigationAction.New);
navigator.Connect(btnSave, NavigationAction.Save);
navigator.Connect(btnUndo, NavigationAction.Undo);
navigator.Connect(btnCancel, NavigationAction.CancelOperation);
navigator.ActionFinished += (_, result) =>
{
    ExecutionResult execution = result.ExecutionResult;
    // Host UI callback; show only the safe summary.
    if (execution.Failed || execution.Warning) Console.WriteLine(execution.ResultMessage);
    ShowOutcome(execution.Outcome);
};
(await vm.LoadWithResultAsync()).ThrowIfFailed();
```

Connect automatically updates Enabled for navigation boundaries, busy,
dirty, validation errors, read-only SQL, repository permissions and
reconciliation. Connect and Disconnect manage caller-owned buttons. BindState
works with menus/custom controls; dispose the returned subscription.
RefreshState is available after external policy changes. StateChanged,
Position (zero-based, -1 when new/empty), Count, State, IsDirty, HasErrors
and RequiresReconciliation support custom status presentation.

Alternatively add a runtime `DataNavigatorBar<Customer>` to the form Controls
collection, dock it as desired, and access its Navigator. It owns the
navigator and its buttons, not the VM/source. The bar supplies text buttons
for all fixed commands and a current-position/status indicator; use designer
buttons for custom layout/localization. It is not a designer-serialized generic
control.

## Commands and edit pipeline

First/Previous/Next/Last, New, Edit, Save, Delete, Undo, Refresh and Cancel
dispatch the existing ViewModelCommand API; Refresh calls Reload and retains
the active query, including read-only custom SQL. Reconcile calls the explicit
Core recovery API only when required. An ambiguous write is never retried.
CancellationRequested only means cancellation was requested; inspect the
main operation's outcome to determine what actually happened.

Every normal command flushes the writable current editor before testing
Core CanExecute; dirty, invalid, unauthorized or unavailable operations are
not dispatched. Undo does not flush. A custom delegate adapter can be supplied:

```csharp
using var fields = new DirectBindingAdapter<Customer>(vm);
// register typed slots with fields.Bind(...)
using var nav = new DataNavigator<Customer>(vm, fields.ReadControls, fields.WriteControls);
```

For plain POCOs and deferred controls, call MarkEditorPending on user-originated
input (not when programmatically displaying a row), or FlushEditors on
validated changes. Pending input enables Save (to attempt flush) and Undo,
blocks other normal commands until flushed, and persists after conversion
failure. Undo with a clean VM discards editor-only input without inventing a
Core transition. For VM-dirty Undo the normal VM lifecycle replaces the
buffer (F09 adapters update controls). Custom host callbacks must also
synchronize controls when ModelItem changes. Use the validation adapter for control-level conversion display and validation integration. The host must disable
actual editors during busy/read-only state; button capability is not a
security boundary.

```csharp
// Capture the displayed revision from the independent F09 grid source.
var result = await navigator.SelectPositionAsync(index, displayedRevision);
```

SelectPositionAsync rejects stale revisions, checks dirty state after flush,
and invokes VM MoveAt in committed unsorted order. Never bind grid currency
directly to the current editor. Host selection/highlight and repeater integration
remain explicit, not reflected from control trees. Use the multi-ViewModel navigator for master/detail, with explicit transaction orchestration owned by the application; there is no automatic commit or cascade.

## Outcomes and ownership

ExecuteWithResultAsync returns a NavigatorResult containing disposition,
the actual observed Core OperationOutcome and optional exception. Unavailable
does not run a transition. Vetoed, canceled, committed, unknown-commit and
reconciliation outcomes remain distinguishable; a separate EditorDiscarded or
CancellationRequested disposition is not a persistence outcome. Legacy ExecuteAsync
continues to throw errors if no Error subscriber exists. Button dispatch uses
the non-throwing result API. ActionFinished/Error are presentation notifications,
not duplicates of Core request/finish hooks; observer failure is isolated and
recorded in LastObserverError. Do not execute VM operations from notifications.

UI context confinement continues. Disable/dispose registrations before closing
the source and VM. Disposing the navigator detaches subscriptions but does not
cancel/rollback/dispose a borrowed VM; explicitly coordinate pending operations
with the owning session. No runtime reflection or UI dependency enters Core.

## Multiple ViewModels and a single navigator

Use the non-generic navigator when a form contains independent editor contexts
(e.g. master/detail or multiple tabs). The existing `DataNavigator<T>` and
`DataNavigatorBar<T>` APIs remain available.

```csharp
var navigator = new DataNavigator();
var master = navigator.AddViewModel(vmSales, salesSource, "Sales");
var detail = navigator.AddViewModel(vmLines, linesSource, "Lines");
navigator.SetActiveViewModel(vmSales);
navigator.Connect(saveButton, NavigationAction.Save);

// When the active tab changes, honor the return value before changing the UI.
if (navigator.SetActiveViewModel(vmLines))
{
    // Show detail context.
}
await navigator.SelectPositionAsync(detail, rowIndex, vmLines.RowsRevision);
```

Alternatively use `new DataNavigatorBar().Navigator` with its built-in toolbar.
Registration is explicit; nothing is active until selected. Keys use
case-insensitive comparison and default to the caller argument expression
(removing a leading `this.`); pass `name:` for a stable explicit key.
`ViewModels` is read-only, `ActiveViewModel` is the actual `IViewModel`
instance, and `ActiveDataNavigatorViewModel` is its immutable descriptor.
`ActiveViewModelKey` and `ActiveViewModelChanged` expose the selected context.
A dedicated BindingSource or dedicated direct editor callbacks are required for
each registration; the host manages grid bindings separately. Grid selection
must supply the displayed descriptor as well as its committed revision.

The navigator refuses switching away from dirty, pending, busy or
reconciliation-required contexts; it flushes a clean outgoing context to
detect platform edits (a conversion exception is surfaced and the old context
remains active). Resolve via explicit save/undo/reconcile first. Mutating the
registry during dispatch or notification is rejected. No implicit save,
discard, cascading CRUD, automatic tab switching or cross-model transaction.
Commands and state are routed only to the active registration. Dispose detaches
all owned controllers and their bindings without disposing caller-owned VMs or
sources. The controller runs on the owning UI context; it is not thread-safe.

## Validation integration

DataAnnotations and IValidatableObject remain authoritative for model rules; native control conversion is a separate concern. A valid-looking string in an editor is not yet a typed model value. Conversely, a numeric zero displayed as blank by an application formatter is not necessarily a null. Use explicit conversion and empty values appropriate to the model's real nullability. An attached validation adapter merges messages for display, not for redefining the persisted model's constraints.

## Display and typed editor reads

```csharp
using var validation = new ValidationAdapter<Customer>(vm);
validation.BindMember(nameof(Customer.Name), message => errorProvider.SetError(nameBox, message));
validation.BindMember(nameof(Customer.Id), message => errorProvider.SetError(idBox, message));
validation.BindModel(message => modelErrorLabel.Text = message);
validation.BindSummary(message => summaryLabel.Text = message);

using var fields = new DirectBindingAdapter<Customer>(vm);
fields.BindValidated(validation, nameof(Customer.Id), c => c.Id,
    value => idBox.Text = value.ToString(),
    () => int.Parse(idBox.Text), (c, value) => c.Id = value,
    errorMessage: "Enter a whole number.");
fields.Bind(c => c.Name, value => nameBox.Text = value,
    () => nameBox.Text, (c, value) => c.Name = value, "");

using var navigator = new DataNavigator<Customer>(vm, fields.ReadControls, fields.WriteControls);
navigator.AttachValidation(validation);
```

Connect UI pending-input events to MarkEditorPending (user-originated only),
and call FlushEditors at a validation boundary or use Navigator Save/Undo.
BindValidated handles FormatException, OverflowException and InvalidCastException
with a caller-supplied safe message. All direct slot reads precede assignments;
setters must be non-throwing per F09. Do not write to the model from a display
callback. Unexpected application exceptions still propagate.
Core GetErrors(null) is still the all-errors aggregate; the additive
GetModelErrors returns only errors without a CLR member. Model errors and
conversion errors are separate, merged only for presentation. Correcting a
conversion clears that member's conversion error, not its Core validation error.
Display callbacks receive newline-separated distinct messages or an empty string.
Observer errors are isolated and available as LastObserverError.

## BindingSource and multiple contexts

```csharp
using var validation = new ValidationAdapter<Customer>(vm);
using var navigator = new DataNavigator<Customer>(vm, formBindingSource);
navigator.AttachValidation(validation);
// Explicitly connect the native binding's conversion success/failure callbacks:
validation.SetConversionError(nameof(Customer.Id), "Enter a whole number.");
// On successful conversion, clear just that conversion error:
validation.SetConversionError(nameof(Customer.Id), null);
// Flush / NotifyEdited updates DataAnnotations validation.
```

The host must push pending native control values and report conversion failures
before a command can use them (e.g. validation/binding-complete events as supported
by the host). Neither BindingSource.EndEdit nor the adapter implicitly discovers
or forces validation of every native control. Use explicit typed direct bindings
when atomic read staging is required. Native BindingSource assignment semantics
are unchanged. Errors are associated with the current buffer, never a grid row.
An attached adapter guards commands: pending invalid editor values can be retried
by Save but cannot cause persistence, navigation, or a context switch while
conversion fails. Undo discards them, and buffer replacement clears them.
The multi-VM navigator exposes AddValidatedViewModel overloads for dedicated
BindingSource or callback editors; validation and error state remain per context.
UI callbacks must execute on the owning context and must not invoke VM commands
from presentation notifications. Keep visual writable/read-only and authorization
behavior under the existing host and repository policy; UI validation is not a
security boundary.

Dispose navigators before borrowed validation adapters, then sources/VM;
the adapter detaches notifications and clears its registered displays. No resource
ownership or COM dependency is introduced. If a form replaces a control, create a
new adapter for the new form lifetime rather than retaining stale callbacks.

## A practical form interaction checklist

When the user selects New, verify that the native inputs show the newly created default buffer, not the previous selected grid item; no write has occurred yet. Change a field and observe that the grid remains unchanged. Enter invalid input and verify the conversion message and blocked navigation. Undo must clear pending conversion errors and restore the appropriate committed buffer. Save must publish generated values from the actual committed result. Reload must preserve the chosen query. When changing a query or scope, confirm that no dirty data is silently discarded.

For a master/detail form, initially activate master. On user focus or explicit context selector, use SetActiveViewModel and honor its result before enabling the other context. Each registration has its own input/row source and validation state. A dirty or busy context cannot be bypassed by selecting a different grid, tab, or toolbar. Disable actual edit controls when not active or not writable. When a master command changes its committed identity or position, refresh the detail scope through the coordinator using an awaited follow-up. Hide or disable stale detail data until synchronization succeeds. The UI should never load a master-independent query into a scoped detail editor.

Grid selection should capture the active registration and RowsRevision when the rows are presented. A deferred selection event referring to a former revision must not move the new current list. Do not start a refresh from a model notification while the originating command is still running. Use the navigator's configured awaited follow-up or explicit host flow. Handle failure after a known commit as a refresh problem, not a request to repeat Save.

On closure detach native text bindings, grids and selection handlers first; adapter disposal may reset typed lists. Then detach/dispose the navigator and adapters and release the owned session asynchronously. The previous master/detail close regression demonstrated the importance of this ordering on both platforms. Runtime integration tests are valuable for lifecycle errors even where the designer itself is not automated.

## User-facing QBE integration

The standard QBEForm has the results grid and query management area, with the grid and typed nested builder as independent input modes. Use it through the Find command, in selection-only mode for lookups, or as a report criterion editor. Its design follows the previous framework's functional pattern. The source of query truth is Core structured criteria, not the old raw SQL grammar. Label fields using captions while constructing filters with registered CLR names.

In a master/detail page, open the master query with Apply only when the target can be safely loaded and the subsequent scope refreshed. Open scoped detail Find as selection rather than arbitrary Load; when an item is accepted, route through the coordinator/current registration to apply the intended selection. Never use a preview to mutate the current record directly.

A permission change should refresh command affordances, and subsequent repository execution rechecks real authority. A read-only user's button state is part of usable UX but the repository must reject direct attempts independently. For further details see the security chapter.

## Portability boundaries

The same shared control source is compiled twice; UI sizes, fonts, browser responsiveness, file download, native dialogs, device access and printing still need testing on each platform. The graphical runtime smoke covers the known PasseroDemo/Pubs interaction flows; it is not an exhaustive compatibility certification for arbitrary custom forms, designs or controls. Native desktop, server-hosted browser UI and browser WASM are different execution models with separate deployment limitations.

## Unified navigator result

The shared NavigatorResult exposes ExecutionResult and DataNavigator provides ExecuteWithExecutionResultAsync. Preserve the existing disposition for UI-specific distinctions; unavailable, staged, canceled and committed actions are not interchangeable. See [Unified Execution Result](#unified-execution-result).

## F22.1.5 — RAD and dual-platform editor recipes

### U01 — Map a DTO and stage a RAD edit

Use the fixture's models and mappings. The mapping is explicit and edit staging must be revision-aware.

[Original source at 0.31.0, lines 14–34](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/RadBindingTests.cs#L14-L34). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var repo = new Repository();
await using var vm = new ViewModel<Sample>(repo);
(await vm.LoadWithResultAsync()).ThrowIfFailed();
Check(vm.Metadata.Member(nameof(Sample.Name)).MaxLength == 12 &&
    !vm.CanEditMember(nameof(Sample.Id)) && vm.CanEditMember(nameof(Sample.Id), true)
    && !vm.CanEditMember(nameof(Sample.Version)), "metadata and key rules");
var map = new ModelDtoMap<Sample, Dto>(m => new(m.Name, m.Amount, m.Buffer),
    ModelDtoMember<Sample, Dto>.Create(m => m.Name, d => d.Name),
    ModelDtoMember<Sample, Dto>.Create(m => m.Amount, d => d.Amount),
    ModelDtoMember<Sample, Dto>.Create(m => m.Buffer, d => d.Buffer));
var projected = map.ProjectCurrent(vm);
projected.Buffer[0] = 50;
Check(vm.ModelItem!.Buffer[0] == 1, "projection does not alias current byte array");
var original = vm.ModelItem;
var dto = new Dto("Updated", 5, [3]);
var result = map.Apply(vm, original, dto);
dto.Buffer[0] = 99;
Check(result.Success && vm.ModelItem!.Name == "Updated" && vm.ModelItem.Buffer[0] == 3 &&
    vm.ModelItemShadow!.Name == "Before" && repo.Writes == 0, "atomic edit only");
Check(map.Apply(vm, original, dto).Failed, "stale DTO rejected");
vm.Undo();
```

**Expected outcome:** Projection and atomic staged updates are checked against the test assertions.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### U02 — Reject invalid, unauthorized or stale RAD changes

Continue the same fixture; do not convert an exception or veto into an editor reset.

[Original source at 0.31.0, lines 35–47](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/RadBindingTests.cs#L35-L47). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var bad = new ModelDtoMap<Sample, Dto>(m => new(m.Name,m.Amount,m.Buffer),
    ModelDtoMember<Sample, Dto>.Create(m => m.Name, d => d.Name),
    ModelDtoMember<Sample, Dto>.Create(m => m.Amount, _ => throw new FormatException()));
original = vm.ModelItem!;
Check(bad.Apply(vm, original, dto).Failed && ReferenceEquals(original, vm.ModelItem) &&
    vm.ModelItem!.Name == "Before", "failed reverse conversion does not mutate buffer");
repo.DeniedMember = nameof(Sample.Amount);
Check(!vm.CanEditMember(nameof(Sample.Amount)) && map.Apply(vm, original, dto).Failed &&
    vm.ModelItem!.Name == "Before", "field authorization before publication");
repo.DeniedMember = null;
using var cts = new CancellationTokenSource();
cts.Cancel();
Check(map.Apply(vm, original, dto, cancellationToken: cts.Token).IsCanceled, "cancellation");
```

**Expected outcome:** Conversion failures, cancellation and authorization guard paths are covered by the enclosing fixture.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### U03 — Scaffold both platform targets without overwriting

The generator consumes model metadata, an explicit platform and namespace. Write to a temporary directory first; existing files are intentionally protected.

[Original source at 0.31.0, lines 9–53](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/ScaffoldTests.cs#L9-L53). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
internal static void Run()
{
    foreach (var platform in Enum.GetValues<ScaffoldPlatform>())
    {
        var options = new ScaffoldOptions(platform, "Example.Editors");
        var result = FormScaffolder.Generate<ScaffoldExample>(options);
        var generated = FormScaffolder.Generate(options, EntityRuntime<ScaffoldExample>.GetGenerated());
        var reflection = FormScaffolder.Generate(options, EntityMap<ScaffoldExample>.Instance);
        Check(result.Files.SequenceEqual(generated.Files) && result.Files.SequenceEqual(reflection.Files), "Metadata parity");
        Check(result.Files.Count == 5 && result.Warnings.Count == 1, "Scaffold contents and unsupported binary warning");
        var form = result.Files.Single(x => x.Name == "ScaffoldExampleForm.cs").Content;
        var designer = result.Files.Single(x => x.Name.EndsWith(".Designer.cs")).Content;
        Check(form.Contains("public ScaffoldExampleForm() => InitializeComponent();") &&
            form.Contains("InitializeAsync(PasseroSession session") && form.Contains("LoadWithResultAsync(ct: ct)") &&
            form.Contains("MarkEditorPending") && form.Contains("RequiresReconciliation") &&
            form.Contains("BindCheck(field_Active") && form.Contains("BindText(field_NullableFlag"), "Runtime wiring and guards");
        Check(designer.Contains("field_Name.MaxLength = 32;") && designer.Contains("field_Id.ReadOnly = true;") &&
            designer.Contains("field_Version.ReadOnly = true;") && !designer.Contains("field_Binary") &&
            designer.Contains("DataPropertyName = nameof(Entity.@Name)") && !designer.Contains("LoadWithResultAsync") &&
            !designer.Contains("PasseroSession") && !designer.Contains("#if"), "Designer-only static layout and correct model member");
        Check(designer.Contains(platform == ScaffoldPlatform.Wisej ? "using Wisej.Web;" : "using System.Windows.Forms;"), "Platform imports");
        Check(result.Files.Single(x => x.Name.EndsWith(".props")).Content.Contains("DependentUpon=\"ScaffoldExampleForm.cs\""), "Project metadata");
        var root = Path.Combine(Path.GetTempPath(), "passero-scaffold-" + Guid.NewGuid().ToString("N"));
        try
        {
            result.WriteNewFiles(root);
            foreach (var file in result.Files)
                Check(File.ReadAllText(Path.Combine(root, file.Name)) == file.Content, "Written content");
            File.WriteAllText(Path.Combine(root, result.Files[0].Name), "customer customization");
            try { result.WriteNewFiles(root); throw new Exception("Expected existing file rejection"); }
            catch (IOException) { }
            Check(File.ReadAllText(Path.Combine(root, result.Files[0].Name)) == "customer customization", "Never overwrite");
        }
        finally { Directory.Delete(root, true); }
    }
    foreach (var invalid in new[] { "../bad", "X;malicious", "a/b", "CON" })
    {
        try { FormScaffolder.Generate<ScaffoldExample>(new(ScaffoldPlatform.Wisej, "Example", invalid)); throw new Exception("Expected invalid name"); }
        catch (ArgumentException) { }
    }
    // Build/CI compiles the actual generated sources inside the owning UI projects.
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "samples", "Passero.Framework.NT.PasseroDemo.Wisej")))
        directory = directory.Parent;
    if (directory is not null) VerifyDemo(directory.FullName);
```

**Expected outcome:** Five generated files, one unsupported-member warning, metadata parity and no overwrite. The actual generated forms are compiled in their owning UI projects.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### U04 — Generated Store editor lifecycle (WinForms-NT)

Complete generated code-behind, used with the same project's StoreForm.Designer.cs, StoreViewModel and project references. Do not paste it into an unrelated namespace. The caller owns the session.

[Original source at 0.31.0, lines 1–105](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/Generated/StoreForm.cs#L1-L105). Complete source file.

```csharp
// Generated by PasseroFramework-NT. Review and customize; generation never overwrites files.
#nullable enable
using System;
using Passero.Framework.NT;
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
using Entity = global::@Passero.@Framework.@NT.@PasseroDemo.@Store;

namespace @Passero.@Framework.@NT.@PasseroDemo.@WinFormsNTHost.@Generated;

using System.Threading;
using System.Threading.Tasks;

public partial class StoreForm : Form
{
    private ValidationAdapter<Entity>? _validation;
    private RadBinding<Entity>? _binding;
    private CommittedRowsBinding<Entity>? _rows;
    private DataNavigatorViewModel? _entry;
    private bool _initializing, _attached, _released;

    public StoreForm() => InitializeComponent();

    // The caller owns the session (one per edit scope) and disposes it asynchronously
    // after the form closes. No connection or ViewModel is created by the designer.
    public async Task<ExecutionResult> InitializeAsync(PasseroSession session, CancellationToken ct = default)
    {
        if (_attached || _released) throw new InvalidOperationException("Create a fresh form for each editor.");
        ArgumentNullException.ThrowIfNull(session);
        ct.ThrowIfCancellationRequested();
        _attached = _initializing = true;
        try
        {
            var vm = StoreViewModel.Create(session);
            _validation = new ValidationAdapter<Entity>(vm);
            _validation.BindSummary(message => validation.Text = message);
            _binding = modelComponent.Attach(vm, _validation);
            _binding.BindText(field_stor_id, nameof(Entity.@stor_id));
            _binding.BindText(field_stor_name, nameof(Entity.@stor_name));
            _binding.BindText(field_stor_address, nameof(Entity.@stor_address));
            _binding.BindText(field_city, nameof(Entity.@city));
            _binding.BindText(field_state, nameof(Entity.@state));
            _binding.BindText(field_zip, nameof(Entity.@zip));
            _entry = navigatorBar.Navigator.AddValidatedViewModel(vm, _binding.Flush, _binding.WriteControls, _validation, "Store", "editor");
            _binding.EditorPending += (_, _) => navigatorBar.Navigator.MarkEditorPending(_entry!);
            if (!navigatorBar.Navigator.SetActiveViewModel(vm))
                throw new InvalidOperationException("Could not activate the editor.");
            _rows = new CommittedRowsBinding<Entity>(vm, rowsSource);
            grid.DataSource = rowsSource;
            var result = await vm.LoadWithResultAsync(ct: ct);
            _binding.RefreshState();
            status.Text = result.Success ? "Ready Store" : result.ResultMessage;
            navigatorBar.Enabled = grid.Enabled = result.Success;
            return result;
        }
        catch
        {
            ReleaseEditor();
            throw;
        }
        finally { _initializing = false; }
    }

    private async void SelectRow(object? sender, DataGridViewCellEventArgs e)
    {
        if (_initializing || _released || _rows is null || _entry is null || e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count)
            return;
        try
        {
            await _rows.SelectRowAsync(navigatorBar.Navigator, _entry, grid.Rows[e.RowIndex].DataBoundItem, _rows.Revision);
        }
        catch (Exception) { status.Text = "Selection failed."; }
    }

    private void ClosingEditor(object? sender, FormClosingEventArgs e)
    {
        if (_released) return;
        var nav = navigatorBar.Navigator;
        if (_initializing || nav.IsBusy || nav.IsDirty || nav.HasPendingEditor || nav.RequiresReconciliation)
        {
            e.Cancel = true;
            status.Text = "Complete the operation or save/undo before closing.";
        }
    }

    private void CloseEditor(object? sender, EventArgs e) => Close();

    private void ReleaseEditor()
    {
        if (_released) return;
        _released = true;
        navigatorBar?.Dispose();
        _rows?.Dispose();
        modelComponent?.Dispose();
        _validation?.Dispose();
        editSource?.Dispose();
        rowsSource?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseEditor();
        base.Dispose(disposing);
    }
}
```

**Expected outcome:** Initialize attaches validation, binding and committed rows, activates the navigator, and loads; closing is blocked while dirty/busy/pending/reconciling.

**Run:** `dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT -- --smoke`; interactive mode without `--smoke`.

### U05 — Corresponding Wisej generated editor

Complete Wisej code-behind with its sibling designer and host. Compare with U04: the platform imports and host differ while the binding lifecycle is retained.

[Original source at 0.31.0, lines 1–105](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.PasseroDemo.Wisej/Generated/StoreForm.cs#L1-L105). Complete source file.

```csharp
// Generated by PasseroFramework-NT. Review and customize; generation never overwrites files.
#nullable enable
using System;
using Passero.Framework.NT;
using Wisej.Web;
using Passero.Framework.NT.Wisej;
using Entity = global::@Passero.@Framework.@NT.@PasseroDemo.@Store;

namespace @Passero.@Framework.@NT.@PasseroDemo.@WisejHost.@Generated;

using System.Threading;
using System.Threading.Tasks;

public partial class StoreForm : Form
{
    private ValidationAdapter<Entity>? _validation;
    private RadBinding<Entity>? _binding;
    private CommittedRowsBinding<Entity>? _rows;
    private DataNavigatorViewModel? _entry;
    private bool _initializing, _attached, _released;

    public StoreForm() => InitializeComponent();

    // The caller owns the session (one per edit scope) and disposes it asynchronously
    // after the form closes. No connection or ViewModel is created by the designer.
    public async Task<ExecutionResult> InitializeAsync(PasseroSession session, CancellationToken ct = default)
    {
        if (_attached || _released) throw new InvalidOperationException("Create a fresh form for each editor.");
        ArgumentNullException.ThrowIfNull(session);
        ct.ThrowIfCancellationRequested();
        _attached = _initializing = true;
        try
        {
            var vm = StoreViewModel.Create(session);
            _validation = new ValidationAdapter<Entity>(vm);
            _validation.BindSummary(message => validation.Text = message);
            _binding = modelComponent.Attach(vm, _validation);
            _binding.BindText(field_stor_id, nameof(Entity.@stor_id));
            _binding.BindText(field_stor_name, nameof(Entity.@stor_name));
            _binding.BindText(field_stor_address, nameof(Entity.@stor_address));
            _binding.BindText(field_city, nameof(Entity.@city));
            _binding.BindText(field_state, nameof(Entity.@state));
            _binding.BindText(field_zip, nameof(Entity.@zip));
            _entry = navigatorBar.Navigator.AddValidatedViewModel(vm, _binding.Flush, _binding.WriteControls, _validation, "Store", "editor");
            _binding.EditorPending += (_, _) => navigatorBar.Navigator.MarkEditorPending(_entry!);
            if (!navigatorBar.Navigator.SetActiveViewModel(vm))
                throw new InvalidOperationException("Could not activate the editor.");
            _rows = new CommittedRowsBinding<Entity>(vm, rowsSource);
            grid.DataSource = rowsSource;
            var result = await vm.LoadWithResultAsync(ct: ct);
            _binding.RefreshState();
            status.Text = result.Success ? "Ready Store" : result.ResultMessage;
            navigatorBar.Enabled = grid.Enabled = result.Success;
            return result;
        }
        catch
        {
            ReleaseEditor();
            throw;
        }
        finally { _initializing = false; }
    }

    private async void SelectRow(object? sender, DataGridViewCellEventArgs e)
    {
        if (_initializing || _released || _rows is null || _entry is null || e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count)
            return;
        try
        {
            await _rows.SelectRowAsync(navigatorBar.Navigator, _entry, grid.Rows[e.RowIndex].DataBoundItem, _rows.Revision);
        }
        catch (Exception) { status.Text = "Selection failed."; }
    }

    private void ClosingEditor(object? sender, FormClosingEventArgs e)
    {
        if (_released) return;
        var nav = navigatorBar.Navigator;
        if (_initializing || nav.IsBusy || nav.IsDirty || nav.HasPendingEditor || nav.RequiresReconciliation)
        {
            e.Cancel = true;
            status.Text = "Complete the operation or save/undo before closing.";
        }
    }

    private void CloseEditor(object? sender, EventArgs e) => Close();

    private void ReleaseEditor()
    {
        if (_released) return;
        _released = true;
        navigatorBar?.Dispose();
        _rows?.Dispose();
        modelComponent?.Dispose();
        _validation?.Dispose();
        editSource?.Dispose();
        rowsSource?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseEditor();
        base.Dispose(disposing);
    }
}
```

**Expected outcome:** The form initializes the same Store editor and protects the same state transitions.

**Run:** `dotnet run --project samples/Passero.Framework.NT.PasseroDemo.Wisej`; use the browser URL emitted by its host.

### Specialized control integration checklist

For DbLookUp controls use the lookup session and explicit key mapping; for TextBoxFramed use the existing platform-specific control and designer property surface. For specialized residual RAD controls, consult the linked phase docs and do not infer unsupported properties from DEV names. Create controls in the designer partial, assign static layout and events there, and attach data-dependent runtime logic only after the actual session is available. Use a unique edit scope per form, unsubscribe/dispose on close, and smoke-test both platforms. Opening a native designer and inspecting real layout remain manual acceptance tasks.

### U06 — Foreign-key lookup and staged binding

Based on the [shared lookup control](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Shared.UI/DbLookUpTextBox.cs) and [F21.4.3 contract](#dblookup-controls). In a Title edit form, after the session and RAD binding exist, configure a Publisher lookup and bind the key, not the display text:

```csharp
lookup.ValueMember = nameof(Publisher.pub_id);
lookup.DisplayMember = nameof(Publisher.pub_name);
lookup.ShowClearTool = true;
lookup.Attach(session.CreateRepository<Publisher>());
binding.BindValue<string?>(lookup, nameof(Title.pub_id),
    () => lookup.ReadValue<string?>(), v => lookup.Value = v,
    h => lookup.ValueChanged += h, h => lookup.ValueChanged -= h,
    writable => lookup.ReadOnly = !writable);
await lookup.RefreshValueAsync();
```

This contextual recipe assumes the project's mapped model types and existing session, control and binding. Exact matching, optional picker, typed mapped destination, cancellation and authorization are handled by the lookup contract. Test a valid key, absent key, cancelled picker, revoked permission and a stale destination; only explicit Save persists the edit.

### U07 — TextBoxFramed as a native bound editor

Use `Passero.Framework.NT.WinFormsNT.TextBoxFramed` or `Passero.Framework.NT.Wisej.TextBoxFramed`. Both retain the native Text property and binding surface. From the [desktop implementation](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs) and [usage contract](#textboxframed):

```csharp
var code = new TextBoxFramed
{
    MaxLength = 16,
    VerticalLineStep = 4,
    VerticalLineHeight = 35,
    PenColor = Color.SteelBlue
};
code.DataBindings.Add("Text", source, "Code", true, DataSourceUpdateMode.OnPropertyChanged);
```

In this contextual recipe the native BindingSource has a writable Code member. Set AutoFitWidth to false where the layout owns the width; call RefreshFrameLayout after changes that affect framing. Verify text entry, undo and the source value as well as visual alignment. Multiline and proportional-font behavior are not a guarantee of character alignment. Never open devices or load data in the designer constructor.

### U08 — Security-aware field presentation

In a real editor with an existing trusted field policy, validation adapter and component, attach the policy before binding:

```csharp
var binding = component.Attach(viewModel, validation, fieldPolicy);
binding.BindText(nameTextBox, nameof(Customer.Name));
binding.RefreshState();
```

The [shared RAD binding](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Shared.UI/RadBinding.cs) intersects policy with metadata and repository permissions. Refresh after permission changes; hidden fields are cleared, revoked pending edits must not be flushed. See [F21.4.7](#reporting-ui-security-and-responsive-controls).

# QBEReport, report catalogs and output

## Report architecture and application responsibilities

A report is a read operation selected by a user, not a second editing path. A report definition describes a name/caption, trusted template or renderer identifier, primary named dataset, optional additional datasets, sorts, parameters and a renderer. The QBE criterion definition determines allowed fields and typed input operators; the report session queries the authorized repository. Renderers receive typed read snapshots and the desired format; presenters translate results to an appropriate viewer or download/file action. Each of these responsibilities can be tested independently.

```text
Report catalog -> selected report -> QBE query definition
                                          |
                           primary repository read
                         + additional named datasets
                                          |
                                 report renderer
                                          |
                       PDF / HTML / supported formats
                                          |
                               platform presenter
```

The catalog can register distinct report types and criteria. Use a fresh session for each independent interactive report when simultaneous openings are allowed. The primary dataset is filtered/sorted; secondary datasets execute their own trusted queries. They are read sequentially, not one transactional snapshot. If the business requires a consistent point-in-time reporting snapshot, implement and validate an explicit reporting strategy in the application and database rather than assuming ordinary sequential reads provide it.

The report view does not automatically save dirty UI data. Report scope can intentionally be derived from the loaded editor query, as in PasseroDemo, but is still subject to the same trusted repository authorization. When using screen-specific fixed criteria, do not treat them as a substitute for policy. Query presets and sorting should be reproducible; keep template data source names aligned with actual primary/additional names. Do not execute user-supplied untrusted RDL/FRX templates or allow users externally to choose an arbitrary file path.

## Choosing a renderer and presenter

Use the default portable HTML table renderer in PasseroDemo for an engine-independent example. It HTML-encodes values and supports HTML preview/export. For an RDLC/RDL report, integrate the separately maintained ReportViewerCore-NT based on the pinned version and build options in the reporting workflows. Wisej can present web HTML or PDF; WinForms-NT uses the native report viewer for the optional RDL path rather than an unrelated PDF converter. Do not assume every engine exports every format; consult the renderer's advertised formats. Keep the presenter concerned with delivering an output and interactions, not requerying an untrusted dataset.

## Detailed report construction

Both UI adapters compile the same QBEReport and QBEReportManager source.
QBEReport extends the F11 form rather than reimplementing its typed grid,
nested QueryBuilder, validation, parameterization, and custom SELECT composition.
There is no target ViewModel, write path, implicit save, or direct SQL creation.
A report is selected by name; each registration can use a different model type.

```csharp
var definition = QbeQuery<Customer>.ForEntity(
    fields: [QbeField<Customer>.Create(nameof(Customer.Id), c => c.Id),
             QbeField<Customer>.Create(nameof(Customer.Name), c => c.Name)]);
var primary = new QbeSession<Customer>(definition, customerRepository);
var report = new QbeReport<Customer>("Customers", "Customer listing",
    "Customers.rdl", "Customers", primary, renderer);
using var form = new QBEReport<Customer>(report, presenter);
form.SetSorts([new(nameof(Customer.Name)), new(nameof(Customer.Id))]);
form.SetFilter(nameof(Customer.Name), FilterOperator.StartsWith, "A");
form.ShowDialog();
```

`renderer` implements `IQbeReportRenderer`: it advertises available formats
and receives the template identifier, requested format and named typed row
snapshots. `presenter` implements `IQbeReportPresenter`: it handles PDF
preview/printing and export delivery for the host (browser or desktop). On Wisej.NET use the included WisejReportPresenter for PDF or HTML preview and browser download. For SSRS WinForms-NT use the native ReportViewer presenter below. For non-SSRS FRX, the existing generic browser presenter supports HTML, and desktop file export.
## NT-only report engines and native presentation

Both RDL adapters use a single pinned checkout of [ReportViewerCore-NT](https://github.com/gdelgiovine/ReportViewerCore-NT)
(see the exact current checkout pin in the report CI workflow). No ReportViewerCore.NETCore
non-NT package, Aspose, separate PDFium viewer or FastReport PdfSimple package.

- Wisej: reference `Passero.Framework.NT.Reports.Wisej`, construct
  `Passero.Framework.NT.Reports.SsrsReportRenderer` and `WisejReportPresenter`.
  PDF uses Wisej PdfViewer; HTML uses Wisej HtmlPanel as in FRReports.
  Linux defaults to web HTML5 preview; PDF is explicitly selectable and uses
  native SSRS generation only. Windows defaults to PDF.
- WinForms-NT: reference `Passero.Framework.NT.Reports.WinFormsNT`, construct
  its `SsrsReportRenderer` and `SsrsReportPresenter`. Native ReportViewer
  consumes the loaded dataset directly and owns report navigation/printing.
  No PDF intermediary or separate PDF viewer.
- Optional FRX adapter `Passero.Framework.NT.Reports` has HTML/MHTML and
  data exports, not PDF. An interactive FastReport Kestrel viewer is not included.
  Trusted templates only. The HTML preview does not run a PDF converter.
- Clone upstream next to the framework or specify
  `-p:ReportViewerCoreRoot=/path/to/ReportViewerCore-NT -p:TargetFrameworks=net10.0 -p:GeneratePackageOnBuild=false`.
  External report source projects are excluded from the normal solution/package
  build. No copied upstream code or redistributed binaries.

Supply optional secondary datasets via `QbeReportDataSet.Create` using their
own F11 sessions and trusted queries; each can use a different row type/ORM.
For a custom SELECT, configure the primary session as in F11 with a projection
definition and trusted SqlQuerySpec, including its parameters and unique sort.
Use only trusted QuerySpecs from the associated definition; the report
repository's authorization policy remains authoritative.

The report form defaults to 500 primary rows (F11 range 1–1000), supports
multiple ordered sort fields, and exposes grid Save/Load events using the
portable F11 JSON rule format. Grid values are culture-specific; QueryBuilder
values are invariant. The default report can be opened via QBEReportManager.
Optional immutable report parameters are passed to SSRS and scalar values to FastReport. ReportRenderRequest can veto before rendering; ReportAfterRender reports
success/failure. Cancellation is forwarded through data fetching, rendering
and presentation; the host must cooperate. Reports are read sequentially and
are not a transactional snapshot across datasets. No renderer or presenter
is owned by the framework. The catalog creates a distinct form per opening;
the host should supply fresh sessions if simultaneous reports are allowed.

## Compatibility boundaries

The shared report orchestration and editors are platform-neutral, and the same
repository tests run against both ORMs. SSRS and FastReport actual engine adapters are supplied as optional separate
projects, not dependencies of the Core or shared UI. The WFNT reference uses
a Kestrel/HtmlPanel FastReport web viewer and PDF fallback; that integration,
legacy free-text/date-token grammar and row-tag JSON import
are not ported yet. Presenter injection remains available for these paths.
Rendering is synchronous inside the engines, so cancellation is cooperative
at boundaries. Engine packages, drawing/font availability and UI runtime
must be tested on each intended target; no AOT or WASM renderer certification.
This is not binary compatibility with
the old ReportManager. The F11 typed operators replace legacy text grammar.
Report templates and per-platform viewers require separate runtime validation.
The transport tests exercise datasets and lifecycle with test bytes, not
PDF/Office fidelity. Current PasseroDemo/Pubs runtime smokes cover documented scenarios; visual designer and general template/print fidelity remain unverified.

## Non-Windows report rendering and verification

The optional source pin includes managed RichText layout shared by both RDL implementations and native WinForms viewer. Enable the documented ReportViewerCore.NT.ManagedTextLayout AppContext switch before report creation off Windows, as the real demo hosts do. The managed path uses NT drawing/text layout and vector PDF generation, not an unrelated third-party PDF fallback. Earlier usp10.dll diagnostic failures were associated with older source pins; the supported managed subset passed on the updated upstream and current report integration tests.

Test horizontal Latin text and required font availability, accented data, page layout, totals and multiple pages with actual templates. The managed backend has documented boundaries for complex scripts, RTL, vertical text, search/navigation and full layout parity. Do not infer arbitrary font/print fidelity from a PDF signature or the fact that CSV/XLSX/HTML5 outputs passed. The supported runtime subset and expected output are exercised by the existing Pubs and PasseroDemo report integration tests. Physical printer output and general designer/template equivalence are not certified. Native AOT/WASM renderer support is not established by the ordinary Core deployment audit.

## A practical reporting workflow

Register a report under a stable name; configure its field list, primary dataset and default sorts. Open the dialog from the standard toolbar's host Print/Report action; specify default criteria and row limits consistent with business use. Preview the authorized rows, then explicitly render and present the chosen format. If the renderer rejects a format or data reading fails, show the error and keep the query definition rather than producing a misleading empty document. A ReportRenderRequest veto must stop rendering; ReportAfterRender represents actual result. Cancellation is cooperative at supported boundaries, especially inside synchronous native engines.

For a custom renderer implement IQbeReportRenderer with documented format advertisement and the typed dataset request. Do not change row contents or call arbitrary SQL from the renderer. Report output is a separate resource; host decides file names, storage, user consent, download and retention. Keep application-specific data handling restrictions in the composition/presenter layer. Test for special-character escaping and safe file handling, absence of disallowed fields, appropriate counts and template-specific visual fidelity.

## F22.1.7 — Reporting recipes

### R01 — Independent report scope and query

Use the report fixture's query definition and existing repository. The report is a separate operation rather than a write to the active editor.

[Original source at 0.31.0, lines 54–76](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/QbeReportTests.cs#L54-L76). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var definition = QbeQuery<Customer>.ForEntity(fixedQuery: new QuerySpec
{
    Criteria = Criterion.Between(nameof(Customer.Id), 911, 915)
});
var primary = new QbeSession<Customer>(definition, repository);
var secondary = new QbeSession<Customer>(definition, repository);
var secondaryQuery = definition.Build([new(nameof(Customer.Id), FilterOperator.Equal, "915")]);
var renderer = new Renderer();
var report = new QbeReport<Customer>("Sales", "Test report", "test.rdl", "Main", primary, renderer,
    [QbeReportDataSet.Create("Other", secondary, secondaryQuery)]);
using var cts = new CancellationTokenSource();
int before = 0, after = 0;
bool veto = false;
report.ReportRenderRequest += (_, e) => { before++; e.Cancel = veto; };
report.ReportAfterRender += (_, e) => { after++; Check(e.Success == (e.Error is null), "after event"); };
var query = definition.Build([new(nameof(Customer.Id), FilterOperator.Between, "911", "914")],
    sorts: [new(nameof(Customer.Name)), new(nameof(Customer.Id), true)]);
var result = await report.RenderAsync(query, QbeReportFormat.Pdf);
Check(result.Bytes.Length == 3 && result.Request.Template == "test.rdl" &&
    ((IReadOnlyList<Customer>)result.Request.DataSets["Main"].Rows).Select(c => c.Id)
        .SequenceEqual(new[] { 912, 911, 913, 914 }) &&
    ((IReadOnlyList<Customer>)result.Request.DataSets["Other"].Rows).Single().Id == 915,
    "primary filter, multi-column sort, independent secondary");
```

**Expected outcome:** The fixture checks the report query and independent data scope.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### R02 — Render lifecycle, veto and cancellation

This is a lifecycle unit fixture with a test renderer and presenter; its dummy byte payload is not a real PDF. For actual PDF output use the Pubs demo, platform reporting adapter and renderer in the repository.

[Original source at 0.31.0, lines 77–99](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/QbeReportTests.cs#L77-L99). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var export = await report.RenderAsync(query, QbeReportFormat.Excel);
Check(export.Request.Format == QbeReportFormat.Excel && before == 2 && after == 2, "export and lifecycle");
veto = true;
await Expect<OperationCanceledException>(() => report.RenderAsync(query, QbeReportFormat.Pdf));
Check(renderer.Calls == 2 && !report.IsBusy, "veto prevents render and releases state");
veto = false;
renderer.Fail = true;
await Expect<InvalidOperationException>(() => report.RenderAsync(query, QbeReportFormat.Pdf));
Check(!report.IsBusy, "render failure releases state");
cts.Cancel();
await Expect<OperationCanceledException>(() => report.RenderAsync(query, QbeReportFormat.Pdf, cts.Token));
Check(!report.IsBusy && before == 4 && after == 5, "cancellation and event counts");
renderer.Fail = false;
int nativeCalls = 0;
var native = await report.PresentNativeAsync(query, QbeReportFormat.Pdf, (request, token) =>
{
    token.ThrowIfCancellationRequested();
    nativeCalls++;
    Check(request.DataSets["Main"].Count == 4 && request.DataSets["Other"].Count == 1, "native snapshot");
    return Task.CompletedTask;
});
Check(native.Name == "Sales" && nativeCalls == 1 && renderer.Calls == 3 && before == 5 && after == 6,
    "native viewer does not render an intermediate PDF");
```

**Expected outcome:** The fixture exercises cancellation, veto and report presentation with its synthetic renderer.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### From report definition to production PDF

1. Restrict the query to the authorized rows and projection before rendering.
2. Select a real report definition and supported renderer for the host, with parameters validated at the application boundary.
3. Preview independently from a dirty editor. Handle cancellation and renderer failure without changing the editor.
4. Present on the target UI platform; keep the renderer and viewer as separate concerns.
5. Check a multi-page Pubs dataset against expected rows, page count, fonts and layout on the target OS; the mock lifecycle fixture does not establish visual fidelity. See the [reporting phase](#reporting-ui-security-and-responsive-controls) and [final validation](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.9-Final-Validation.md).

# PasseroDemo application manual

## Why this application exists

PasseroDemo is a real reference application for the common business-development patterns rather than an isolated binding toy. It supplies the shared application models and operations, fixture composition and two platform-native presentations. It is intended as a learning and regression environment, not production authentication, licensing, schema migration or data administration software. It uses disposable synthetic data. The earlier Pubs hosts remain separate regressions.

| Project area | Responsibility |
|---|---|
| Passero.Framework.NT.PasseroDemo | Portable models, edit composition, master/detail relationships, lookup and application services |
| Passero.Framework.NT.PasseroDemo.Fixtures | Fresh fixture/schema, scoped roles and factory configuration |
| Passero.Framework.NT.PasseroDemo.Wisej | Wisej.NET runtime entry point and physical native form/designer files |
| Passero.Framework.NT.PasseroDemo.WinFormsNT | WinForms-NT runtime entry point, physical form/designer files and headless smoke |
| Shared.PasseroDemo.UI | Platform-shared runtime editor glue; not shared physical form designers |

The [quickstart](#quickstart-and-examples) contains exact commands to launch the default, EF, Hybrid and reader modes, and the optional report engine build. The fixture automatically creates a fresh local SQLite database. Run these samples independently of your development or production databases.

## The domain and schema

Twelve mapped editable tables demonstrate identity, composite keys, fields with aliases, nullable values, dates, numeric precision, binary data and relationships. The model names describe publisher, author, title, title-author link, royalty schedule, store, sales header/detail, publisher information, discounts, jobs and employee. The sales example uses salesmaster and salesdetails rather than the old sales table without a reliable primary key. The title ID size is normalized consistently across FK columns and jobs.job_id uses Int32 to fit supported generated identities. The schema deliberately omits an old unmapped Store.mcode property. These are explicit demo design choices, not migrations of an existing legacy database.

| Entity/table | Typical role |
|---|---|
| publishers | Standalone CRUD and publisher lookup |
| authors | Standalone CRUD and author lookup |
| titles | Master of title-author and royalty screens; optional RDL listing |
| titleauthor | Composite-key link to title and author |
| roysched | Royalty schedule scoped to title |
| stores | Store lookup for sales |
| salesmaster | Sales header and generated identity |
| salesdetails | Lines scoped to persisted header, title/price lookup |
| pub_info | Publisher-related data including binary logo |
| discounts | Additional fixture entity |
| jobs | Job identity and level boundaries |
| employee | Additional relational model including job information |

Schema scripts in the fixtures' Schema directory are fresh-database scripts for SQLite, SQL Server, PostgreSQL, MySQL and Oracle. Run only on an isolated fresh schema/database; they are not migration or DROP logic for existing Pubs or customer data. All four LIVE databases execute the actual scripts and run the portable application tests, including the MySQL unsigned byte columns and PostgreSQL UTC date handling. Interactive runtime UI hosts default to disposable SQLite; LIVE non-SQLite graphical interaction is not claimed.

## Walkthrough A: publisher and author CRUD

Open Publishers or Authors. Inspect the committed list and the detail form. Navigate to a row with First/Last or select it through the grid. The current row's key and values appear in the independently bound edit form. Select New and verify the input values reset to default, not the values of the last row. Enter an allowed valid unique record. Save and observe that the grid changes only after commit; the persisted record is represented by committed values. Use Undo while editing to restore the previous snapshot, and with an uncommitted New to discard it.

Reopen Find and construct typed criteria. Search previews matching rows. Apply narrows the editor only when its pending state allows it. Refresh reloads current criteria; to remove them explicitly choose a new unfiltered query. Delete a disposable test row only after resolving dirty input and following the application confirmation flow. When role is reader, query and navigation remain subject to policy; persistence commands must not succeed. The role demonstration also tests direct persistence rejection, rather than only disabling buttons.

In code, observe the native per-platform designer and application runtime initialization separately: button/control fields and layout are not constructed by the database layer. The portable editor composition remains the same with a different factory. This is the recommended structure for a new independent entity form.

## Walkthrough B: TitleAuthors and Royalty

Both master/detail forms use Title as master; TitleAuthors links author rows and Royalty displays royalty schedules. Open either form. The master is initially active, and the details are filtered by the persisted title key. Changing master selection changes detail scope; if loading is incomplete, the detail is not presented as synchronized. Enter a detail row through the detail pane and select New: the persisted master key is inherited and locked. Use the author QBE selection where applicable; acceptance supplies the permitted typed key, cancel changes nothing. Save the detail through the one shared toolbar. Test Undo and navigation while a detail is dirty. A dirty detail prevents silently moving master or switching active editor.

The coordinator owns relationship scope; a detail query cannot simply reset the entire repository. Detail Find uses scoped selection, not direct Load. When returning from a master Find, refresh details before resuming the linked editor. Each form contains independent native input and committed grid sources for both models, but only one multi-context navigator. This pattern avoids duplicate toolbars and conflicting command ownership.

## Walkthrough C: sales and atomic duplication

Open Sales. The sales header has a generated identifier; lines are related to the complete persisted header key. Create a header and Save before ordinary detail New. A generated ID is not a user-editable value. Select the detail and create a new line. Its header FK is inherited. Search for a title using QBE, select a row and inspect the staged title and price mapping. Because price capture represents the New sale line, the example does not automatically reprice existing historical sales. Cancel lookup or Undo to verify no unintended values were persisted.

Change a line, then attempt to change the master without resolving edits. The normal navigation guards prevent that. Save or Undo explicitly, then navigate and observe synchronized details. Verify conversion validation for numeric/date text and the calculated status messages. Delete a disposable line; deleting a header with children requires application/database rules and explicit ordering, not hidden automatic cascade.

The separate atomic copy action duplicates the selected committed header and one committed line using a single local Unit of Work with dependent generated-key propagation. It is deliberately distinct from normal Save and does not copy an external store-order reference or all rows. It first requires coherent clean inputs, then queues the new header and dependent line, commits once, and reloads the affected contexts after commit. If an operation fails or authorization is denied, the entire unit rolls back. No retry is inferred for an ambiguous commit. Inspect the portable application source and tests to see this behavior without any graphical controls.

## Walkthrough D: Find, lookups and reports

Open a master or standalone Find dialog with a filter. Use both the criteria grid and nested query builder; run Search and inspect the preview before Apply. Use a single selection in a publisher/author/store lookup and confirm that accepting the selected row changes only the authorized editor buffer. Cancel leaves it untouched. The test-specific exact lookup path is also retained for regression. Print/report uses QBEReport with the current query scope; preview/export are read-only and do not save dirty edits. Standard reports use the portable encoded HTML table renderer; optional Titles reporting uses the existing RDL engine and platform presenters.

## Walkthrough E: change ORM without changing the form

Launch the same application with the EF option and repeat the previous workflows, then with Hybrid. The hybrid fixture routes selected models such as Author, Title and Salesdetail through EF, and other models through Dapper. The exposed ViewModel, editor, navigation, validation, query and report contracts remain the same. In the atomic Sales action, a generated header key produced through one route can feed a dependent line through the other route in one transaction. See the [Hybrid ORM guide](#hybrid-orm) for precise routing/transaction composition and five DBMS verification.

This is why the composition root owns the factory choice: a form need not branch on ORM when calling AddNew, Save, Find or a typed lookup. Hybrid is not an implicit runtime fallback from an unsuccessful write; a model route is fixed when configuring the factory. Testing both engines and Hybrid catches provider-specific errors that a SQLite-only demo can hide.

## How to use the demonstration as a development template

- Choose a single entity with a stable key and full annotations, and implement/test its repository/model contract first.
- Add a native designer form for the chosen host, keeping the runtime session/editor code separate and using two binding sources.
- Introduce the standard navigator and validation adapter, then test blank New, Undo, dirty navigation and close.
- Add exact lookup and typed QBE as independent read/selection workflows.
- For a related model, introduce a coordinator and a single non-generic navigator with explicit activation and follow-up refresh.
- Use an explicit Unit of Work for any business action that needs atomicity across records.
- Add a report catalog and renderer/presenter only after authorized datasets and scope are clear.
- Exercise editor/reader roles, both standalone routes and mixed routes where intended; test actual DBMS and target runtime.

The application source, not a pasted fragment of a designer, is the executable reference. See [shared application](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo), [fixtures](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.Fixtures), [Wisej host](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.Wisej), [WinForms-NT host](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.PasseroDemo.WinFormsNT) and [shared UI](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI). Historical implementations and validated changes are traceable in [simple CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.4-PasseroDemo-CRUD.md), [Master/Detail](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.5-PasseroDemo-MasterDetail.md) and [QBE/Reporting](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.6-PasseroDemo-QBE-Reporting.md); the current mixed ORM evidence supersedes the older standalone-only baseline.

## F22.1.8 — Pubs end-to-end laboratory

Use a disposable local database or the existing demo initializer. Run from the checkout root and do not point demo scripts at a production database. Start with Dapper, repeat with EF Core, then use the separate PasseroDemo Hybrid configuration (the smaller Pubs hosts expose Dapper/EF only). Compare the same record selection, validation, master/detail edit, QBE results and report; do not compare only screenshots.

### D01 — WinForms-NT Pubs form composition

Use the actual Pubs sample project and sibling designer. Constructor wiring uses the initialized sample repositories.

[Original source at 0.31.0, lines 22–57](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.WinFormsNT/PubsForm.cs#L22-L57). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
public PubsForm()
{
    InitializeComponent();
}

public PubsForm(PubsDatabase db, OrmEngine engine, bool readOnly, bool smoke = false) : this()
{
    _db = db; _engine = engine; _readOnly = readOnly;
    Text = "PasseroFramework-NT | Pubs | " + engine + (readOnly ? " | Reader" : " | Editor");
    _window = EditSession.OpenAuthenticated(DemoPolicy.Principal(readOnly), new DemoPolicy(), a => db.Factory(engine, a));
    _publishers = new(_window, PubsQueries.Publishers, readOnly, ShowQbe, SetStatus, _publishersTab, _publishersGrid, _publishersError);
    _titles = new(_window, PubsQueries.Titles, readOnly, ShowQbe, SetStatus, _titlesTab, _titlesGrid, _titlesError);
    _sales = new(_window, PubsQueries.Sales, readOnly, ShowQbe, SetStatus, _salesTab, _salesGrid, _salesError);
    _publishers.TextField(_publishersPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _publishers.TextField(_publishersNameBox, "Name", p => p.pub_name, (p,v) => p.pub_name = v);
    _publishers.TextField(_publishersCityBox, "City", p => p.city, (p,v) => p.city = v);
    _publishers.TextField(_publishersStateBox, "State", p => p.state, (p,v) => p.state = v);
    _publishers.TextField(_publishersCountryBox, "Country", p => p.country, (p,v) => p.country = v);
    _titles.TextField(_titlesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _titles.TextField(_titlesTitleBox, "Title", p => p.title, (p,v) => p.title = v);
    _titles.TextField(_titlesPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _titles.TextField(_titlesCategoryBox, "Category", p => p.type, (p,v) => p.type = v);
    _titles.NumberField(nameof(Title.price), _titlesPriceBox, "Price", p => p.price, (p,v) => p.price = v, decimal.Parse);
    _titles.NumberField(nameof(Title.ytd_sales), _titlesYtdSalesBox, "YTD sales", p => p.ytd_sales, (p,v) => p.ytd_sales = v, int.Parse);
    _sales.TextField(_salesStoreIdBox, "Store ID", p => p.stor_id, (p,v) => p.stor_id = v);
    _sales.TextField(_salesOrderBox, "Order", p => p.ord_num, (p,v) => p.ord_num = v);
    _sales.TextField(_salesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _sales.NumberField(nameof(Sale.qty), _salesQuantityBox, "Quantity", p => p.qty, (p,v) => p.qty = v, int.Parse);
    _sales.TextField(_salesTermsBox, "Terms", p => p.payterms, (p,v) => p.payterms = v);
    _addCatalogue.Visible = !readOnly;
    ConfigureReporting();
    _titlesReport.Visible = _reportFactory is not null;
    _testActions.Visible = smoke;
    _normalStatus.Visible = !smoke;
    FormClosing += Closing;
}
```

**Expected outcome:** Master/detail binding and the navigator use the sample's actual models.

**Run:** `dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT -c Release -- --smoke` (repeat with `--smoke --ef`).

### D02 — Wisej Pubs form composition

Use the actual Wisej Pubs project, with its host and sibling designer.

[Original source at 0.31.0, lines 22–65](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.Wisej/PubsForm.cs#L22-L65). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
public PubsForm()
{
    InitializeComponent();
}

public PubsForm(PubsDatabase db, OrmEngine engine, bool readOnly, bool smoke = false) : this()
{
    _db = db; _engine = engine; _readOnly = readOnly;
    Text = "PasseroFramework-NT | Pubs | " + engine + (readOnly ? " | Reader" : " | Editor");
    // Keep the entire fixture below the Wisej startup notification area,
    // following the already validated F17 real-browser host layout.
    if (smoke)
    {
        StartPosition = FormStartPosition.Manual;
        Location = new System.Drawing.Point(30, 145);
        Height = 700;
    }
    _window = EditSession.OpenAuthenticated(DemoPolicy.Principal(readOnly), new DemoPolicy(), a => db.Factory(engine, a));
    _publishers = new(_window, PubsQueries.Publishers, readOnly, ShowQbe, SetStatus, _publishersTab, _publishersGrid, _publishersError);
    _titles = new(_window, PubsQueries.Titles, readOnly, ShowQbe, SetStatus, _titlesTab, _titlesGrid, _titlesError);
    _sales = new(_window, PubsQueries.Sales, readOnly, ShowQbe, SetStatus, _salesTab, _salesGrid, _salesError);
    _publishers.TextField(_publishersPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _publishers.TextField(_publishersNameBox, "Name", p => p.pub_name, (p,v) => p.pub_name = v);
    _publishers.TextField(_publishersCityBox, "City", p => p.city, (p,v) => p.city = v);
    _publishers.TextField(_publishersStateBox, "State", p => p.state, (p,v) => p.state = v);
    _publishers.TextField(_publishersCountryBox, "Country", p => p.country, (p,v) => p.country = v);
    _titles.TextField(_titlesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _titles.TextField(_titlesTitleBox, "Title", p => p.title, (p,v) => p.title = v);
    _titles.TextField(_titlesPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _titles.TextField(_titlesCategoryBox, "Category", p => p.type, (p,v) => p.type = v);
    _titles.NumberField(nameof(Title.price), _titlesPriceBox, "Price", p => p.price, (p,v) => p.price = v, decimal.Parse);
    _titles.NumberField(nameof(Title.ytd_sales), _titlesYtdSalesBox, "YTD sales", p => p.ytd_sales, (p,v) => p.ytd_sales = v, int.Parse);
    _sales.TextField(_salesStoreIdBox, "Store ID", p => p.stor_id, (p,v) => p.stor_id = v);
    _sales.TextField(_salesOrderBox, "Order", p => p.ord_num, (p,v) => p.ord_num = v);
    _sales.TextField(_salesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _sales.NumberField(nameof(Sale.qty), _salesQuantityBox, "Quantity", p => p.qty, (p,v) => p.qty = v, int.Parse);
    _sales.TextField(_salesTermsBox, "Terms", p => p.payterms, (p,v) => p.payterms = v);
    _addCatalogue.Visible = !readOnly;
    ConfigureReporting();
    _titlesReport.Visible = _reportFactory is not null;
    _testActions.Visible = smoke;
    _normalStatus.Visible = !smoke;
    FormClosing += Closing;
}
```

**Expected outcome:** The same sample domain is presented in a browser host.

**Run:** `dotnet run --project samples/Passero.Framework.NT.Pubs.Wisej`; open http://127.0.0.1:5189.

### D03 — Master selection filters detail rows (desktop)

Continue D01; keep the active ViewModel and detail query synchronized with the master.

[Original source at 0.31.0, lines 65–77](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.WinFormsNT/PubsForm.cs#L65-L77). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
private async void TitlesOfPublisherClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _publishers.Vm.ModelItem?.pub_id ?? throw new InvalidOperationException("Select a publisher.");
    await _titles.LoadAsync(PubsQueries.ForPublisher(id)); _tabs.SelectedIndex = 1;
    SetStatus("Titles for publisher " + id);
});

private async void SalesOfTitleClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _titles.Vm.ModelItem?.title_id ?? throw new InvalidOperationException("Select a title.");
    await _sales.LoadAsync(PubsQueries.ForTitle(id)); _tabs.SelectedIndex = 2;
    SetStatus("Sales for title " + id);
});
```

**Expected outcome:** The selected parent controls the scoped child query.

**Run:** Run D01 and select different master rows.

### D04 — Master selection filters detail rows (Wisej)

Continue D02 in a browser session; do not share an editor across users.

[Original source at 0.31.0, lines 73–85](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.Wisej/PubsForm.cs#L73-L85). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
private async void TitlesOfPublisherClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _publishers.Vm.ModelItem?.pub_id ?? throw new InvalidOperationException("Select a publisher.");
    await _titles.LoadAsync(PubsQueries.ForPublisher(id)); _tabs.SelectedIndex = 1;
    SetStatus("Titles for publisher " + id);
});

private async void SalesOfTitleClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _titles.Vm.ModelItem?.title_id ?? throw new InvalidOperationException("Select a title.");
    await _sales.LoadAsync(PubsQueries.ForTitle(id)); _tabs.SelectedIndex = 2;
    SetStatus("Sales for title " + id);
});
```

**Expected outcome:** The selected parent controls the scoped child query.

**Run:** Run D02 and select different master rows.

### Hands-on acceptance matrix

| Exercise | Verify |
| --- | --- |
| Edit a store | Validation, dirty indicator, save/undo, selected row refresh |
| Choose a master and child | Master initially active; switching editors selects the corresponding ViewModel; child results are restricted |
| QBE preview and select | Fixed filters remain in effect; Cancel preserves editor; dirty target cannot be overwritten |
| Report | Dataset agrees with authorized query; real PDF opens; no surprising changes in editor |
| Reopen editor in another session | Independent state, no cross-session changes or subscriptions |
| Repeat on second backend/platform | Same business behavior, document host/platform differences rather than assuming pixel equivalence |

### Repeat the host exercise with real launch modes

- Pubs WinForms-NT: `dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT -- --ef`; omit `--ef` for Dapper. The `--reader` flag exercises read-only UI behavior. The `--smoke` mode uses a headless platform, not a native interactive window.
- Pubs Wisej: set `PASSERO_PUBS_ORM=EF` in the host process environment (omit for Dapper); `PASSERO_PUBS_READER=1` selects the read-only fixture. The [Wisej program](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.Wisej/Program.cs) binds localhost port 5189. These demo flags are not production authentication.
- PasseroDemo WinForms-NT: `dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT -- --hybrid`. For Wisej refer to the [Hybrid launch directions](#hybrid-orm). The larger demo exercises the real model routing; compare CRUD and detail navigation, not merely the engine displayed in the title.
- Real reporting smoke: the desktop Pubs program accepts `--require-report` only when built with `EnableRdl=true`. Follow the existing reporting workflow's upstream renderer checkout/build instructions instead of treating a default smoke as report-rendering evidence.

## F22.1.10 — Result handling in both hosts

The shared [Pubs entity page](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.Pubs.UI/EntityPage.cs), [PasseroDemo CRUD page](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/CrudPage.cs) and [master/detail page](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Shared.PasseroDemo.UI/MasterDetailPage.cs) inspect the returned VM result on load and the navigator's ExecutionResult on action completion. Both native toolbars retain their dispositions, validation and busy/dirty guards. Pubs catalog creation and Sales duplicate-order use CommitWithResultAsync in their shared services; committed handles are read only after a known commit, and cleanup warnings are reported without repeating the transaction. A successful write followed by failed UI reload must not be submitted again. RecordLookup, QBE preview/application, reporting and coordinator refresh retain their own contracts where no corresponding result API exists.

# Performance, observability and troubleshooting

## Measuring the correct boundary

A data application has independent costs: database/transport latency, query plan, provider materialization, model metadata, snapshot cloning, notifications, control rendering, report processing and memory retention. Improve the bottleneck shown by measurement rather than assuming an ORM switch cures an application problem. A benchmark on an in-memory repository with generated metadata measures framework overhead, not SQL execution or UI rendering. CI allocation benchmarks have controlled baselines; deployment should measure realistic data, query concurrency, actual provider and native host.

The 0.31.0 Core preserves detached snapshots and atomic publication. Reducing unnecessary copies is valuable; exposing committed rows as writable cache references would break editing semantics. The optimization path avoids full clone/read of every row for a normal navigation, single-row update or row delta. Full public snapshots remain intentionally linear in row count. Prefer bounded snapshots, server-side criteria and realistic page sizes for interactive work; do not load an entire production table simply to let a user search it.

## Bounded snapshots and notifications

- Existing `ModelItems` and `ModelItemsShadow` remain independently cloned
  full committed snapshots; the current edit buffer is not part of those
  snapshots until commit. New `GetModelItems(offset, count)` and
  `GetModelItemsShadow(offset, count)` clone exactly the requested loaded
  range, with O(count) work and independent mutable values (including byte
  arrays). Invalid ranges fail; an empty end range is valid.
- `RowsChanged` is an opt-in committed-collection delta with kind, revision,
  current count and immutable positional indices. Reset on successful load or
  reload; Insert/Replace/Remove after committed writes; one Replace for an
  atomic changed-row batch. Navigation, local buffers, undo, failed/vetoed or
  canceled work do not publish collection deltas. Replacement indices refer
  to current positions; removal indices refer to previous positions.
  `RowsRevision` advances once per delta, even without subscribers.
  The delta follows existing state notifications. New adapters can subscribe to
  it instead of re-reading the full collection on each navigation. Existing
  PropertyChanged collection notifications are intentionally preserved for
  compatibility. No platform UI changes.
- Hot paths skip empty error-map allocations, avoid rebuilding static state
  property names, skip event-argument creation without subscribers, and reuse
  event arguments among observers. NotifyEdited emits CommandsChanged once
  after validation and state change, removing the previous duplicate; direct
  ValidateCurrent still emits it. Observer exceptions remain isolated.
- No caching of mutable POCOs or defensive snapshots; no automatic retry,
  ambiguous-commit retry, changes to query semantics, transaction boundaries
  or authorization. Scoped UoW and F13/F16 enforcement remain authoritative.

## Observability

Optional standard .NET ActivitySource and Meter both named
`Passero.Framework.NT`. No dependency on an exporter or global logging framework.
A host may subscribe using ActivityListener/MeterListener or an external
OpenTelemetry configuration. With no enabled listener, no per-operation
telemetry scope is allocated. Activities follow the ambient trace and nest
repository and persistence work within ViewModel operations.

| Instrument | Meaning |
|---|---|
| `passero.operations` | Completed operation count |
| `passero.operation.duration` | Elapsed milliseconds per operation |
| `passero.operation.rows` | Successful result/committed row count when known |

Low-cardinality metric tags: component (viewmodel/repository/persistence),
operation, outcome, ORM engine where known. Activities also carry an opaque
persistence operation GUID and optional cleanup-failure flag; IDs are never
metric dimensions. No model values, exception messages, query text, parameter
values, subject/tenant, connection strings or model type names are emitted by
the framework. ViewModel telemetry covers initiated transitions, repository
telemetry covers actual query/custom SQL execution, and persistence covers
standalone write or UoW commit including cleanup. These measurements overlap
by design: do not sum nested durations as independent time. No-op commands and
preflight failures before an operation starts are not spans. A returned
rollback outcome remains rollback even if cancellation caused it. No
instrumentation of an individual transaction entry as a second logical write.

Listener/sampler/measurement callback exceptions and discovery errors are
isolated from the actual operation and do not trigger rollback/retry or turn
a known commit into failure. Listeners execute synchronously and should not
block, mutate application state, or depend on being called exactly once in the
presence of a throwing third-party listener.

### Allocation optimizations and retained semantics

- A private current shadow references the committed row already owned by the ViewModel. The editable buffer, every public snapshot and all write inputs remain independently cloned, including byte arrays. No mutable public cache is introduced.
- Loads and SQL loads stage an exactly-sized list; only successful staging replaces the old collection. Cancellation during cloning and clone failures preserve current item, collection and revision.
- `GetModelItem(position)` returns one detached committed row without an intermediate array. Shared UI committed-row resets allocate a single list and replacement deltas clone only required rows. Binding ownership, notification order and stale revision guards are unchanged.
- .NET 10 invocation-list enumeration avoids per-publish delegate arrays while preserving individual observer isolation and order. The internal row delta takes ownership of a fresh index array and exposes a read-only wrapper. Empty error queries avoid LINQ allocation.
- No repository SQL, paging limits, authorization, edit/transaction semantics, ORM or ReportViewerCore-NT changes. Existing F20 full snapshots remain O(N).

The F20.1 measured gates compare the candidate and baseline on the same runner. The documented representative 10,000-row Move allocated 3,016 bytes on the previous path versus 2,352 on the candidate (~22% reduction); AddNew/Undo 5,792 versus 4,584 (~21%). Full snapshots were intentionally unchanged. See [F20.1 evidence and raw artifact links](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F20.1-Allocations.md) for conditions, complete measurements and structural assertions. These are allocated-byte measurements, not guaranteed improvements for process RSS, response time or database throughput.

## Monitoring and cancellation

Use the Core telemetry sources and trusted persistence callbacks to correlate operation start, completion and failures with the application session. The source catalog lists telemetry names and public contracts; wire the host's appropriate OpenTelemetry listeners/exporters. Avoid recording connection strings, SQL parameter values, personal identifiers or arbitrary raw model records. Use bounded stable dimensions instead of per-row high-cardinality labels. Measure both operation and presentation refresh; a successfully committed write can be followed by a failed UI refresh, which needs different diagnosis.

Async and CancellationToken are operation-control mechanisms, not proof of rollback. Propagate cancellation through async calls and do not block owner contexts. A request to cancel may arrive after the transaction's noncancelable commit boundary. Keep explicit outcomes, operation correlation, cleanup errors and reconciliation state in logs. Provide a clear user message when commit status is unknown; tell the user to verify rather than repeatedly pressing Save. Only retry known safe read/transient operations according to trusted provider/application policy; never add a blind write retry around CommitAsync.

## Troubleshooting guide

| Symptom | Likely contract to inspect | Appropriate corrective action |
|---|---|---|
| New displays previous row | Current editor source shared with grid, stale binding, ignored transition | Separate sources; verify buffer identity and dirty/pending command outcome |
| Save returns but grid unchanged | Veto, validation, unavailable command, observer failure or failed publication | Inspect NavigatorResult.ExecutionResult, Warning, IsCommitted and RequiresReconciliation; differentiate commit from presentation |
| Save generates duplicate records | Caller retried ambiguous commit or reused queued values | Stop writes; check authoritative result, reconcile, design explicit idempotency |
| Undo retains invalid input | Control value pending but host flush/discard path not connected | Wire MarkEditorPending and discard callbacks; don't flush on Undo |
| Wrong detail after master move | Overlapping scope loads, missing awaited synchronization | Guard dirty/busy state; await coordinator refresh and hide stale detail |
| Grid jumps or edits wrong row | Local sort or stale displayed revision | Use server-side query order and revision-tagged selection |
| Read-only user can edit in the form | UI enablement or role composition incorrect | Verify actual configured grants and disable controls; repository still must deny unauthorized write |
| Filter matches unexpected rows | Alias used instead of CLR name, wrong type/operator, database collation | Use registered field and typed values; verify actual provider semantics |
| Keyset pages overlap | Cursor/order/criteria mismatch or concurrent data changes | Reinitialize cursor with actual effective query; use appropriate consistent data strategy |
| Entity loads fail only in MySQL | Physical type or connection option mismatch | Compare fixture mapping (e.g. unsigned byte, supported SSL value) with both providers |
| Date writes fail only in PostgreSQL | Non-UTC input into timestamp with time zone | Align application date contract, mapping and fixture with provider requirements |
| Oracle query mismatches parameters | Wrong binding/alias assumptions | Use built-in parameterized provider route; test physical names and real schema |
| Non-Windows RDL text/render failure | Report host/layout switch, pinned source, fonts or unsupported native subset | Verify exact source pin and managed layout setup before report creation, reproduce minimal template |
| WASM full AOT fails on System.Drawing.Managed.dll.bc | Known LLVM 19.1.0 problem, separate from Core tests | Track deferred issue; do not treat excluded full browser case as passed |
| Form close raises binding exception | Native controls still attached to reset source | Detach bindings/grids before disposing/resetting adapters; await active work |

## Debugging sequence

First establish the exact Git/package version, provider, ORM route, target runtime and user scope. Reproduce against a fresh disposable database when possible. Use the compiled walkthrough to isolate repository/editor behavior from control events; use the demo runtime smoke to isolate UI binding and lifecycle. Check actual schema, constraints and physical mapped types before changing Core metadata. Reproduce with the other engine only when comparing common contracts; it is not an excuse to bypass a failing authorization or transaction rule.

For a query problem, log a safe normalized description of criteria/operators and selected model/route, verify CLR names against the metadata, and reproduce with controlled values. For write failures, capture actual outcome, original key/token semantics, validation phase, authorization and transaction completion as appropriate. For UI failures, establish whether a command was dispatched, editor input converted, dirty guard applied, and committed result published; inspect the revision of the displayed row list. For a report failure, separate dataset production from format generation and host delivery before modifying the renderer.

Use the actual Actions matrices for compatibility evidence. An excluded or skipped test is not a passing test, and a successful compilation does not certify native graphical behavior or full AOT. The deployment chapter details exact baseline compatibility. Record the environment, the checked-out SHA, the workflow and job links, expected behavior, actual failure, minimal reproduction and resulting verification. Keep fixture/test data isolated and free of production credentials.

## Extending test coverage for a real deployment

Create an application-specific provider fixture for representative tables, including generated values and concurrency. Test both initial load and incremental edits, failed query staging, role boundaries, stale revision, failed validation, commit ambiguity and dependent transaction rollback. Include headless and actual native interactive checks where available. For reporting, use known multi-page datasets and compare substantive output including format and layout across intended OS targets. For deployment, test exact RID, .NET SDK, trimming mode, AOT and the real host, distinguishing Core tests from actual ORM and UI execution. Maintain at least one test of a clean external NuGet-only consumer to catch accidental project-reference coupling.

## Release discipline

Keep source, documentation and export artifacts on the same immutable revision. The manual's generated declarations come from the checked-out source and preserve links to that revision. The architectural and usage chapters explain the intended contracts; the catalog adds actual declared signatures. Public overloads, supported DBMS behaviors and deployment limitations should be updated when implementation changes, while historical phase documents retain their test records. Do not silently advance the baseline version as part of a documentation-only change.

## F22.1.9 — Device, migration and deployment workbook

### O01 — GS1, AIM and Digital Link

This self-contained body uses the portable Passero.Framework.NT.Barcode namespace (see using directives in the full program). It includes plain Unicode and invalid data, not only happy paths.

[Original source at 0.31.0, lines 6–28](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/Program.cs#L6-L28). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

const string gtin = "09506000134352";
var raw = "]C101" + gtin + "1727010110LOT123\u001d21SERIAL";
var scan = BarcodeInterpreter.Decode(raw);
Check(scan.RawValue == raw && scan.AimPrefix == "]C1" && scan.Gs1Error is null,"AIM / GS1");
Check(scan.GetAiValue("01") == gtin && scan.GetAiValue("17") == "270101" &&
      scan.GetAiValue("10") == "LOT123" && scan.GetAiValue("21") == "SERIAL","AI extraction");
Check(BarcodeInterpreter.Decode("(01)" + gtin + "(10)LOT(21)SN").GetAiValue("21")=="SN","HRI");
Check(BarcodeInterpreter.Decode("https://example.test/01/"+gtin+"/10/A%2FB?17=270101").GetAiValue("10")=="A/B","Digital Link");
Check(BarcodeInterpreter.Decode("https://example.test/products/123").ApplicationIdentifiers.Count==0,"ordinary URL");
Check(BarcodeInterpreter.Decode("café").Value=="café","ordinary Unicode");
Check(BarcodeInterpreter.Decode("]C101"+gtin+"10Aé21B",legacySeparators:true).GetAiValue("21")=="B","legacy separator");
Check(BarcodeInterpreter.Decode("]C101123").Gs1Error is not null,"truncated");
Check(BarcodeInterpreter.Decode("(01)09506000134351").Gs1Error is not null,"check digit");
Check(BarcodeInterpreter.Decode("(10)A(10)B").Gs1Error is not null,"duplicate");
Check(BarcodeInterpreter.Decode("(99)A").Gs1Error is not null,"unknown AI");
Check(BarcodeInterpreter.Decode("(3103)000125").GetAiValue("3103")=="000125","decimal AI");
Check(BarcodeInterpreter.Decode("]C110A\u001d").Gs1Error is not null,"trailing separator");
Check(BarcodeInterpreter.Decode("]C110A21B").GetAiValue("10")=="A21B","never guess missing separators");
```

**Expected outcome:** GS1 application identifiers are extracted, malformed input is detected, ordinary URLs are not misclassified, and missing separators are not guessed.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O02 — Keyboard text and image acquisition

Use the desktop barcode fixture and ZXing-generated pixel buffers. The wedge path submits text, not a COM-port connection. A camera is not required for this synthetic test.

[Original source at 0.31.0, lines 30–61](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/Program.cs#L30-L61). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
using var reader = new Reader();
int events = 0;
reader.ScanSuccess += (_, _) => events++;
foreach (var (format, value) in new[] {(BarcodeFormat.QR_CODE,"Passero QR"),
    (BarcodeFormat.CODE_128,"PRODUCT-123"),(BarcodeFormat.DATA_MATRIX,"Passero DM")})
{
    var matrix = new MultiFormatWriter().encode(value,format,320,format == BarcodeFormat.DATA_MATRIX ? 320 : 160);
    const int quiet = 16;
    int width = matrix.Width + 2*quiet, height = matrix.Height + 2*quiet;
    var pixels = Enumerable.Repeat((byte)255,width*height).ToArray();
    for (int y=0;y<matrix.Height;y++)
        for(int x=0;x<matrix.Width;x++)
            pixels[(y+quiet)*width+x+quiet]=matrix[x,y] ? (byte)0 : (byte)255;
    var result = reader.ScanFrame(new(width,height,pixels));
    Check(result?.Value==value && result.Symbology==format.ToString(),$"decode {format}");
}
Check(events==3,"three events");
Check(reader.ScanFrame(new(32,32,Enumerable.Repeat((byte)255,1024).ToArray())) is null,"blank");
Check(events==3,"blank publishes no success");
try { reader.ScanFrame(new(10,10,new byte[99])); throw new Exception("Accepted invalid buffer"); }
catch (ArgumentException) { }
try { reader.ScanFrame(new(int.MaxValue,2,[])); throw new Exception("Accepted oversized frame"); }
catch (ArgumentException) { }
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try { await reader.CaptureAsync(new EmptySource(),cancellation.Token); throw new Exception("Cancellation ignored"); }
catch (OperationCanceledException) { }
Check(await reader.CaptureAsync(new EmptySource()) is null,"no frame");
Check(reader.SubmitText("ABC").Value=="ABC" && events==4,"keyboard/serial text");
reader.Dispose();
try { reader.SubmitText("ABC"); throw new Exception("Accepted after dispose"); }
catch (ObjectDisposedException) { }
```

**Expected outcome:** QR, Code 128 and Data Matrix decode; invalid buffers and canceled capture do not publish a successful scan; submitted text is processed separately.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O03 — Serial framing preserves GS and recovers after overflow

Run the barcode regression; CR/LF delimit scan frames and GS is data inside a frame. Do not strip the group separator when passing barcode strings.

[Original source at 0.31.0, lines 63–80](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/Program.cs#L63-L80). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var framer = new SerialFrameBuffer();
var frames = new List<byte[]>();
int overflows = 0;
framer.Append(new byte[] {65,29,66,13},frames.Add,()=>overflows++);
framer.Append(new byte[] {10,67,13,68},frames.Add,()=>overflows++);
framer.Flush(frames.Add);
Check(frames.Count == 3 && frames[0].SequenceEqual(new byte[] {65,29,66}) &&
    frames[1].SequenceEqual(new byte[] {67}) && frames[2].SequenceEqual(new byte[] {68}),"serial CRLF and GS");
framer.Append(new byte[SerialFrameDecoder.MaximumBytes+1],frames.Add,()=>overflows++);
framer.Append(new byte[] {13,69,10},frames.Add,()=>overflows++);
Check(overflows == 1 && frames.Count == 4 && frames[3].SequenceEqual(new byte[] {69}),"serial overflow recovery");
var base64 = Convert.ToBase64String(System.Text.Encoding.Latin1.GetBytes("]C110A\u001d21B"));
Check(SerialFrameDecoder.DecodeBase64(base64).GetAiValue("21")=="B","lossless GS transport");
Check(SerialFrameDecoder.DecodeBase64(Convert.ToBase64String(new byte[]{233})).Value=="é","Latin1 preserved");
Console.WriteLine("PASS F21.4.8.1 barcode reader / GS1 / serial framing");

await SerialRadTests.RunAsync().WaitAsync(TimeSpan.FromSeconds(30));
Console.WriteLine("PASS F21.4.8.8 serial component metadata / lifecycle / exclusive ports");
```

**Expected outcome:** The fixture checks CRLF handling, overflow recovery and lossless Latin-1/base64 transport, then invokes the RAD serial tests.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O04 — Desktop serial component metadata

Use the actual component and test design site. Configure PortName in the PropertyGrid; its dropdown is non-exclusive so a valid manually typed path can be used.

[Original source at 0.31.0, lines 21–43](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/SerialRadTests.cs#L21-L43). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
public static async Task RunAsync()
{
    using var container = new Container();
    using var component = new SerialBarcodeReader(container);
    Check(container.Components[0] == component && !component.IsConnected, "container registration");
    var props = TypeDescriptor.GetProperties(component);
    Check(props[nameof(component.PortName)]!.Converter.GetStandardValuesSupported() &&
        !props[nameof(component.PortName)]!.Converter.GetStandardValuesExclusive(), "port dropdown");
    Check(TypeDescriptor.GetDefaultProperty(component)?.Name == nameof(component.PortName) &&
        TypeDescriptor.GetDefaultEvent(component)?.Name == nameof(component.OnBarcodeScanned), "designer defaults");
    Check(props[nameof(component.IsConnected)]!.IsReadOnly &&
        props[nameof(component.IsConnected)]!.SerializationVisibility == DesignerSerializationVisibility.Hidden,
        "runtime state not serialized");
    Check(component.PortName == "" && component.BaudRate == 9600 && component.DataBits == 8 &&
        component.Parity == Parity.None && component.StopBits == StopBits.One &&
        component.Handshake == Handshake.None && component.IdleMilliseconds == 300, "RAD defaults");

    string port = OperatingSystem.IsWindows() ? "COM999" : "/dev/passero-fake-999";
    string anotherPort = OperatingSystem.IsWindows() ? "COM998" : "/dev/passero-fake-998";
    using var design = new SerialBarcodeReader(_ => throw new Exception("Designer opened a device"));
    design.Site = new DesignSite(design);
    design.PortName = port;
    await Throws<InvalidOperationException>(() => design.ConnectAsync());
```

**Expected outcome:** PortName and OnBarcodeScanned are designer defaults, IsConnected is not serialized, and the designer must never open a port.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O05 — Desktop serial connect, exclusive leases and reconnect

The fixture injects fake adapters to make event ordering deterministic. On real hardware use the public component, actual PortName and device settings; do not copy the fake port factory.

[Original source at 0.31.0, lines 44–84](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/SerialRadTests.cs#L44-L84). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var firstPort = new FakePort();
SerialScanOptions? captured = null;
using var first = new SerialBarcodeReader(o => { captured = o; return firstPort; })
{
    PortName = port, BaudRate = 19200, DataBits = 7, Parity = Parity.Even,
    StopBits = StopBits.Two, Handshake = Handshake.XOnXOff, IdleMilliseconds = 0,
    Utf8 = true, AssumeGs1 = true
};
var events = new ConcurrentQueue<string>();
var scanned = new TaskCompletionSource<BarcodeScan>(TaskCreationOptions.RunContinuationsAsynchronously);
first.OnConnect += (_, _) => events.Enqueue("connect");
first.OnBarcodeScanned += (_, e) => { events.Enqueue("scan"); scanned.TrySetResult(e.Scan); };
first.OnDisconnect += (_, _) => events.Enqueue("disconnect");
await first.Connect();
Check(first.IsConnected && captured == new SerialScanOptions(port, 19200, Parity.Even,
    7, StopBits.Two, Handshake.XOnXOff, 0, true, true), "configuration snapshot");
var result = await scanned.Task.WaitAsync(TimeSpan.FromSeconds(5));
Check(result.Value == "(10)LOT" && result.GetAiValue("10") == "LOT", "scan delivered");

int secondOpens = 0;
var secondPort = new FakePort();
using var second = new SerialBarcodeReader(_ => { secondOpens++; return secondPort; })
{ PortName = OperatingSystem.IsWindows() ? port.ToLowerInvariant() : port };
int contentionErrors = 0;
second.ScanError += (_, _) => contentionErrors++;
await Throws<InvalidOperationException>(() => second.ConnectAsync());
Check(secondOpens == 0 && contentionErrors == 1 && second.LastError is InvalidOperationException,
    "exclusive port before opening");
await Throws<InvalidOperationException>(() => first.ConnectAsync());

var otherPort = new FakePort();
using var other = new SerialBarcodeReader(_ => otherPort) { PortName = anotherPort };
await other.ConnectAsync();
Check(other.IsConnected && first.IsConnected, "distinct ports concurrent");
await first.Disconnect();
Check(!first.IsConnected && firstPort.Closed && events.SequenceEqual(new[]{"connect","scan","disconnect"}),
    "event order and release");
await second.ConnectAsync();
Check(second.IsConnected && secondOpens == 1, "released port reusable");
await second.DisconnectAsync();
await other.DisconnectAsync();
```

**Expected outcome:** One owner per port, distinct ports may run together, successful disconnect releases the lease, and another instance may connect afterwards.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### Choose barcode transport deliberately

USB keyboard wedge is keyboard input: focus, prefix/suffix and duplicate scan handling belong to the host/application; it does not require opening a serial port. A USB virtual COM or physical serial scanner requires explicit port and framing configuration. Desktop use OS device enumeration and permissions; Wisej uses client Web Serial, not a server COM name. A browser requires a supported secure context, user interaction and permission, plus appropriate cleanup on disconnect/session disposal. Do not bypass these constraints or interpret simulated tests as real hardware acceptance. Read the [barcode phase](#barcode-reader-and-gs1), [desktop RAD phase](#serialbarcodereader-desktop-rad) and the [pinned Wisej component](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs). Test the browser serial core using `node --test tests/serial/serial-core.test.cjs`.

### Migration and deployment exercise

| Step | Checkpoint |
| --- | --- |
| Inventory DEV form and business behavior | Keep a list of model mappings, custom SQL, ViewModel state, event order, controls, reports and authorization; do not change DEV |
| Select packages | Use only the appropriate 0.31.0 consolidated distribution; do not mix legacy split packages with consolidated assemblies |
| Migrate model and repository | Validate key, timestamp, computed members, provider dialect and transaction boundaries against fixtures |
| Migrate code-behind and designer | Keep partial files paired, initialize only static controls in the designer, attach the current session at runtime |
| Verify authorization and devices | Test tenant separation, external host claims and actual device consent/ownership in the target environment |
| Package and deploy | Use a clean NuGet-only consumer, real OS/RID and host; protect connection strings and secrets; test backups and rollback rehearsals |
| Acceptance | Record exact SHA, CI evidence and manual visual/design-time, external IdP, hardware and workload acceptance |

The [deployment audit](#deployment-and-compatibility) documents trimmed and Native AOT Core consumers, interpreted WinForms-NT browser and the excluded full browser AOT case. Do not mark the latter as passing or infer full ORM/UI AOT from Core. The [final validation report](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.9-Final-Validation.md) is the authoritative historical gate; F22.1 is documentation consolidation only. It does not publish packages or authorize an RC release.

# Migration from PasseroFramework.Dev

## Scope and strategy

This is a functional migration, not an assembly/namespace rename or binary-compatible drop-in upgrade. Keep the existing Dev project and database intact while introducing a separate NT host and moving one vertical feature at a time. The comparison is grounded in the existing [F18.2 Dev compatibility audit](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F18.2-Dev-compatibility.md), [F19.2.1 MVVM/PasseroDemo audit](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.1-MVVM-PasseroDemo-Audit.md) and implemented [F19.2.2 contracts](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.2-MVVM-contracts.md). No modifications to Dev are required.

Prepare a Windows designer-capable development environment for the target UI; use .NET 10/C# 14 and the baseline packages in the [quickstart](#quickstart-and-examples). Preserve the initially chosen ORM/provider while migrating the behavior, then test the other ORM where relevant. F21.3.1 supports an explicit model-routed Hybrid factory in a single session if incremental migration requires both ORMs. Do not mix Wisej and WinForms-NT controls in the same form. Replace old per-module NuGet references with one matching distribution, without changing namespaces or assembly identities; see [F21.3.2](#nuget-distribution-and-migration).

## 1. Inventory the legacy application

- List models, table/column mappings, assigned/generated/composite keys, concurrency tokens, computed fields, required fields and nullability.
- For every ViewModel, document the current row, edit buffer, query and navigation state, validation callbacks, New/Save/Undo/Delete behavior, custom SQL and reports.
- For every form, identify designer controls, editor and grid BindingSources, control conversion/validation, ownership/disposal, related model lookups, master/detail focus and pending changes.
- Inventory SQL text, parameters, provider-specific syntax, permissions, report templates/datasets/formats and printer/viewer expectations.
- Record baseline tests against a disposable database copy. Include a dirty edit, invalid New, cancel, stale key/version, parent scope switch, denied operation and failed transaction, not only successful CRUD.

## 2. Migrate by layer

| Legacy responsibility or pattern | NT replacement | Deliberate difference / verification |
| --- | --- | --- |
| Models and proprietary column aliases | Shared annotations; `[Column("physical name")]`, `[Table]`, standard validation and key annotations | Use CLR member names in queries/UI; verify physical schema, identifier casing, lengths and numeric/time types. |
| Repository creation in form / direct ORM access | `DatabaseOptions`, `DapperRepositoryFactory`, `EfRepositoryFactory` or optional `HybridRepositoryFactory` in composition root | Keep credentials and policy trusted; both engines use the existing schema, not automatic production creation. |
| Model metadata discovered at runtime | Optional `[GenerateEntityMetadata]` and `EntityRuntime<T>.GetGenerated()` | Explicit generated metadata avoids supported-path discovery; reflection fallback remains and is not certified trim-safe. |
| ViewModel state and original/shadow | `ViewModel<T>`, `ModelItem`, `ModelItemShadow`, `ModelItems` | Independent edit buffer and detached committed snapshots; do not modify grid copies and expect persistence. |
| New / Save / Undo / Delete | `AddNew`, `SaveWithResultAsync`, `Undo`, `DeleteWithResultAsync` or navigator result dispatch | New is blank/default, with no committed Shadow until Save. Inspect returned outcome; legacy throwing APIs remain. |
| Shared BindingSource for all controls | Dedicated current-edit source, separate `CommittedRowsBinding<T>` for read-only grid, or `DirectBindingAdapter<T>` | Editor owns currency; grid selection requires a displayed revision. Native adapter must push control values or explicitly discard. |
| Custom navigation buttons / toolbar | `DataNavigator<T>`, `DataNavigatorBar<T>`, `Connect` | Command guards prevent dirty, busy, invalid or unauthorized transitions; host still disables input and handles errors. |
| One navigator serving master/detail | Non-generic `DataNavigator` / bar, `AddViewModel`, `SetActiveViewModel`, `MasterDetailCoordinator` | Master initially active by explicit host choice. Switch only after guard success. No implicit save or cascade. |
| Legacy lookup using query/selection | `RecordLookup<T>`, QBE single selection, `EditCurrent` | Exact typed lookup or selected latest rows; atomically map fields into current buffer, never save merely because selected. |
| Query-by-example / query-builder SQL | `QbeQuery<T>`, `QbeSession<T>`, `QBEForm<T>`, `QuerySpec` | Typed allowlisted operators and structured criteria; no direct raw-SQL import. Distinguish preview, selection, and target apply. |
| Custom SELECT and projections | `SqlQuerySpec`, `SqlQueryParameter`, `ISqlQueryRepository<T>`, `LoadSqlAsync` | Trusted parameterized reads, read-only VM for full compatible rows; arbitrary DTOs stay projection results. |
| Implicit cross-model writes | `UnitOfWork`, `EnqueueDependent`, `ForeignKeyBinding` | Explicit ordered transaction, results visible only after complete commit, then explicitly refresh VMs. |
| SQL/report-manager integration | `QbeReport<T>`, `QBEReport<T>`, `QBEReportManager`, renderer and presenter | Separate data/filter orchestration from renderer/display. Optional ReportViewerCore-NT source integration; no legacy embedded viewer binary compatibility. |
| Global/session state or security UI | `PasseroSession`, optional DI, `DataAuthorization` | Correlation identity alone is not authentication; enforce trusted policy server-side, do not rely on disabled controls. |

These mappings describe responsibilities, not exact old API signatures. Use the [current API reference](#api-contract-reference) and source-linked examples when rewriting a call site.

## 3. Migrate the first CRUD page

1. Port a single plain annotated model to a portable library; add a fresh test database mapped to the same table. Do not run `EnsureCreated` or the sample seed scripts against a production database.
2. Implement the headless use case with the chosen repository factory, scoped session, generated metadata where supported and a fresh ViewModel. Start with the [walkthrough](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Walkthrough/Program.cs); run it with both ORMs.
3. Move static controls, BindingSource components and layout to a physical platform-specific Designer.cs. Keep a parameterless form constructor that calls InitializeComponent only for static setup; runtime DB/session initialization occurs in the relevant runtime lifecycle. Use explicit platform imports, no platform preprocessor directives in either form partial. Do not link the form/designer across hosts.
4. Instantiate the platform navigator and connect designer buttons (or add the runtime DataNavigatorBar); bind Text, Value, SelectedValue etc. to the edit source, not a committed-grid list. The [binding guide](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F09-Binding.md) and [validation guide](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F15-Validation.md) show direct/validated typed adapters for custom controls.
5. On load, use an explicit typed query. In user actions, flush pending control values via navigator; Undo discards them. Create new rows with AddNew; check blank control values and null Shadow; persist only on Save. Remove editor/grid bindings before disposing adapters; close the owning session asynchronously after pending work completes.
6. Verify read-only/dirty/busy state, conversion errors, validation, exception paths, stale row revisions, close with pending work and commit outcomes.

Use the actual [Publishers and Authors forms](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.4-PasseroDemo-CRUD.md) as the two-platform implementation reference. The Windows designer TFM for Wisej is a build/design-time configuration, not the deployment target. Opening and editing the form interactively in Visual Studio still needs a manual check.

## 4. Move master/detail and lookup workflows

Use distinct ViewModels and control bindings for each model, one non-generic DataNavigator/bar, and a MasterDetailCoordinator for each relationship. Follow the [master/detail example](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.5-PasseroDemo-MasterDetail.md).

- Explicitly select master as the initial ActiveViewModel, then switch to detail only when `SetActiveViewModel` returns success. Resolve dirty input first.
- Await master navigation and coordinator `RefreshAsync` after the command, outside lifecycle callbacks; hide/disable stale detail while `IsSynchronized` is false. Use the existing awaited `ConfigureAfterDispatch` hook where appropriate.
- Parent scope and all FK key mappings are explicit; New detail inherits the persisted parent key. Do not replace detail scope by applying unscoped QBE.
- Lookups return typed rows, use `EditCurrent(expectedItem, edit)` for atomic multi-field mapping and do not implicitly save. Guard stale targets; a canceled lookup changes nothing.
- Save individual editors through the navigator. For an atomic parent/child operation, queue all changes in one session UoW with `EnqueueDependent`, commit, consume committed generated keys, reload. Do not assume automatic cascade/deletion, implicit multi-VM persistence or synchronization.

Test parent switches, stale detail, inherited composite/identity keys, picker cancel, atomic rollback, and denied parent/child mutations on the intended DBMS.

## 5. Migrate QBE, SQL and reports

- Convert free-text query grammar to registered fields, typed operators and structured rules. The query-builder supports the documented Dev-compatible condition/rules JSON schema and legacy comma-separated IN import; validate every preset before allowing apply. Unsupported operators/native-editor capabilities must remain rejected or be handled by the full editor, not silently approximated. See [F11](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F11-QBEForm.md).
- For entity QBE use `QbeQuery.ForEntity` and a session bound to the same repository/target. Preview never changes the VM. Apply replaces a compatible clean query; selection mode returns rows for lookups or scoped detail navigation. Fixed filters are a UX scope, not security.
- Review every legacy custom SELECT; move trusted parameterized SQL to an approved repository interface, use typed projections and an explicit unique projection sort. Never execute arbitrary SQL or concatenate user input from client controls. F16 protected SQL approval is identity/type-specific.
- Preserve report templates and dataset aliases only after auditing actual fields and types. Register typed report factories, supply primary and additional data sets, use a renderer/presenter suitable for the platform. Wisej supports browser preview/export; WinForms-NT optional RDLC native viewer uses ReportViewerCore-NT. Validate pagination, fonts/rendering, templates and actual printers separately. Legacy direct SQL/report grammar, catalog layout, hotkeys and pixel equivalence are not guaranteed.

The [F19.2.6 demo](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.6-PasseroDemo-QBE-Reporting.md) demonstrates master Apply, detail scoped selection, exact+QBE lookups, HTML reports and optional RDLC. Do not infer direct DB connectivity in the browser or full visual parity.

## 6. Production data and deployment

Use Dapper/EF only at trusted server/desktop boundaries. Both engines and mixed Hybrid transactions have passed tests for SQLite and LIVE SQL Server, Oracle, MySQL and PostgreSQL (see [Hybrid ORM](#hybrid-orm)). Do not assume two independently saved ViewModels share a transaction; enqueue related writes in one session UnitOfWork when atomicity is required. Recheck schema names and identity/trigger/token semantics, type conversions (especially byte widths and UTC vs unspecified dates) and database-specific connection settings. Do not run fresh-schema demo SQL as a migration on an existing customer database. Use reviewed DDL/migrations, backups and a rollback plan. External DbContext mappings must agree with the shared scalar contract.

Introduce tenant/subject identity and policies in the composition root; the default null authorization mode is intentionally unprotected. Enforce server-owned scopes, grants and approved SQL; UI state and session correlation are not security rules. Use asynchronous cancellation and reconcile unknown writes; never retry a failed commit blindly. See [security](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F16-Security.md) and [lifecycle](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F13-Lifecycle.md).

Deployment choices remain independent of migration:
- Desktop/server JIT is the ordinary ORM execution path.
- Generated Core Native AOT/trimming is validated on Windows, Linux and macOS for the documented smoke.
- Interpreted WinForms-NT WebAssembly in Chromium is validated for the in-memory smoke. Full browser AOT has the known LLVM failure and its CI case is deferred until a fix; no AOT certification for generic Dapper, EF Core providers, reporting or dynamic bindings.
- Browser database access must be through a trusted authenticated/authorized API with validated query DTOs. The framework does not automatically implement that transport. Wisej.NET server deployment is a distinct topology.

## 7. Acceptance checklist

- [ ] Legacy source and production schema preserved; rollback plan and disposal/ownership defined.
- [ ] Model mappings, column aliases, key/concurrency/generated fields and validation verified on target DBMS.
- [ ] Dapper/EF parity for the migrated use case where applicable.
- [ ] New blank buffer (no previous row values), Save/Undo/Delete, batch and failure behavior verified.
- [ ] Dirty navigation, conversion errors, stale selections, busy state, cancellation and close handled.
- [ ] Single active master/detail navigator, scoped selection, FK inheritance and rollback tested.
- [ ] QBE presets, typed filters, SQL approval, report datasets/render/export and any printing validated.
- [ ] Per-user/tenant authorization enforced in persistence, including direct repository and batch paths.
- [ ] Package versions pinned; target-specific build, deployment, license and interactive designer checks completed.
- [ ] Test results and any excluded behavior documented; no unsupported AOT claims.

Proceed feature by feature. Once parity is demonstrated, plan incremental replacement/cutover rather than a blanket binary substitution.

## Execution result migration

Migrate Dev result-based call sites to the opt-in NT result APIs instead of replacing existing throwing methods. Warning remains successful, but inspect Outcome, IsCommitted, HasValue and RequiresReconciliation before publishing or retrying. NT metadata is immutable and does not recreate mutable legacy error state. See [Unified Execution Result](#unified-execution-result).

## QBE result modes

Dev numeric result modes map directly to QbeResultMode. Replace SQL-string mapping with QbeTargetMapping and QbeResultTarget.ForQuery, or ForEdit for a bound lookup. Existing NT constructors remain available. See [QBE result modes and target mapping](#qbeform-result-modes-and-target-mapping) for all-row semantics and callbacks.

# Deployment and compatibility

Baseline: 0.31.0. No package version or public API changes. This phase extends F04.1 deployment and F21.1 NuGet checks rather than changing ORM behaviour.

## Acceptance matrix

| Path | Runtime | Assertions |
| --- | --- | --- |
| Source Core smoke | Linux trimmed and Native AOT | Existing generated metadata, validation, CRUD shadow state, batch/UoW, lifecycle/session plus scoped QBE |
| Isolated NuGet Core consumer | Linux, Windows, macOS trimmed and Native AOT | Same generated path, exact local framework packages, actual published executable |
| NuGet Core console | Node WASM AOT | Same Core assertions, no UI |
| NuGet Core + WinForms-NT client | Windows Server 2025 / Chromium, interpreter; full browser WASM AOT deferred | Actual browser startup, pointer click, generated model, direct typed binding, DataNavigator New/Save/Undo/Delete, scoped QBE session preview/apply |
| AOT and trim analyzers | All runtime packages on Linux | Collect individual compiler IL diagnostics; no new suppressions |
| Dapper.AOT fixed statement | Linux Native AOT | Existing interceptor and native smoke retained |

The browser fixture lives outside the desktop solution so ordinary desktop/server builds do not need the WASM workload. It uses a designer-backed form and an in-memory repository implementing only the tested criteria. It never opens a database or includes credentials. Playwright requires actual browser WASM resources and a real pointer interaction; a publish-only or Node result cannot satisfy the browser gate.

The workflow retains publish/run logs and binary size observations for the native consumer, browser publish/runtime logs, and per-project analyzer warnings. All applicable regression workflows must pass before merge. Beginning with F21.3.1, the known failing full browser AOT case is excluded from the execution matrix at the owner's request; all remaining deployment gates stay required. Its historical failure and reproduction details remain documented; this is not a successful AOT test.

## Compatibility boundaries

- Generated metadata and explicit registration/typed binding are the audited deployment path; reflection fallback, arbitrary runtime model types and dynamic UI binding are not certified trim-safe.
- The generic Dapper repository is not certified Native AOT; its Dapper.AOT diagnostic and fixed-query probe are separate. EF Core dynamic queries, model construction and all database-specific provider behaviour are not certified AOT by these tests.
- Browser execution does not imply direct browser database connections, Wisej.NET server compatibility with WASM, reporting, or every WinForms control/QBEForm/QBEReport. The browser test exercises QBE session, not a visual QBEForm.
- The analyzer output is evidence for follow-up fixes, not a claim of zero warnings. Interactive Visual Studio designer validation is not part of this CI.
- Initial CI at `3bb7cb7`: nine of ten workflows and all three packaged Core native/trimmed jobs passed. Both Chromium jobs failed at compilation because the fixture called synchronous `Dispose` instead of `DisposeAsync`; the analyzer failed on a missing optional reporting source checkout. The subsequent run at `e3abe8bf` passed the analyzer and all three packaged Core native/trimmed jobs, plus all nine prior workflows. The interpreted browser published but Playwright rejected Ubuntu 26.04; AOT failed compiling System.Drawing.Managed bitcode in LLVM. Both browser jobs now run on Windows Server 2025, retaining identical runtime assertions and leaving the Linux Node Core WASM regression unchanged. At `9d27d21`, Windows interpreted Chromium passed (59 successful WASM resource responses plus the actual CRUD/QBE assertions), and all other jobs except full browser AOT passed. Windows reproduced the same LLVM `Invalid record` error. The audit now uses the same pinned upstream revision as F12, isolates its MSBuild configuration and retains logs even on build failures.

## LLVM bitcode investigation

The .NET 10.0.16 Mono AOT compiler produced bitcode for all 59 assemblies, including Passero.Core, Passero.WinFormsNT, and System.Drawing.Managed. Clang 19.1.0 rejected the System.Drawing.Managed bitcode during the subsequent object compilation, before browser startup. The same issue occurred on Linux and Windows; this does not establish the underlying IR defect or prove that the graphics library itself is faulty.

The [runtime target at v10.0.16](https://github.com/dotnet/runtime/blob/v10.0.16/src/mono/wasm/build/WasmApp.Common.targets) sets `WasmNativeDebugSymbols` to true by default and passes it as `UseDwarfDebug` to MonoAOTCompiler. The [compiler task](https://github.com/dotnet/runtime/blob/v10.0.16/src/tasks/AotCompilerTask/MonoAOTCompiler.cs) adds the `dwarfdebug` option in that case. The diagnostic trial at `c40f724` set `WasmNativeDebugSymbols=false` only for full AOT. No assembly was excluded; the test additionally requires evidence of System.Drawing.Managed bitcode-to-object compilation, followed by Chromium runtime assertions. The trial failed with the same LLVM bitcode reader error. The workflow saved the bitcode and diagnostic artifacts for a minimal upstream reproduction. No full-browser-AOT compatibility claim is made.

## Acceptance decision — 2026-12-30

[CI at `c40f724`](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52747686615): nine of ten workflows and five of six deployment audit jobs passed. The owner explicitly approved integrating F21.2 despite the single full WinForms-NT browser AOT failure. At that time the failing job was retained; beginning with F21.3.1 the owner requested excluding it from execution until a later fix. The historical failure and known limitation remain recorded. Interpreted browser, Core Native AOT/trimmed on all three platforms, Node Core WASM AOT and existing ORM/UI/live database/reporting checks remain required. Diagnostic artifact: [f21-browser-aot-true](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52747686615/artifacts/18239672219). No package version change and no claim of full browser AOT support.

## Follow-up — full browser AOT deferred

The active browser matrix contains only `aot: 'false'`. Keep the dormant full AOT publish options, object-compilation assertion and diagnostic artifact step available for reactivation. Resolve the LLVM 19.1.0 `System.Drawing.Managed.dll.bc` reader failure on a future branch; then restore `aot: 'true'` and require both full AOT publishing and actual Chromium execution. Until that succeeds, full WinForms-NT browser AOT remains uncertified. No other test is removed or downgraded.

F21.3.1 validation at [25fd3ed](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52797871540): all five executed deployment jobs passed (three desktop packaged Native AOT/trim jobs, interpreted browser and analyzer audit). The full browser AOT case was not executed.

F21.3.2 changes the packaging of these tests without changing their Core or interpreted-client assertions: the headless and WinForms-NT consolidated distributions replace the former Core/analyzer/UI feed, while full browser AOT remains deferred. The full distribution contains ORM/provider dependencies; a passing generated Core or interpreted client test does not certify execution of those provider modules in AOT or browser environments. See [consolidation](#nuget-distribution-and-migration).

# API contract reference

This is a contract-oriented reference to the current public API, organized by responsibility. The exported developer manual additionally includes a generated source-declaration catalog of public/protected types and members by module, with precise signatures, overloads, XML summaries and source links. This chapter explains the behavioral contracts. Namespaces matter: Core types are in `Passero.Framework.NT`, persistence implementations in `Passero.Framework.NT.Dapper` and `Passero.Framework.NT.EntityFramework`, hybrid composition in `Passero.Framework.NT.Hybrid`, and UI types in `Passero.Framework.NT.Wisej` or `Passero.Framework.NT.WinFormsNT`.

See [the full developer manual](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/Documentation.md). Start with the [runnable walkthrough](#quickstart-and-examples), then the [migration guide](#migration-from-passeroframeworkdev).

## 1. Models, metadata and persistence

| API | Contract |
| --- | --- |
| `[GenerateEntityMetadata]`, `EntityRuntime<T>.GetGenerated()`, `IEntityRuntime<T>`, `IEntityMetadata<T>` | Explicit generated runtime for clone, comparison, validation and mapped member access; opt in on the model; the SourceGenerators analyzer is included in each consolidated distribution. GetGenerated requires registered generated metadata. |
| `EntityRuntime<T>.Resolve()` | Compatibility resolution including reflection fallback; not a blanket trim-safe contract. |
| `DatabaseOptions(Provider, ConnectionString, CommandTimeout)` | Trusted host options; optional `Authorization` and `PersistenceInterceptor`. |
| `IRepositoryFactory.Create<T>()` | Typed repository factory; built-in Dapper, EF and Hybrid factories implement UoW and SQL capabilities. |
| `HybridRepositoryFactory(options, routes, defaultEngine)`; `GetEngine<T>()` | Optional per-model routing copied at construction. Returns native repositories; default is Dapper. One set of trusted options and local database per factory. |
| `IPasseroRepository<T>.QueryAsync(QuerySpec, CancellationToken)` | Detached typed rows, deterministic paging with key ordering. |
| `ApplyAsync(IReadOnlyList<Change<T>>, CancellationToken)` | Atomic batch, no provisional results. |
| `ApplyAndReturnAsync(...)` | Committed values in input order (generated keys/tokens/refresh); caller objects are not mutated by built-in repositories. Custom repositories needing generated values or AOT must implement this explicitly. |
| `IPartialUpdateRepository<T>.ApplyChangedAndReturnAsync(...)` | Atomic changed-column updates returning full committed rows. |
| `ChangeKind`, `Change<T>(Kind, Item, Original)`, `UpdateMode` | Insert/Update/Delete. Supply original committed key and concurrency snapshot for changes/deletes; explicit changed-column mode. |

Sources: [Repository.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs), [DapperRepository.cs](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs), [AOT metadata](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F04.1-AOT.md).

Use scalar POCOs with public parameterless constructors and the common annotation contract: `[Table]`, `[Column]`, `[Key]`, `[NotMapped]`, standard validation, EF `[PrimaryKey]`, `[Precision]`, `[Unicode]`. The public CLR member name is used in bindings/filter/sort; the physical column name is quoted/mapped by the provider. See [shared model annotations and generated columns](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/README.md#shared-model-annotations). Application-assigned keys may be edited with original key matching. Explicit Int32/Int64 identity keys are immutable after commit. Computed fields are refreshed after persistence. Use one supported concurrency token (Int64 version or database-generated binary timestamp), not a datetime timestamp; configure the database accordingly.

The built-in engines and mixed Hybrid transactions support SQL Server, Oracle, MySQL, PostgreSQL and SQLite. See [F21.3.1 Hybrid ORM](#hybrid-orm). A standalone repository Apply or UoW is a transaction. ORM runtime reflection and provider-specific SQL semantics are not interchangeable with Native AOT certification.

## 2. ViewModel and edit lifecycle

[`ViewModel<T>` source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs).

| Member | Contract |
| --- | --- |
| `new ViewModel<T>(repository[, metadata])` | One editor owns its current buffer, borrows the repository. Explicit metadata is preferred on generated paths. |
| `LoadAsync(query?, ct)`, `ReloadAsync(ct)`, `CurrentQuery` | Asynchronous query load/reload, replace committed rows only on successful read. No-argument load uses the current query. |
| `ModelItem`, `ModelItemShadow` | Current mutable edit buffer; independent clone of committed original, null for New. |
| `ModelItems`, `GetModelItems(offset,count)`, `GetModelItem(position)` | Detached snapshots by default; live working row objects in explicit collection editing mode. |
| `ModelItemsShadow`, `GetModelItemsShadow(offset,count)`, `GetCommittedModelItem(position)`, `CommittedCount` | Detached committed originals and committed count, even while collection editing. |
| `BeginCollectionEdit()`, `EndCollectionEdit()`, `SaveCollectionAsync(ct)` | Opt into native deferred collection editing; atomic mixed insert/update/delete; exit only when clean. |
| `UndoCollectionRow(position)`, `RestoreCollectionRow(originalPosition)`, `UndoCollectionChanges()` | Undo a working row, restore a staged deletion by committed position, or discard the full collection. |
| `NotifyCollectionEdited()`, `GetCollectionValidationErrors()`, `CollectionRowsChanged` | Working edit notification, per-row validation, and working structure/buffer change event. See [F21.3.3](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.3.3-Collection-Editing.md). |
| `Position`, `Count`, `HasCurrent`, `RowsRevision` | Zero-based committed-row currency; -1 for no committed position/New. Revision identifies the displayed row snapshot. |
| `AddNew()`, `InitializingNewItem` | Fresh instance, blank/default values, optional synchronous trusted initialization before publication. No DB insert until Save. |
| `BeginEdit()`, `NotifyEdited()`, `EditCurrent(expectedItem, edit)` | Explicit edit, notifications for plain POCOs; atomically stage authorized lookup/multi-field mappings against the still-current buffer. |
| `ValidateCurrent()`, `HasErrors`, `GetErrors`, `GetModelErrors` | DataAnnotations/member and model validation. UI conversion errors are a separate layer. |
| `SaveAsync(ct)`, `DeleteAsync(ct)`, `Undo()` | Explicit write or discard. Save publishes committed values only; delete requires clean current state. Undo restores committed snapshot, cancels New without a write. |
| `MoveAt(index)`, `MoveFirst/Last/Next/Previous()` | Navigate committed rows; resolve dirty edits before movement. |
| `CreateBatchEdit(position)`, `SaveBatchAsync(edits,ct)` | Independent Original/Item; atomic changed-column update through IPartialUpdateRepository. Reject stale or duplicate positions. |
| `CanExecute(ViewModelCommand)`, `ExecuteAsync(command,ct)` | Advisory command capability and dispatch; not authentication/authorization. |
| `State`, `IsDirty`, `AddNewState`, `IsBusy`, `ChangedMembers` | Editor/operation state for enablement. |
| `TransitionRequested`, `TransitionFinished`, `ValidationStarted/Completed`, `RowsChanged`, `CommandsChanged` | Veto, actual terminal outcome and notification events. Do not dispatch reentrant operations from event handlers. |
| `LastOutcome`, `LastOperationError`, `LastObserverError`, `WasOperationCanceled` | Inspect after an operation; a normal return is not proof of commit (e.g. veto). |
| `CancelOperation()`, `RequiresReconciliation`, `ReconcileAsync(ct)` | Request cooperative cancel; reconcile uncertain/committed-unpublished state explicitly. Never blindly retry a write. |
| `DisposeAsync()` | Await cancellation/terminal work and detach subscribers; never call nonexistent synchronous Dispose. Repository is borrowed. |

Prefer the returned result: `Outcome == OperationOutcome.Succeeded` for reads and `IsCommitted && Success` for completed writes. A successful warning can be a no-op; `IsCommitted` alone can also mean committed but unpublished. Veto may return normally; a known commit survives observer errors. A failed or canceled write before commit preserves edit/Shadow. If a commit response is uncertain or publication fails after commit, verify the record against authoritative data and reconcile rather than resubmitting. A VM is single-context, not thread safe. See [F13 lifecycle](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F13-Lifecycle.md), [batch updates](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F06-BatchUpdate.md) and [walkthrough source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/samples/Passero.Framework.NT.Walkthrough/Program.cs).

## 3. Query, QBE, exact lookup and read-only SQL

| API | Contract |
| --- | --- |
| `QuerySpec(Offset, Limit, Filters, Sorts, Match)`, `Filter`, `Sort` | Typed CLR-member criteria; offset/limit and deterministic sort (keys appended as tie-breakers). |
| `Criterion.Where/All/Any/In/Between/Contains/... ` | Structured nested operators; use literals and correct CLR value types, not SQL fragments. |
| `QueryBuilder<T>.Where/OrderBy/Page/Seek/Build` | Construct immutable query snapshots; keyset paging does not use offset. |
| `QueryBuilder<T>.Cursor(last, query, metadata)` | Continuation key matching effective sorts; preserve the same query/order for subsequent pages. |
| `QueryCompiler<T>.ForEntity(query, metadata)` | Validate/lower typed query without new reflection-based discovery. |
| `QbeField<T>`, `QbeInput`, `QbeGroupInput`, `QbeQuery<T>.ForEntity(metadata,...)` | Registered fields, operators, value types and optional lookup captions; Build/BuildTree parse and validate input. Query limits 1–1000; fixed criteria AND user criteria. |
| `QbeSession<T>(definition, repository, target?, flushEditors?, canApply?)` | Preview from the same repository as optional target; preview does not edit target. |
| `PreviewAsync(query,ct)`, `SelectRows(preview,positions,mode)`, `ApplyAsync(query,ct)` | Select only latest authorized preview; Apply loads the clean compatible target; no implicit persistence or target replacement. |
| `RecordLookup<T>.FindAsync(property,value,ct)` / compound filters | Exact typed equality; empty/not found/found/ambiguous; not a free-text query. |
| `SqlQuerySpec(commandText, parameters?, commandTimeout?)`, `SqlQueryParameter`, `ISqlQueryRepository<T>.QuerySqlAsync` | Trusted parameterized read-only SELECT; typed projection, no SQL assembled from UI text. |
| `ISqlQueryRepositoryFactory.CreateSqlQuery<T>()`, `ViewModel.LoadSqlAsync` | Read arbitrary projections via repository; full compatible mapped row only in VM, read-only state. `ReloadAsync` retains SQL context. |
| `QbeQuery<T>.ForProjection`, `QueryBuilder.Compose` | Compose structured conditions on approved SQL projection with explicit unique ordering. Protected repositories may reject unapproved composed instances. |

Sources: [QueryBuilder](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs), [QbeQuery](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs), [RecordLookup](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs), [SqlQuery](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs). See [QBE](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F11-QBEForm.md) for culture/JSON/presets. UI fixed scope is not trusted authorization.

## 4. Units of Work, sessions, authorization

| API | Contract |
| --- | --- |
| `IUnitOfWorkFactory.CreateUnitOfWork()`, `UnitOfWork.Enqueue<T>(changes)` | Single-use ordered transaction; enqueue detached values from one unit. |
| `EnqueueDependent<TParent,TChild>(parent,parentIndex,changes,bindings)` | Map complete earlier committed-in-transaction parent key into child before validation/write; forward dependency only. |
| `ForeignKeyBinding(ParentKey,ChildMember)` | CLR member-to-member mapping; explicit, not inferred from navigation properties. |
| `CommitAsync(ct)`, `Rollback()`, `State`, `Failure`, `DisposeAsync()` | Explicit commit/rollback with cancellation before boundary; unknown outcome needs reconciliation. |
| `HybridRepositoryFactory.CreateUnitOfWork()` | Ordered per-model Dapper/EF writes on one EF-owned relational connection/transaction; one commit, shared authorization recheck. Ordinary standalone Save/Apply calls are independent transactions. |
| `UnitOfWorkResult<T>.IsCommitted/Values` | Results only after entire transaction succeeds; detached clones. No implicit synchronization with any VM. |
| `PasseroSessionContext(sessionId,subjectId?,tenantId?)` | Trusted correlation context, not login or auto-tenant filter. |
| `PasseroSession(context,factory)` | Owns factory-created repository/editor/UoW resources, borrows factory. |
| `CreateRepository<T>()`, `CreateSqlQuery<T>()`, `CreateViewModel<T>(metadata)`, `CreateViewModel<T,TViewModel>(create)`, `CreateUnitOfWork()` | Fresh scoped resources with capability checks; keep one UI session per scope. Dispose session asynchronously, outside notifications, without blocking the UI thread. |
| `AddPasseroSession(...).AddPasseroViewModel<T>()` | Optional scoped factory/context/session and transient editors through Microsoft DI; use async DI scopes. |
| `IPersistenceInterceptor` / `DatabaseOptions.PersistenceInterceptor` | Trusted before-write, validation, before-commit and terminal integration; hooks not alternative authorization. |
| `DataAuthorization(context,policy)` / `IDataAuthorizationPolicy` | Opt-in deny by default, operation/member rules and mandatory integral equality row scopes in built-in repository/UoW. Null Authorization is unprotected compatibility mode. |
| `MasterDetailCoordinator<TMaster,TDetail>` | Scoped relationship, dirty/busy guards, complete key mapping, `RefreshAsync`, `IsSynchronized`, async caller-owned sequencing and disposal. No automatic multi-model save/cascade. |

Sources: [UnitOfWork](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs), [Session](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs), [MasterDetailCoordinator](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs). See [F07](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F07-UnitOfWork.md), [F08](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F08-MasterDetail.md), [F14 DI/sessions](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F14-Sessions.md), [F16 security](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F16-Security.md), [F19.2.2](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.2-MVVM-contracts.md). Do not expose unprotected database factories/DbContexts or unapproved SQL to clients. A custom repository must enforce its own trust boundary.

## 5. Wisej.NET and WinForms-NT

Use one platform adapter per host; matching type names do not make platform controls interchangeable. Static UI controls and layouts live in the platform's designer partial; initialize runtime VM, adapters, and database access after construction. Hosts own UI context and edit scopes.

| API | Contract |
| --- | --- |
| `BindingAdapter<T>(vm, formBindingSource)`, `EndEdit()` | Current editor only, one-item list replaced when the buffer changes. Never share source with committed grid. |
| `CommittedRowsBinding<T>(vm, gridBindingSource)`, `Revision`, `SelectPosition(position,revision)` | Independent display snapshots, revision-safe selection. Keep source read-only and in VM order. |
| `DirectBindingAdapter<T>.Bind/BindValidated/ReadControls/WriteControls` | Typed delegates, staged reads and explicit empty values. User callbacks stay on owner context. |
| `ValidationAdapter<T>.BindMember/BindSummary/BindModel`, `ReadConverted`, `HasConversionErrors` | Present model and conversion errors, reject invalid editor input. |
| `DataNavigator<T>(vm, source)` or `(vm, flushEditors, discardEditors)` | Single-VM CRUD/navigation controller. `Connect` binds caller-owned buttons; `MarkEditorPending` for deferred user input. |
| `ExecuteWithResultAsync(NavigationAction,ct)`, `NavigatorResult` | Explicit disposition, actual terminal outcome, optional error. Undo discards editor input; Refresh preserves query. |
| `DataNavigator` (non-generic) | Registry of heterogeneous VM contexts; `AddViewModel`, `AddValidatedViewModel`, `SetActiveViewModel`, `ActiveViewModel`, `ActiveDataNavigatorViewModel`. Explicitly activate master first. |
| `SelectPositionAsync`, `ConfigureAfterDispatch` | Revision-safe routing to the displayed registration; awaited host follow-up (e.g. scope refresh) outside VM notifications. |
| `DataNavigatorBar<T>` / `DataNavigatorBar` | Runtime controls exposing Navigator; optional guarded host Find/Print/Close actions. |
| `QBEForm<T>(session)` / `(session,selectionMode)` | Native field grid/query builder; Search, Apply or AcceptSelection are distinct. `AcceptedSelection` gives selected rows, not a save operation. |
| `SetFilter`, `SetCondition`, `SearchAsync`, `BuildQuery`, `SaveGridRules/LoadGridRules`, `ExportResults` | Typed registered-field input, preset round-trip and export of authorized preview rows. |
| `QbeReport<T>`, `QbeReportDataSet.Create`, `IQbeReportRenderer`, `QbeReportOutput` | Core report orchestration with typed datasets and explicit renderer; read-only. |
| `QBEReport<T>(report,presenter)`, `SetSorts`, `PreviewAsync`, `RenderAsync`, `IQbeReportPresenter`, `QBEReportManager.Register` | Report selection, scoped search, preview/export and platform presentation. Renderer/template/presenter lifetime belongs to host. |

Sources: [DataNavigator generic](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs), [multi-VM navigator](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs), [DataNavigatorBar](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs), [BindingAdapter](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs), [CommittedRowsBinding](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs), [DirectBindingAdapter](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs), [ValidationAdapter](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs), [QBEForm](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs), [Core report](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs), [QBEReport UI](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs). See [binding](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F09-Binding.md), [navigator](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F10-DataNavigator.md), [validation](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F15-Validation.md), [QBEReport](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F12-QBEReport.md), [real PasseroDemo use cases](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F19.2.6-PasseroDemo-QBE-Reporting.md).

Dispose native bindings and grid attachments before adapters, then the navigator/coordinator and owned session when controls close. Do not start overlapping/reentrant operations or silently save/discard dirty editors. Browser UI uses an appropriate remote repository for actual data access, not DB connection secrets. Core session/typed binding supports the documented interpreted browser smoke; full browser AOT remains a [known limitation](#deployment-and-compatibility).

## 6. Verification and compatibility

The examples are linked to source, not a duplicated script that can drift. F21.3 adds a compiled SQLite walkthrough for both ORMs to the three-OS solution CI. Existing provider, UI and deployment tests remain distinct. API/version unchanged; F21.3 validated on [CI at `fb14251`](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52791283880): all six walkthrough executions passed on Linux, Windows and macOS (both ORMs). Overall 12/13 workflows and 71/72 jobs passed; the only failure is the previously accepted full WinForms-NT browser AOT LLVM error. No new compatibility claim.


F21.3.1 adds optional Hybrid factory composition without changing existing ORM, Core, DI or UI contracts. Validated at [`25fd3ed`](https://github.com/gdelgiovine/PasseroFramework-NT/commit/25fd3ed949f6c848db43585f8ad38b7253bd30ac): **13/13 workflows and 85/85 jobs passed**. The previously failing full browser AOT case was excluded from execution by the maintainer, not counted as passed. See [the full validation matrix](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.3.1-Hybrid-ORM.md#demonstration-and-verification).

## Unified execution results

ExecutionResult and ExecutionResult<T> provide immutable metadata and typed values. RepositoryExecutionResults adds result extensions; IExecutionResultRepository<T> exposes native transaction metadata. ViewModel<T>, UnitOfWork and NavigatorResult expose LastExecutionResult or ExecutionResult snapshots and result-based methods.

| Result API | Return and contract |
| --- | --- |
| `QueryWithResultAsync`, `QuerySqlWithResultAsync` | `ExecutionResult<IReadOnlyList<T>>`; inspect `Success` and `HasValue` before `Value`. Empty is a valid result. |
| `ApplyWithResultAsync` | `ExecutionResult`; inspect persistence outcome including cleanup warnings. |
| `ApplyAndReturnWithResultAsync`, `ApplyChangedWithResultAsync` | `ExecutionResult<IReadOnlyList<T>>`; committed values only on successful writes; no provisional payload. |
| `LoadWithResultAsync`, `LoadSqlWithResultAsync`, `ReloadWithResultAsync`, `ReconcileWithResultAsync` | `ExecutionResult`; read/recovery transition outcome. |
| `SaveWithResultAsync`, `DeleteWithResultAsync`, `ExecuteWithResultAsync` (ViewModel) | `ExecutionResult`; local transition, no-op, commit or failure. |
| `SaveBatchWithResultAsync`, `SaveCollectionWithResultAsync` | `ExecutionResult<int>`; count is meaningful only with `HasValue`, including zero. |
| `CommitWithResultAsync` | `ExecutionResult`; consume committed handles only after known commit, never re-use the unit. |
| `ExecuteWithResultAsync` (navigator), `SelectPositionAsync` | `NavigatorResult`, use `.ExecutionResult` plus disposition. Single-context navigator also exposes `ExecuteWithExecutionResultAsync`, `SelectPositionWithExecutionResultAsync`. |
| `LastExecutionResult`, `TransitionFinishedEventArgs.ExecutionResult` | Terminal snapshot, not per-call preflight rejection; no new binding event. |
| `ThrowIfFailed()` | Opt back into exception-based control flow, preserves original exception; warning does not throw. |

 See the [Unified Execution Result contract](#unified-execution-result) for precise outcomes, cancellation and compatibility.

## QBE result completion

QbeResultMode, QbePropertyMapping<TSource,TTarget>, QbeTargetMapping<TSource,TTarget>, QbeResultTarget<T>, QbeResult<T> and QbeSession<T>.CompleteResultAsync provide seven explicit result modes with typed destination mapping, cancellation and ExecutionResult. See [QBE result modes](#qbeform-result-modes-and-target-mapping).

## F22.1 — Task-oriented reference for RAD and optional integrations

The generated catalog remains the declaration reference for its configured source modules. The following curated index covers commonly used advanced and optional contracts, including modules outside that catalog. Links point to the exact runtime baseline; the listed members are not exhaustive signatures, so use the implementation for overload parameters, types and optional values.

| Type / contract | Entry points and properties | Contract and lifecycle |
| --- | --- | --- |
| [FormScaffolder](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Core/FormScaffolder.cs) | Generate&lt;T&gt;(ScaffoldOptions, IEntityMetadata&lt;T&gt;?); FormScaffold.Files, Warnings, WriteNewFiles(directory) | Explicit platform and namespace, deterministic generated files; never overwrite existing files |
| [RadBinding&lt;T&gt;](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Shared.UI/RadBinding.cs) | BindText, BindCheck, BindValue&lt;TValue&gt;, BindControls, BindDesignerControls, RefreshState, WriteControls, Flush, EditorPending, HasPendingEditor, Dispose | Attach to fresh editor; flush staged values before transition; dispose with editor |
| [DbLookUpTextBox](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Shared.UI/DbLookUpTextBox.cs) | ValueMember, DisplayMember, Value, SearchText, DisplayText, ValidLookUp, LookUpOnEdit, ReadOnly, LastResult, Attach, RefreshValueAsync | Typed borrowed repository, exact scoped lookup, key vs display separation; not an implicit Save |
| [TextBoxFramed (desktop)](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs) / [Wisej](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs) | MaxLength, VerticalLineHeight, VerticalLineStep, PenColor, PenSize, PenStyle, AutoFitWidth, RefreshFrameLayout | Native textbox, designer metadata, framing only; Wisej adds ToolSlotWidth |
| [HostIdentity](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Authentication/HostIdentity.cs) | FromAuthenticatedPrincipal(principal, options), SubjectId, TenantId, Issuer, Roles, Groups | Only authenticated trusted principal, immutable snapshot; no raw credential logging |
| [HostAuthorizationScope](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs) | Open, Identity, Context, Authorization, ExpiresUtc, IsActive, Can, Demand, CreateSession, Revoke, Dispose | Host validity and expiration; create a factory carrying authorization; irreversible revocation |
| [IReportOutputPolicy](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs) | ReportOutputAccess, ReportOutputAction (Preview, Export, NativePreview) | Exact action/format decision; does not replace row authorization or recall exported data |
| [BarcodeInterpreter / BarcodeScan](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode/BarcodeScan.cs) | Decode, RawValue, Value, Symbology, ApplicationIdentifiers, Gs1Error, GetAiValue | Portable text decoding; preserve AIM/GS and check error state |
| [Desktop BarcodeReader](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs) | SubmitText, ScanImage, ScanFrame, CaptureAsync, Input, ScanSuccess | Text wedge or pixel source; no successful event for blank frames |
| [Desktop SerialBarcodeReader](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs) | PortName, BaudRate, DataBits, Parity, StopBits, Handshake, IdleMilliseconds, IsConnected, LastError, GetPortNames, Connect/ConnectAsync, Disconnect/DisconnectAsync, ReadScansAsync | Component container and designer; configuration snapshot, exclusive port lease, asynchronous teardown; separate event/stream consumption modes |
| [Wisej SerialBarcodeReader](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs) | IsConnected, DeviceId, OnBarcodeScanned, OnConnect, OnDisconnect, ScanError, Disconnect, Reconnect | Browser-owned device permission; DeviceId is not a server COM name; connect from browser interaction |
| [WisejBarcodeReader](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs) | SubmitText, ScanImage, ScanSuccess, ScanError, Dispose | Wraps existing Wisej BarcodeReader; host-specific capture and cleanup |

Use the [practical guide](#practical-mvvm-guide-from-model-to-view) for executable sources, the [UI chapter](#presentation-development-with-wisejnet-and-winforms-nt) for RAD/designer recipes, and [operations](#performance-observability-and-troubleshooting) for serial and deployment. The [DEV parity register](#residual-dev-utility-control-and-rad-parity) and [final validation](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.9-Final-Validation.md) list excluded and manual-acceptance areas. Standalone optional source modules are not additional consolidated NuGet distributions; consult the package document for the precise contents.

# CI/CD Optimization and Test Deduplication

Baseline: 0.31.0. The validated F21.3.5 pull request #47 (head
`b86c1c247f9a9554710b461080f672b83fe6cfd3`) executed 14 workflows,
86 successful jobs, and 8,265 runner-seconds (137.75 runner-minutes).
The individual run IDs, counts and durations are recorded in
`scripts/ci/f21.3.5-baseline.json`, measured using GitHub Actions job timestamps,
excluding queue time and billing multipliers.

## Validation entry points and scope

`Passero CI quality gate` is the single automatic entry point for pull requests
and pushes to main. It calls the 14 existing suites as reusable workflows.
Individual suites remain available through workflow_dispatch. The independent
video diagnostic workflow remains manual and is never part of regression.

| Event | Mode | Required suites |
| --- | --- | --- |
| PR with source, test, configuration, CI, or unknown changes | full | All 14 |
| PR or main push containing only README.md / docs Markdown changes | docs | Core and documentation |
| Main push with known non-documentation changes | main | The same seven suites previously triggered by main |
| Manual dispatch of Passero CI quality gate | full | All 14, regardless of changed files |
| Unknown diff, missing commit, Git failure | full | Fail safe, all 14 |

The scope derives from the complete Git diff (PR merge base to head, or push
before to after), not GitHub's limited path filter. Renames expose both paths.
No local test receipt can suppress a cloud test. Unknown paths are not treated
as documentation. A single always-run gate verifies the outcome of every
expected suite and accepts only explicitly selected skips. The full regression
remains mandatory for release acceptance.

The check name exposed to branch protection has changed to **Validation quality
gate**. If required checks were configured for the old individual workflows,
the repository administrator must update those settings to the new always-run
gate. No repository protection settings are changed by this phase.

## Full regression inventory

| Suite | F21.3.5 jobs | F21.3.6 jobs | Preserved cases |
| --- | ---: | ---: | --- |
| .NET 10 CI | 3 | 3 | Full solution, normal and reflection regressions, samples, walkthroughs and bindings on Linux, Windows, macOS |
| LIVE database integration | 4 | 5 | Four server DBMS, Dapper and EF, Hybrid routes; one build and four consumers |
| PasseroDemo LIVE schema and CRUD | 12 | 5 | Four DBMS x three ORMs; one build and one job per DBMS, fresh database for each ORM |
| PasseroDemo WinForms-NT CRUD | 18 | 3 | Three OS x three ORM modes x two reader modes |
| PasseroDemo Wisej CRUD | 12 | 2 | Two OS x three ORM modes x two reader modes; Windows designer build |
| F19 Pubs Wisej runtime | 4 | 2 | Two OS x two ORMs |
| F18 WinForms-NT runtime integration | 6 | 3 | Three OS x two ORMs, RDL |
| F17 Wisej runtime integration | 2 | 1 | Two ORMs x two actual isolated browser sessions, RDL and diagnostics |
| F19.1 Pubs reporting integration | 10 | 5 | Three desktop and two browser OS x two ORMs x two applications, RDL |
| F12 ReportViewerCore-NT source build | 3 | 3 | Both renderers and native Windows PDF |
| F04.1 deployment and benchmarks | 5 | 5 | Native AOT, trimming, Core WASM, analyzer and benchmark gates |
| F21.2 deployment audit | 5 | 5 | Packaged native, interpreted browser and analyzer |
| F21 NuGet packages and consumers | 1 | 1 | Fresh dependency audit, packages and independent consumers |
| Developer documentation | 1 | 1 | Source API catalog and MD/PDF/CHM |
| Scope / quality gate | 0 | 2 | Checked plan and aggregate result |
| **Total** | **86** | **46** | **All previous test variants retained** |

The 40-job reduction (46.51%) is a structural count. The first complete
[optimized PR #48 run](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52929767417)
(commit `12e7171558a500520b76c0c9a98402ef6eef4674`) passed all 46 jobs.
Measured summed runner time was 5,193 seconds (86.55 runner-minutes), down
from 8,265 seconds: a **37.17% reduction** (3,072 seconds saved). This meets
the 25–40% target for this observed run, not a guarantee of future runtimes.
Reproduce with `python3 scripts/ci/compare-runs.py 52929767417`. Grouped cases trade some within-platform
parallelism for reduced startup and compilation. Wall-clock time can differ
from summed runner time.

## Build and isolation

UI variants on a given OS and build-property combination reuse the same
compilation in the same runner, but invoke independent processes and
browser hosts for every case. Failed cases do not suppress later cases when
the build succeeded; each case is a distinct failing or passing Actions step.
The F17 host is explicitly stopped and reaped before starting the next ORM;
diagnostics remain separated by ORM. Designer, RDL-enabled, analyzer, AOT,
package-consumer, and ordinary builds are not interchanged.

Each LIVE suite builds its executable once on Linux and uploads the complete
runtime tree (including native dependencies and SQL fixtures). Consumers on
the same workflow run download it and verify its embedded source SHA against
GITHUB_SHA. The two LIVE suites remain independently dispatchable and therefore
retain separate artifact producers. They use fresh isolated disposable databases
and no build output from another PR, platform, or configuration. PasseroDemo
recreates and verifies its schema for every ORM, even within one provider job.
The `--live-only` entry runs all server-dependent tests; existing `--live`
retains its legacy behaviour, including the provider-independent tests. The
latter remain covered on every OS by the normal and reflection regression suites.
Reflection coverage is not reduced because independence of every case has
not been established.

The shared setup action caches only the NuGet global package folder, keyed by
OS, architecture, build scope and project/dependency file contents. Restore
still resolves dependencies. Package security audits, isolated package feeds,
AOT and deployment builds retain their original cold/independent restore
behaviour. Superseded PR runs are canceled; main and manual release runs are not
canceled in progress.

The full browser WASM AOT exclusion remains unchanged; no production API or
package version is modified. F21.4 is not started by this change.

# Roadmap to 1.0

Baseline 0.31.0: F18.1, F19 and F20.1 integrated with functional CI passing. Execute each phase on a separate branch with regression checks before merge; retain both ORM implementations and both UI adapters. ReportViewerCore-NT remains independent. No automatic video tests.

| Phase | Scope | Status |
| --- | --- | --- |
| F19.1 | Pubs demo reporting and integrated regression | Validated (9/9 workflows, 10/10 reporting jobs) |
| F18.2 | Functional and visual compatibility audit against PasseroFramework.Dev | Runtime validated (9/9 workflows); live visual comparison pending |
| F20.1 | Performance, allocations and large datasets | Validated (9/9 workflows, comparative allocation gates passed) |
| F21.1 | NuGet package and dependency validation | Validated (9/9 workflows, 7 packages, 5 consumers; license metadata review pending) |
| F21.2 | Native AOT, trimming and actual WebAssembly execution audit | Accepted with documented limitation (9/10 workflows, 5/6 deployment jobs; full WinForms-NT browser AOT not certified; interpreted browser and Core AOT/trimming validated; full browser AOT case deferred from CI until LLVM bitcode fix) |
| F21.3 | API documentation, examples and migration guidance | Validated (6/6 walkthrough executions, 12/13 workflows and 71/72 jobs; previously accepted F21.2 browser AOT failure only) |
| F21.3.1 | Hybrid ORM: model routing, shared transaction, demo and tests | Validated (13/13 workflows, 85/85 executed jobs; all five DBMS, 8 packages; full browser AOT deferred) |
| F21.3.2 | Consolidate eight modules into three complete NuGet distributions | Implementation and CI verification |
| F21.3.3 | Collection Editing and Shadow Tracking, editable grid binding | Implementation and CI verification |
| F21.3.4 | Unified Execution Result across repository, ViewModel, UnitOfWork and UI | Implementation and CI verification |
| F21.3.5 | QBEForm result modes, typed target mapping and asynchronous completion | Validated (14/14 workflows, 86/86 jobs; post-merge 7/7, 50/50) |
| F21.3.6 | CI/CD optimization and test deduplication | Validated (14/14 suites, 46/46 jobs; 37.17% measured runner-time reduction) |
| F21.4 | DEV functional/RAD parity, full regression, limitations and release candidate | In progress |
| F21.4.1 | [DEV-to-NT functional and RAD source audit](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.1-Dev-NT-parity.md) | Source review and inventory; runtime parity not certified |
| F21.4.2 | [RAD Binding and Model/DTO Mapping](#rad-binding-and-modeldto-mapping) | Merged; 14 suites, 46/46 jobs passed in PR #50 |
| F21.4.3 | [DbLookUp controls](#dblookup-controls) | Merged; 14 suites, 46/46 jobs passed in PR #51 |
| F21.4.4 | [Navigator, QBE and UI utilities](#navigator-qbe-and-ui-utilities) | Validated; 14 suites, 46/46 jobs passed in PR #52 |
| F21.4.5 | [Library functions and DB schema tools](#library-functions-and-db-schema-tools) | Validated; 14 suites, 46/46 jobs passed in PR #53 |
| F21.4.6 | [Form scaffolding and code generation](#form-scaffolding-and-code-generation) | Validated; 14 suites, 46/46 jobs passed in PR #54 |
| F21.4.7 | [Reporting, UI security and responsive controls](#reporting-ui-security-and-responsive-controls) | Implemented; CI validation pending |
| F21.4.8 | Optional integration work | Main barcode/RAD/authentication ports validated; generic device/media protocols and real-device acceptance excluded or pending |
| F21.4.8.1 | [Barcode Reader and GS1](#barcode-reader-and-gs1) | Reader, GS1 and DEV-style serial integration; CI and hardware/browser acceptance pending |
| F21.4.8.2 | Barcode serial transport and device integration | Barcode transport implemented with F21.4.8.1; general device protocols and real hardware acceptance pending |
| F21.4.8.5 | [DEV authentication and authorization port](#host-authentication-and-authorization) | Validated at `1f5cc08` ([PR #57 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53123488317)); external provider/UI acceptance pending |
| F21.4.8.6 | [DEV TextBoxFramed port](#textboxframed) | Validated at `80daae0` ([PR #58 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53135015882)); visual/designer acceptance pending |
| F21.4.8.7 | [Residual DEV utility, control and RAD parity](#residual-dev-utility-control-and-rad-parity) | Validated at `0cfd080`: [PR #59 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53185391618) completed successfully (30/30 jobs inspected), including Linux, Windows, macOS, Core/UI regression and packaging. Visual/designer acceptance pending |
| F21.4.8.8 | [SerialBarcodeReader Desktop RAD](#serialbarcodereader-desktop-rad) | Component metadata, asynchronous event lifecycle, multi-instance port exclusivity; validated at PR #60 (46/46 jobs); physical/designer acceptance pending |
| F21.4.9 | [Final validation and RC admission](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F21.4.9-Final-Validation.md) | Source audit and pinned full CI evidence complete; manual acceptance and RC authorization pending |
| F21.4.9.1 | DEV differential | Source audit complete, 35 capability decisions |
| F21.4.9.2 | API/MVVM/RAD | Automated pass |
| F21.4.9.3 | UI and controls | Automated pass; visual acceptance pending |
| F21.4.9.4 | Designer and Toolbox | Compile/metadata pass; interactive acceptance pending |
| F21.4.9.5 | Security and sessions | Automated pass; real IdPs/deployment pending |
| F21.4.9.6 | Performance and lifecycle | Automated comparative pass; workload/soak acceptance pending |
| F21.4.9.7 | Platform and DBMS | Automated pass within documented test scope; UI browser AOT excluded |
| F21.4.9.8 | NuGet and consumers | Automated pass; license metadata review pending |
| F21.4.9.9 | Release candidate | 0.31.0 candidate baseline; version/tag/publish not authorized |
| F22.1 | [Consolidated technical, API and practical MD/PDF/CHM manual](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/Documentation.md) | Validated at `9f6f754`: [PR #62 docs-only quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53281910626) passed all six executed jobs (12 intentional skips), including Linux, Windows, macOS, MD/PDF/CHM export, PDF content validation and artifact upload. |
| F22.1.1 | Architecture, ownership and extension points | Documented |
| F22.1.2 | Models, persistence and Hybrid | Documented |
| F22.1.3 | Editing and transactions | Documented |
| F22.1.4 | Queries and QBE | Documented |
| F22.1.5 | Dual-platform RAD, controls and designer | Documented |
| F22.1.6 | Authentication, authorization and sessions | Documented |
| F22.1.7 | Reporting and output authorization | Documented |
| F22.1.8 | Pubs and PasseroDemo laboratories | Documented |
| F22.1.9 | Barcode, migration, deployment and integrated API/practical reference | Documented |
| F22.1.10 | [ExecutionResult adoption and documentation consistency](#unified-execution-result) | Result-first application samples and manual; PR #63 merged at `5604ed5`, [main gate passed](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53289458059), manual published at `aa9072d` |
| F22.1.11 | [Provider-independent AI development context](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/DEVELOPMENT-CONTEXT.md) | F22.1.11.1–.7: shared policy, Copilot adapter, context, decisions, handoff, scoped prompts and verification; [Full PR #64 gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53325898346) passed 46/46 jobs at `8737133`; [final gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53327314300) passed 46/46, merged `a4dcf7c`; [main gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53328079471) passed 19/19, manual synchronized; runtime unchanged |
| F22.1.12 | [Wisej.NET development and designer fix](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/docs/F22.1.12-Wisej-Development-Designer.md) | Portable-first target order, local Development profiles, design-time configuration and regression tests; CI pending; interactive Visual Studio acceptance pending |
| 1.0.0 | Stable release after acceptance | Planned |

# Source API catalog

This reference is generated from the checked-out C# source using the .NET SDK's Roslyn parser. It includes declared public and protected types and members (including interface members, overloads, enum values, record declarations and public/protected accessors) by source module, with source line links and XML summaries where present. It omits inherited or compiler-synthesized members (a positional record's parameters are included in its type declaration), private/internal declarations, explicit interface implementations, external binaries and generated consumer-specific code. This is a source contract catalog, not a reflection-based binary ABI or a promise of API availability in every TFM. Optional report adapters are source-only projects. Each entry links to its exact declaration.

Repository revision: [aaba838b0f238a915135298edf51dd7e2697d971](https://github.com/gdelgiovine/PasseroFramework-NT/tree/aaba838b0f238a915135298edf51dd7e2697d971).

## Passero.Framework.NT.Authentication

### ` Passero.Framework.NT.Authentication.AccessControlDefaultDefinition `

` public sealed class AccessControlDefaultDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1379)

Default ACL applied to resources matching ResourcePattern. All matching defaults are merged (most specific first) and evaluated with deny-overrides semantics: a more specific default can add Allow or Deny rules but cannot revoke an Allow granted by a broader default, because Allow rules are additive. Use AccessControlExceptionDefinition to restrict a single resource.

- ` public SecurityScope Scope { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1381)
- ` public string ResourcePattern { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1383)
- ` public List<AccessControlRuleDefinition> Rules { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1385)

### ` Passero.Framework.NT.Authentication.AccessControlEffect `

` public enum AccessControlEffect `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L97)

- ` Allow = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L99)
- ` Deny = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L100)

### ` Passero.Framework.NT.Authentication.AccessControlEntry `

` public sealed class AccessControlEntry `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L103)

- ` public AccessControlEntry( string principalId, SecurityScope scope, string resourceId, AccessPermission permissions, AccessControlEffect effect); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L106)
- ` public string PrincipalId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L145)
- ` public SecurityScope Scope { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L147)
- ` public string ResourceId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L149)
- ` public AccessPermission Permissions { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L151)
- ` public AccessControlEffect Effect { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L153)

### ` Passero.Framework.NT.Authentication.AccessControlEntryDefinition `

` public sealed class AccessControlEntryDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1303)

- ` public string PrincipalId { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1305)
- ` public SecurityScope Scope { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1307)
- ` public string ResourceId { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1309)
- ` public AccessPermission Permissions { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1311)
- ` public AccessControlEffect Effect { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1313)
- ` public AccessControlEntry ToAccessControlEntry(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1315)
- ` public static AccessControlEntryDefinition FromAccessControlEntry(AccessControlEntry entry); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1320)

### ` Passero.Framework.NT.Authentication.AccessControlExceptionDefinition `

` public sealed class AccessControlExceptionDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1393)

Explicit ACL for a single resource. Rules are merged with any explicit entry defined for the same scope/resource and, when InheritDefaults is true, with the matching defaults; Deny always overrides Allow.

- ` public SecurityScope Scope { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1395)
- ` public string ResourceId { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1397)
- ` public bool InheritDefaults { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1399)
- ` public List<AccessControlRuleDefinition> Rules { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1401)

### ` Passero.Framework.NT.Authentication.AccessControlList `

` public sealed class AccessControlList `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L156)

- ` public IReadOnlyList<AccessControlEntry> Entries { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L164)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L173)
- ` public void Add(AccessControlEntry entry); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L182)
- ` public bool Remove(AccessControlEntry entry); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L193)
- ` public bool IsAllowed( IEnumerable<string> effectivePrincipalIds, SecurityScope scope, string resourceId, AccessPermission requestedPermissions); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L204)

### ` Passero.Framework.NT.Authentication.AccessControlListDocument `

` public sealed class AccessControlListDocument `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1336)

- ` public const int CurrentSchemaVersion = 2; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1338)
- ` public int SchemaVersion { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1340)
- ` public List<AccessControlEntryDefinition> Entries { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1342)
- ` public List<AccessControlDefaultDefinition> Defaults { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1344)
- ` public List<AccessControlExceptionDefinition> Exceptions { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1346)

### ` Passero.Framework.NT.Authentication.AccessControlRuleDefinition `

` public sealed class AccessControlRuleDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1349)

- ` public string PrincipalId { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1351)
- ` public AccessPermission Permissions { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1353)
- ` public AccessControlEffect Effect { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1355)
- ` public IEnumerable<string> GetPrincipalIds(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1357)

### ` Passero.Framework.NT.Authentication.AccessControlSecurityService `

` public sealed class AccessControlSecurityService : ISecurityService `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1831)

- ` public AccessControlSecurityService( ISecurityPrincipalProvider principalProvider, IAccessControlListProvider accessControlListProvider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1836)
- ` public bool IsEnabled { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1844)
- ` public bool IsAllowed(SecurityScope scope, string resourceId, AccessPermission requestedPermissions); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1846)

### ` Passero.Framework.NT.Authentication.AccessPermission `

` public enum AccessPermission `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L85)

- ` None = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L88)
- ` Read = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L89)
- ` Execute = 2 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L90)
- ` Write = 4 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L91)
- ` Insert = 8 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L92)
- ` Delete = 16 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L93)
- ` FullControl = Read | Execute | Write | Insert | Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L94)

### ` Passero.Framework.NT.Authentication.AuthenticatedSecurityIdentity `

` public sealed class AuthenticatedSecurityIdentity `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L347)

- ` public AuthenticatedSecurityIdentity(string userName, string authenticationType); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L349)
- ` public string UserName { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L360)
- ` public string AuthenticationType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L362)
- ` public bool IsAuthenticated { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L364)

### ` Passero.Framework.NT.Authentication.AuthenticationBuiltinIds `

` public static class AuthenticationBuiltinIds `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L22)

- ` public const string AdministratorUser = "Administrator"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L24)
- ` public const string GuestUser = "Guest"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L25)
- ` public const string AdministratorRole = "role:administrator"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L26)
- ` public const string AuthenticatedRole = "role:authenticated"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L27)
- ` public const string AnonymousRole = "role:anonymous"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L28)
- ` public const string AdministratorsGroup = "group:administrators"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L29)
- ` public const string GuestsGroup = "group:guests"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L30)
- ` public const string UsersGroup = "group:users"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L31)

### ` Passero.Framework.NT.Authentication.AuthenticationUserInfo `

` public sealed class AuthenticationUserInfo `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L332)

- ` public string UserName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L334)
- ` public IReadOnlyList<string> Roles { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L336)
- ` public IReadOnlyList<string> Groups { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L338)
- ` public bool Enabled { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L340)
- ` public bool Lockout { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L342)
- ` public bool IsBuiltIn { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L344)

### ` Passero.Framework.NT.Authentication.AuthorizedAuthenticationUserStore `

` public sealed class AuthorizedAuthenticationUserStore(IAuthenticationUserStore store, HostAuthorizationScope scope, string permission = "security.admin") `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L146)

Administration facade; UI must never receive the raw trusted store. Every read and mutation is permission-checked even if the UI is bypassed.

- ` public IReadOnlyList<AuthenticationUserInfo> GetUsers(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L150)
- ` public AuthenticationUserInfo? GetUser(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L151)
- ` public IReadOnlyList<SecurityRoleDefinition> GetRoles(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L152)
- ` public IReadOnlyList<SecurityGroupDefinition> GetGroups(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L153)
- ` public void SaveUser(AuthenticationUserInfo user); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L154)
- ` public void SetUserStatus(string id,bool enabled,bool locked); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L155)
- ` public void SetUserRoles(string id,IEnumerable<string> roles); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L156)
- ` public void SetUserGroups(string id,IEnumerable<string> groups); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L157)
- ` public void SetUserPassword(string id,string password); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L158)
- ` public bool DeleteUser(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L159)
- ` public void SaveRole(SecurityRoleDefinition role); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L160)
- ` public bool DeleteRole(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L161)
- ` public void SaveGroup(SecurityGroupDefinition group); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L162)
- ` public bool DeleteGroup(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L163)

### ` Passero.Framework.NT.Authentication.ClaimsSecurityPrincipalProvider `

` public sealed class ClaimsSecurityPrincipalProvider(HostIdentity identity) : ISecurityPrincipalProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L5)

- ` public IEnumerable<string> GetEffectivePrincipalIds(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L7)

### ` Passero.Framework.NT.Authentication.DevAclAccessPolicy `

` public sealed class DevAclAccessPolicy : IHostAccessPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L70)

One trusted issuer and optional tenant per ACL policy. No cross-issuer username linking. DEV deny-overrides ACLs authorize; only explicit NT grants determine visible rows and members.

- ` public DevAclAccessPolicy(JsonAccessControlListProvider acl, string issuer, IEnumerable<DevPermissionRule> permissions, IEnumerable<DevDataRule> dataRules, IEnumerable<DevSqlRule>? sqlRules = null, string? tenantId = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L79)
- ` public bool AllowsPermission(HostIdentity identity, string permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L121)
- ` public DataGrant? GetGrant(HostIdentity identity, Type model, DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L124)
- ` public IReadOnlyList<SqlQuerySpec> GetApprovedSql(HostIdentity identity, Type projection); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L139)

### ` Passero.Framework.NT.Authentication.DevDataRule `

` public sealed record DevDataRule(Type Model, DataOperation Operation, Func<HostIdentity,DataGrant?> Grant, string? ModelResourceId = null, string? RepositoryResourceId = null, string? ViewModelResourceId = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L63)

Explicit row/field filter remains mandatory even if the DEV ACL allows the operation. Supply DEV resource identifiers if the NT type names differ during migration.


### ` Passero.Framework.NT.Authentication.DevPermissionRule `

` public sealed record DevPermissionRule(string Permission, SecurityScope Scope, string ResourceId, AccessPermission Access = AccessPermission.Execute) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L58)

DEV ACL scope and resource mapped to a named UI/application permission.


### ` Passero.Framework.NT.Authentication.DevSqlRule `

` public sealed record DevSqlRule(Type Projection, string Permission, Func<HostIdentity,IReadOnlyList<SqlQuerySpec>> Queries) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L66)


### ` Passero.Framework.NT.Authentication.DisabledSecurityService `

` public sealed class DisabledSecurityService : ISecurityService `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1805)

- ` public static readonly DisabledSecurityService Instance; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1807)
- ` public bool IsEnabled { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1813)
- ` public bool IsAllowed(SecurityScope scope, string resourceId, AccessPermission requestedPermissions); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1815)

### ` Passero.Framework.NT.Authentication.HostAuthorizationScope `

` public sealed class HostAuthorizationScope : IDataAuthorizationPolicy, IDisposable `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L8)

One immutable subject/tenant session with an absolute expiration and mandatory trusted host revalidation. Dispose/revoke on logout, identity switch or window lifetime end. The callback must be thread-safe and use server-owned identity state, not an ambient HTTP context.

- ` public HostIdentity Identity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L27)
- ` public PasseroSessionContext Context { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L28)
- ` public DataAuthorization Authorization { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L29)
- ` public DateTimeOffset ExpiresUtc { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L30)
- ` public static HostAuthorizationScope Open(ClaimsPrincipal trustedPrincipal, IHostAccessPolicy policy, DateTimeOffset expiresUtc, Func<HostIdentity,bool> isCurrent, HostIdentityOptions? options = null, TimeProvider? clock = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L32)
- ` public bool IsActive { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L46). Failure, expiry or revocation permanently invalidates this scope. Open a new authenticated scope after sign-in or permission changes; no implicit reactivation.
- ` public void Revoke(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L62)
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L63)
- ` public bool Can(string permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L65)
- ` public void Demand(string permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L72)
- ` public PasseroSession CreateSession(Func<DataAuthorization,IRepositoryFactory> createFactory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAuthorizationScope.cs#L101). The host owns the factory and this scope; the returned session owns its editors/repositories. Use a fresh authorization-bound factory. Revocation does not automatically close UI or erase delivered data.

### ` Passero.Framework.NT.Authentication.HostDataRule `

` public sealed record HostDataRule(Type Model, DataOperation Operation, string Permission, Func<HostIdentity,DataGrant?> Grant) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L55)

One unambiguous grant for a mapped model and operation, only after an explicit permission. The grant delegate must enforce any mandatory tenant / ownership row scope.


### ` Passero.Framework.NT.Authentication.HostIdentity `

` public sealed class HostIdentity `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L12)

Immutable copy of one authenticated identity; no retained principal, token or ambient context.

- ` public string SubjectId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L20)
- ` public string? TenantId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L21)
- ` public string Issuer { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L22)
- ` public string AuthenticationType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L23)
- ` public IReadOnlyList<string> Roles { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L24)
- ` public IReadOnlyList<string> Groups { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L25)
- ` public static HostIdentity FromAuthenticatedPrincipal(ClaimsPrincipal principal, HostIdentityOptions? options = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L27)
- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L79)

### ` Passero.Framework.NT.Authentication.HostIdentityOptions `

` public sealed record HostIdentityOptions(string SubjectClaimType = ClaimTypes.NameIdentifier, string? TenantClaimType = null, string? GroupClaimType = null, string? RequiredIssuer = null, string? RoleClaimType = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostIdentity.cs#L7)

Claim mappings for a principal already authenticated by a trusted host. A configured tenant is mandatory. Never pass a principal constructed from a client payload.


### ` Passero.Framework.NT.Authentication.HostPrincipalKind `

` public enum HostPrincipalKind `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L3)

- ` User ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L3)
- ` Role ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L3)
- ` Group ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L3)

### ` Passero.Framework.NT.Authentication.HostSqlRule `

` public sealed record HostSqlRule(Type Projection, string Permission, Func<HostIdentity,IReadOnlyList<SqlQuerySpec>> ApprovedQueries) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L59)

Trusted host returns final, already scoped query objects, never caller supplied SQL.


### ` Passero.Framework.NT.Authentication.IAccessControlListProvider `

` public interface IAccessControlListProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1298)

- ` AccessControlList GetAccessControlList(SecurityScope scope, string resourceId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1300)

### ` Passero.Framework.NT.Authentication.IAuthenticationUserStore `

` public interface IAuthenticationUserStore : ILocalAuthenticationProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L377)

- ` IReadOnlyList<AuthenticationUserInfo> GetUsers(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L379)
- ` AuthenticationUserInfo GetUser(string userName); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L381)
- ` void SaveUser(AuthenticationUserInfo user); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L383)
- ` bool DeleteUser(string userName); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L385)
- ` IReadOnlyList<SecurityRoleDefinition> GetRoles(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L387)
- ` void SaveRole(SecurityRoleDefinition role); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L389)
- ` bool DeleteRole(string roleId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L391)
- ` IReadOnlyList<SecurityGroupDefinition> GetGroups(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L393)
- ` void SaveGroup(SecurityGroupDefinition group); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L395)
- ` bool DeleteGroup(string groupId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L397)
- ` void SetUserStatus(string userName, bool enabled, bool lockout); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L399)
- ` void SetUserRoles(string userName, IEnumerable<string> roleIds); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L401)
- ` void SetUserGroups(string userName, IEnumerable<string> groupIds); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L403)
- ` void SetUserPassword(string userName, string password); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L405)

### ` Passero.Framework.NT.Authentication.IHostAccessPolicy `

` public interface IHostAccessPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L46)

- ` bool AllowsPermission(HostIdentity identity, string permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L48)
- ` DataGrant? GetGrant(HostIdentity identity, Type model, DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L49)
- ` IReadOnlyList<SqlQuerySpec> GetApprovedSql(HostIdentity identity, Type projection); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L50)

### ` Passero.Framework.NT.Authentication.ILocalAuthenticationProvider `

` public interface ILocalAuthenticationProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L372)

- ` AuthenticatedSecurityIdentity Authenticate(string userName, string password); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L374)

### ` Passero.Framework.NT.Authentication.ISecurityPrincipalProvider `

` public interface ISecurityPrincipalProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L275)

- ` IEnumerable<string> GetEffectivePrincipalIds(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L277)

### ` Passero.Framework.NT.Authentication.ISecurityService `

` public interface ISecurityService `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1798)

- ` bool IsEnabled { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1800)
- ` bool IsAllowed(SecurityScope scope, string resourceId, AccessPermission requestedPermissions); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1802)

### ` Passero.Framework.NT.Authentication.JsonAccessControlListProvider `

` public sealed class JsonAccessControlListProvider : IAccessControlListProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1404)

- ` public JsonAccessControlListProvider(string filePath, string currentUserPrincipalId = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1413)
- ` public JsonAccessControlListProvider(string filePath, Func<string> currentUserPrincipalIdProvider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1418)
- ` public string FilePath { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1428)
- ` public string CurrentUserPrincipalId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1430)
- ` public AccessControlList GetAccessControlList(SecurityScope scope, string resourceId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1432)
- ` public AccessControlList GetAccessControlListForPrincipal(SecurityScope scope, string resourceId, string principalId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1435)
- ` public void Reload(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1465)
- ` public static AccessControlListDocument FromEntries(IEnumerable<AccessControlEntry> entries); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1498)
- ` public static AccessControlListDocument FromProvider( IAccessControlListProvider provider, IEnumerable<SecurityScope> scopes, IEnumerable<string> resourceIds); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1510)
- ` public static string Serialize(AccessControlListDocument document); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1536)
- ` public static string Serialize(IEnumerable<AccessControlEntry> entries); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1542)
- ` public static void Save(string filePath, AccessControlListDocument document); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1547)
- ` public static void Save(string filePath, IEnumerable<AccessControlEntry> entries); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1573)
- ` public static void Save(string filePath, IAccessControlListProvider provider, IEnumerable<SecurityScope> scopes, IEnumerable<string> resourceIds); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1578)

### ` Passero.Framework.NT.Authentication.JsonSecurityIdentityDocument `

` public sealed class JsonSecurityIdentityDocument `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L280)

- ` public int SchemaVersion { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L282)
- ` public List<SecurityRoleDefinition> Roles { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L284)
- ` public List<SecurityGroupDefinition> Groups { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L286)
- ` public List<SecurityUserDefinition> Users { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L288)

### ` Passero.Framework.NT.Authentication.JsonSecurityPrincipalProvider `

` public sealed class JsonSecurityPrincipalProvider : ISecurityPrincipalProvider, IAuthenticationUserStore `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L459)

- ` public int MaxFailedAttempts { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L474)
- ` public TimeSpan FailedAttemptsWindow { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L476)
- ` public bool AllowAdminAlias { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L478)
- ` public JsonSecurityPrincipalProvider(string filePath, Func<AuthenticatedSecurityIdentity> currentIdentity = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L480)
- ` public IReadOnlyList<AuthenticationUserInfo> GetUsers(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L490)
- ` public AuthenticationUserInfo GetUser(string userName); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L498)
- ` public void SaveUser(AuthenticationUserInfo user); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L511)
- ` public IReadOnlyList<SecurityGroupDefinition> GetGroups(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L563)
- ` public void SaveGroup(SecurityGroupDefinition group); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L577)
- ` public bool DeleteGroup(string groupId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L612)
- ` public void SetUserStatus(string userName, bool enabled, bool lockout); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L634)
- ` public bool DeleteUser(string userName); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L692)
- ` public IReadOnlyList<SecurityRoleDefinition> GetRoles(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L715)
- ` public void SaveRole(SecurityRoleDefinition role); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L723)
- ` public bool DeleteRole(string roleId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L752)
- ` public AuthenticatedSecurityIdentity Authenticate(string userName, string password); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L828)
- ` public void SetUserPassword(string userName, string password); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L883)
- ` public string FilePath { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L906)
- ` public void Reload(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L908)
- ` public IEnumerable<string> GetEffectivePrincipalIds(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1048)
- ` public HostAuthorizationScope OpenLocal(string userName, string password, string issuer, IHostAccessPolicy policy, DateTimeOffset expiresUtc, string tenantId = null, TimeProvider clock = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1131). Authenticate locally and bind the resulting identity to an expiring NT session. issuer and tenant are server configuration, not login form or request values.
- ` public void SetUserRoles(string userName, IEnumerable<string> roleIds); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1150)
- ` public void SetUserGroups(string userName, IEnumerable<string> groupIds); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1176)
- ` public static void Save(string filePath, JsonSecurityIdentityDocument document); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1203)

### ` Passero.Framework.NT.Authentication.JsonSecurityServiceFactory `

` public static class JsonSecurityServiceFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L36)

- ` public static ISecurityService Create(HostIdentity identity,JsonAccessControlListProvider provider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L48)
- ` public static ISecurityService CreateAnonymous(JsonAccessControlListProvider provider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L53). Optional public UI/resource hints only; no authenticated NT repository scope is created.

### ` Passero.Framework.NT.Authentication.LocalPasswordHasher `

` public static class LocalPasswordHasher `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L408)

- ` public const int DefaultIterations = 600000; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L410)
- ` public static void CreateHash(string password, out string salt, out string passwordHash, int iterations = DefaultIterations); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L414)
- ` public static bool Verify(string password, string salt, string passwordHash, int iterations); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L427)

### ` Passero.Framework.NT.Authentication.ModelAuthorizationPolicy `

` public sealed class ModelAuthorizationPolicy(Type modelType,Type? viewModelType,Func<ISecurityService?> getService) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L23)

Port of DEV&#39;s reusable model authorization contract; absence of a service denies.

- ` public Type ModelType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L25)
- ` public Type? ViewModelType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L26)
- ` public void Demand(AccessPermission permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L27)
- ` public bool Can(AccessPermission permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevAclAccessPolicy.cs#L30)

### ` Passero.Framework.NT.Authentication.PermissionAccessPolicy `

` public sealed class PermissionAccessPolicy : IHostAccessPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L62)

- ` public PermissionAccessPolicy(PermissionCatalog permissions, IEnumerable<HostDataRule> dataRules, IEnumerable<HostSqlRule>? sqlRules = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L68)
- ` public bool AllowsPermission(HostIdentity identity, string permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L94)
- ` public DataGrant? GetGrant(HostIdentity identity, Type model, DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L96)
- ` public IReadOnlyList<SqlQuerySpec> GetApprovedSql(HostIdentity identity, Type projection); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L100)

### ` Passero.Framework.NT.Authentication.PermissionAssignment `

` public sealed record PermissionAssignment(HostPrincipalKind Kind, string Principal, string Permission, string? TenantId = null, string? Issuer = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L7)

Explicit, ordinal permission assignment. Optional tenant / issuer narrow the assignment. No implicit administrator, wildcard, or client-provided permission grant.


### ` Passero.Framework.NT.Authentication.PermissionCatalog `

` public sealed class PermissionCatalog `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L10)

- ` public PermissionCatalog(IEnumerable<PermissionAssignment> assignments); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L14)
- ` public bool Allows(HostIdentity identity, string permission); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/HostAccessPolicy.cs#L29)

### ` Passero.Framework.NT.Authentication.SecurityAuthorization `

` public static class SecurityAuthorization `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1859)

- ` public static void Demand(ISecurityService securityService, SecurityScope scope, string resourceId, AccessPermission requestedPermissions); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1861)
- ` public static void DemandRepositoryOperation( ISecurityService securityService, Type modelType, Type viewModelType, AccessPermission requestedPermissions); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1873)
- ` public static string GetResourceId(Type resourceType); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L1897)

### ` Passero.Framework.NT.Authentication.SecurityGroupDefinition `

` public sealed class SecurityGroupDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L300)

- ` public string Id { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L302)
- ` public string Name { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L304)
- ` public List<string> Roles { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L306)
- ` public bool IsBuiltIn { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L308)

### ` Passero.Framework.NT.Authentication.SecurityPrincipal `

` public sealed class SecurityPrincipal `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L40)

- ` public SecurityPrincipal(string id, string name, SecurityPrincipalType type); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L43)
- ` public string Id { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L61)
- ` public string Name { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L63)
- ` public string Description { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L65)
- ` public SecurityPrincipalType Type { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L67)
- ` public bool Enabled { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L69)

### ` Passero.Framework.NT.Authentication.SecurityPrincipalType `

` public enum SecurityPrincipalType `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L34)

- ` User = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L36)
- ` Group = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L37)

### ` Passero.Framework.NT.Authentication.SecurityRoleDefinition `

` public sealed class SecurityRoleDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L291)

- ` public string Id { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L293)
- ` public string Name { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L295)
- ` public bool IsBuiltIn { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L297)

### ` Passero.Framework.NT.Authentication.SecurityScope `

` public enum SecurityScope `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L72)

- ` Application = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L74)
- ` Model = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L75)
- ` ViewModel = 2 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L76)
- ` Repository = 3 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L77)
- ` Method = 4 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L78)
- ` Property = 5 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L79)
- ` UIObject = 6 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L80)
- ` View = 7 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L81)
- ` Report = 8 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L82)

### ` Passero.Framework.NT.Authentication.SecurityUserDefinition `

` public sealed class SecurityUserDefinition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L311)

- ` public string UserName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L313)
- ` public List<string> Roles { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L315)
- ` public List<string> Groups { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L317)
- ` public bool Enabled { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L319)
- ` public bool Lockout { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L321)
- ` public bool IsBuiltIn { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L323)
- ` public string PasswordSalt { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L325)
- ` public string PasswordHash { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L327)
- ` public int PasswordIterations { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L329)

### ` Passero.Framework.NT.Authentication.WellKnownPrincipalIds `

` public static class WellKnownPrincipalIds `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L16)

- ` public const string Everyone = "passero:everyone"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L18)
- ` public const string Administrators = "passero:administrators"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication/DevSecurity.cs#L19)

## Passero.Framework.NT.Authentication.AspNetCore

### ` Passero.Framework.NT.Authentication.AspNetCore.AuthenticatedRequest `

` public static class AuthenticatedRequest `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/AuthenticatedRequest.cs#L8)

Authenticates a named, host-configured scheme (cookie, bearer, Windows, etc.). No fallback to another scheme or HttpContext.User. No token parsing or credential storage.

- ` public static async Task<HostAuthorizationScope> OpenAsync(HttpContext context, string scheme, IHostAccessPolicy policy, DateTimeOffset sessionLimitUtc, Func<HostIdentity,bool> isCurrent, HostIdentityOptions? options = null, TimeProvider? clock = null, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/AuthenticatedRequest.cs#L10)

### ` Passero.Framework.NT.Authentication.AspNetCore.DevAuthenticationExtensions `

` public static class DevAuthenticationExtensions `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L13)

- ` public const string CookieScheme = "Passero.Cookie"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L16)
- ` public const string BearerScheme = "Passero.Bearer"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L17)
- ` public const string PayloadScheme = "Passero.Payload"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L18)
- ` public static AuthenticationBuilder AddPasseroCookie(this AuthenticationBuilder builder, string scheme = CookieScheme); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L20)
- ` public static AuthenticationBuilder AddPasseroJwt(this AuthenticationBuilder builder, string issuer, string audience, string? secretKey = null, X509Certificate2? certificate = null, string bearerScheme = BearerScheme, string? payloadScheme = PayloadScheme); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L34). DEV JWT configuration: one known issuer, audience and HMAC or certificate key. No issuance, raw-token retention or implicit cookie fallback. Read secrets from host configuration.
- ` public static AuthenticationBuilder AddPasseroOidc(this AuthenticationBuilder builder, string scheme, string authority, string clientId, string clientSecret, PathString callbackPath, string cookieScheme = CookieScheme); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/DevAuthenticationExtensions.cs#L80). Use Microsoft tenant-specific authority or Google&#39;s OIDC authority with registered credentials. Provider configuration is supplied by the host; never embed credentials in source.

### ` Passero.Framework.NT.Authentication.AspNetCore.JwtRequestAuthorization `

` public static class JwtRequestAuthorization `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/JwtRequestAuthorization.cs#L10)

- ` public static RequestDelegate Protect(Func<HostIdentity,IHostAccessPolicy> policy, Func<HostIdentity,bool> isCurrent, Func<HttpContext,HostAuthorizationScope,string?,Task> handler, HostIdentityOptions mapping, string bearerScheme = DevAuthenticationExtensions.BearerScheme, string? payloadScheme = DevAuthenticationExtensions.PayloadScheme); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/JwtRequestAuthorization.cs#L60). REST command handler with request-local scope; never signs into a browser or accepts cookies. Register the resulting delegate on arbitrary ASP.NET Core routes before Wisej dispatch.
- ` public static IApplicationBuilder UsePasseroJwtUrls(this IApplicationBuilder app, Func<HttpContext,bool> isInteractiveUrl, HostIdentityOptions mapping, Func<HostIdentity,bool> isCurrent, string bearerScheme = DevAuthenticationExtensions.BearerScheme, string cookieScheme = DevAuthenticationExtensions.CookieScheme, string? payloadScheme = DevAuthenticationExtensions.PayloadScheme); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.AspNetCore/JwtRequestAuthorization.cs#L87). Interactive DEV URL bootstrap, before UseWisej and after REST routing. Only explicitly selected HTTPS GET navigation; no bearer =&gt; normal cookie/login flow. Host must configure a server-side revalidation and logout policy for the issued cookie.

## Passero.Framework.NT.Authentication.WinFormsNT

### ` Passero.Framework.NT.Authentication.WinFormsNT.AuthenticationAdministrationForm `

` public sealed class AuthenticationAdministrationForm : Form `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.WinFormsNT/AuthenticationForms.cs#L70)

DEV user / role / group administration adapted to runtime-built native forms. Every event uses the authorization-checking facade. No credential hashes are displayed.

- ` public AuthenticationAdministrationForm(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.WinFormsNT/AuthenticationForms.cs#L81)
- ` public AuthenticationAdministrationForm(AuthorizedAuthenticationUserStore? store); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.WinFormsNT/AuthenticationForms.cs#L82)

### ` Passero.Framework.NT.Authentication.WinFormsNT.AuthenticationLoginForm `

` public sealed class AuthenticationLoginForm : Form `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.WinFormsNT/AuthenticationForms.cs#L9)

Local DEV sign-in and optional host-provided federated challenges. The host owns the authenticated scope after a successful callback and revokes it on logout.

- ` public AuthenticationLoginForm(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.WinFormsNT/AuthenticationForms.cs#L18)
- ` public AuthenticationLoginForm(Func<string,string,HostAuthorizationScope>? authenticate, Action<HostAuthorizationScope>? signedIn, Action? microsoft = null, Action? google = null, Action? guest = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.WinFormsNT/AuthenticationForms.cs#L19)

## Passero.Framework.NT.Authentication.Wisej

### ` Passero.Framework.NT.Authentication.Wisej.AuthenticationAdministrationForm `

` public sealed class AuthenticationAdministrationForm : Form `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.Wisej/AuthenticationForms.cs#L70)

DEV user / role / group administration adapted to runtime-built native forms. Every event uses the authorization-checking facade. No credential hashes are displayed.

- ` public AuthenticationAdministrationForm(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.Wisej/AuthenticationForms.cs#L81)
- ` public AuthenticationAdministrationForm(AuthorizedAuthenticationUserStore? store); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.Wisej/AuthenticationForms.cs#L82)

### ` Passero.Framework.NT.Authentication.Wisej.AuthenticationLoginForm `

` public sealed class AuthenticationLoginForm : Form `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.Wisej/AuthenticationForms.cs#L9)

Local DEV sign-in and optional host-provided federated challenges. The host owns the authenticated scope after a successful callback and revokes it on logout.

- ` public AuthenticationLoginForm(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.Wisej/AuthenticationForms.cs#L18)
- ` public AuthenticationLoginForm(Func<string,string,HostAuthorizationScope>? authenticate, Action<HostAuthorizationScope>? signedIn, Action? microsoft = null, Action? google = null, Action? guest = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Authentication.Wisej/AuthenticationForms.cs#L19)

## Passero.Framework.NT.Barcode

### ` Passero.Framework.NT.Barcode.BarcodeInterpreter `

` public static class BarcodeInterpreter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L17)

Interprets already decoded scanner text; never performs I/O or follows URLs.

- ` public const int MaxTextLength = 8192; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L19)
- ` public const char GroupSeparator = '\u001d'; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L20)
- ` public static BarcodeScan Decode(string raw, string? symbology = null, bool assumeGs1 = false, string? aimPrefix = null, bool legacySeparators = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L22)

### ` Passero.Framework.NT.Barcode.BarcodeScan `

` public sealed record BarcodeScan(string RawValue, string Value, string? Symbology, string? AimPrefix, IReadOnlyList<Gs1Field> ApplicationIdentifiers, string? Gs1Error) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L5)

- ` public string? GetAiValue(string ai); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L8)

### ` Passero.Framework.NT.Barcode.BarcodeScanEventArgs `

` public sealed class BarcodeScanEventArgs(BarcodeScan scan) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L11)

- ` public BarcodeScan Scan { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L13)

### ` Passero.Framework.NT.Barcode.Gs1Field `

` public sealed record Gs1Field(string AI, string Value) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/BarcodeScan.cs#L3)


### ` Passero.Framework.NT.Barcode.Gs1Parser `

` public static class Gs1Parser `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/Gs1Parser.cs#L5)

Bounded GS1 element-string and Digital Link parser for the documented AI subset. Unknown AIs are rejected, rather than silently interpreted or truncated.

- ` public static bool TryParse(string input, out IReadOnlyList<Gs1Field> fields, out string? error); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/Gs1Parser.cs#L35)

### ` Passero.Framework.NT.Barcode.SerialFrameBuffer `

` public sealed class SerialFrameBuffer `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L29)

CR/LF framing with optional caller-driven idle flush; drops oversized frames until boundary.

- ` public bool HasPending { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L34)
- ` public void Append(ReadOnlySpan<byte> bytes, Action<byte[]> emit, Action onOverflow); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L36)
- ` public void Flush(Action<byte[]> emit); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L53)
- ` public void Reset(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L60)

### ` Passero.Framework.NT.Barcode.SerialFrameDecoder `

` public static class SerialFrameDecoder `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L6)

Lossless binary transport; default Latin-1 matches DEV byte-to-character semantics.

- ` public const int MaximumBytes = 8192; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L8)
- ` public const int MaximumBase64Length = ((MaximumBytes + 2) / 3) * 4; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L9)
- ` public static BarcodeScan DecodeBase64(string base64, bool utf8 = false, bool assumeGs1 = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L11)
- ` public static BarcodeScan Decode(ReadOnlySpan<byte> bytes, bool utf8 = false, bool assumeGs1 = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode/SerialFrameDecoder.cs#L19)

## Passero.Framework.NT.Barcode.WinFormsNT

### ` Passero.Framework.NT.Barcode.WinFormsNT.BarcodeFrame `

` public sealed record BarcodeFrame(int Width, int Height, byte[] Gray8) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L10)

One packed grayscale frame, supplied by a host-owned camera or image source.


### ` Passero.Framework.NT.Barcode.WinFormsNT.BarcodeReader `

` public sealed class BarcodeReader : Component `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L20)

Designable reader using WinForms-NT drawing APIs, never native GDI or device handles. Call on the owning UI context; do not invoke concurrently.

- ` public const int MaxPixels = 4_194_304; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L23)
- ` public BarcodeReader(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L29)
- ` public BarcodeReader(IContainer container); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L30)
- ` public bool AssumeGs1 { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L32)
- ` public bool LegacySeparators { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L34)
- ` public TextBox? Input { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L38). Optional focused hardware keyboard-wedge input, terminated by Enter.
- ` public event EventHandler<BarcodeScanEventArgs>? ScanSuccess; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L52)
- ` public BarcodeScan SubmitText(string value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L66)
- ` public BarcodeScan? ScanImage(Bitmap image); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L73)
- ` public BarcodeScan? ScanFrame(BarcodeFrame frame); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L90)
- ` public async ValueTask<BarcodeScan?> CaptureAsync(IBarcodeFrameSource source, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L128). Requests one frame from an explicit platform provider, without starting a background scanner.
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L160)

### ` Passero.Framework.NT.Barcode.WinFormsNT.BrowserSerialEvent `

` public sealed record BrowserSerialEvent(string Kind, BarcodeScan? Scan, string? Message) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L63)


### ` Passero.Framework.NT.Barcode.WinFormsNT.BrowserSerialReader `

` public sealed partial class BrowserSerialReader : IAsyncDisposable `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L8)

Browser Web Serial adapter. Initialize before the user gesture; selection must be called during a real client gesture. Browser host serves the two shared JS assets.

- ` public static async Task<BrowserSerialReader> CreateAsync(string moduleUrl, int baudRate = 9600, int idleMilliseconds = 300, int vendorId = 0, int productId = 0, bool utf8 = false, bool assumeGs1 = false, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L19)
- ` public Task<bool> ConnectAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L31)
- ` public Task<bool> ReconnectAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L32)
- ` public BrowserSerialEvent? Poll(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L36). Call periodically from the UI context; connection/error events are explicit.
- ` public async ValueTask DisposeAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BrowserSerialReader.cs#L47)

### ` Passero.Framework.NT.Barcode.WinFormsNT.IBarcodeFrameSource `

` public interface IBarcodeFrameSource `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L13)

Host owns permissions, capture lifetime and platform-specific implementation.

- ` ValueTask<BarcodeFrame?> CaptureAsync(CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/BarcodeReader.cs#L15)

### ` Passero.Framework.NT.Barcode.WinFormsNT.SerialBarcodeReader `

` public sealed class SerialBarcodeReader : Component `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L16)

Desktop serial scanner. One worker and one exclusive port per active session. No port is opened by the designer or the constructor.

- ` public SerialBarcodeReader(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L27)
- ` public SerialBarcodeReader(IContainer container); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L28)
- ` public string PortName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L36)
- ` public int BaudRate { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L39)
- ` public int DataBits { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L41)
- ` public Parity Parity { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L43)
- ` public StopBits StopBits { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L45)
- ` public Handshake Handshake { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L47)
- ` public int IdleMilliseconds { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L49)
- ` public bool Utf8 { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L51)
- ` public bool AssumeGs1 { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L53)
- ` public bool IsConnected { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L56)
- ` public Exception? LastError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L58)
- ` public event EventHandler<BarcodeScanEventArgs>? OnBarcodeScanned; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L61)
- ` public event EventHandler? OnConnect; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L62)
- ` public event EventHandler? OnDisconnect; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L63)
- ` public event EventHandler? ScanError; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L64)
- ` public static string[] GetPortNames(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L66)
- ` public Task Connect(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L135). Connect with the current property values. Events run on the caller&#39;s synchronization context if available. Await completion; never block the UI thread.
- ` public async Task ConnectAsync(CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L136)
- ` public Task Disconnect(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L160)
- ` public Task DisconnectAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L161)
- ` public async IAsyncEnumerable<BarcodeScan> ReadScansAsync(SerialScanOptions options, [EnumeratorCancellation] CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L251). Existing pull-based API. Dispose the enumeration to release the instance. Unlike ConnectAsync, this API does not publish component events.
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L320)

### ` Passero.Framework.NT.Barcode.WinFormsNT.SerialPortNameConverter `

` public sealed class SerialPortNameConverter : StringConverter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L335)

Non-exclusive list: a developer may enter a port on a different deployment machine.

- ` public override bool GetStandardValuesSupported(ITypeDescriptorContext? context); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L337)
- ` public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L338)
- ` public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L339)

### ` Passero.Framework.NT.Barcode.WinFormsNT.SerialScanOptions `

` public sealed record SerialScanOptions(string PortName, int BaudRate = 9600, Parity Parity = Parity.None, int DataBits = 8, StopBits StopBits = StopBits.One, Handshake Handshake = Handshake.None, int IdleMilliseconds = 300, bool Utf8 = false, bool AssumeGs1 = false) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.WinFormsNT/SerialBarcodeReader.cs#L9)


## Passero.Framework.NT.Barcode.Wisej

### ` Passero.Framework.NT.Barcode.Wisej.SerialBarcodeReader `

` public sealed class SerialBarcodeReader : Button `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L10)

DEV-style browser-local serial scanner. Click the button to select or release a port. Client connection state and scan data are advisory and never grant data privileges.

- ` public SerialBarcodeReader(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L13)
- ` public int BaudRate { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L15)
- ` public int IdleMilliseconds { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L16)
- ` public int UsbVendorId { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L17)
- ` public int UsbProductId { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L18)
- ` public bool Utf8 { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L19)
- ` public bool AssumeGs1 { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L20)
- ` public bool IsConnected { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L22)
- ` public string DeviceId { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L24)
- ` public event EventHandler<BarcodeScanEventArgs>? OnBarcodeScanned; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L27)
- ` public event EventHandler? OnConnect; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L28)
- ` public event EventHandler? OnDisconnect; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L29)
- ` public event EventHandler? ScanError; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L30)
- ` protected override void OnCreateControl(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L32)
- ` protected override void OnWebRender(dynamic config); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L55)
- ` public void WebScannerLoaded(string deviceId); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L62)
- ` public void WebScannerUnloaded(string unused); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L71)
- ` public void BarcodeReadBase64(string base64); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L80)
- ` public void WebScannerError(string unused); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L91)
- ` public void Disconnect(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L98). Release explicitly before closing an owning host if desired. Hide also releases.
- ` public void Reconnect(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs#L99)

### ` Passero.Framework.NT.Barcode.Wisej.WisejBarcodeReader `

` public sealed class WisejBarcodeReader : IDisposable `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L8)

Session-owned bridge to an existing native Wisej BarcodeReader. The caller configures Camera, ScanMode and permissions on the original reader.

- ` public WisejBarcodeReader(BarcodeReader reader); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L13)
- ` public bool AssumeGs1 { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L20)
- ` public bool LegacySeparators { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L21)
- ` public event EventHandler<BarcodeScanEventArgs>? ScanSuccess; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L22)
- ` public event EventHandler? ScanError; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L23)
- ` public BarcodeScan SubmitText(string value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L36)
- ` public BarcodeScan? ScanImage(Image image); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L44)
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Barcode.Wisej/WisejBarcodeReader.cs#L54)

## Passero.Framework.NT.Core

### ` Passero.Framework.NT.BatchEdit<T> `

` public sealed record BatchEdit<T>(int Position, T Original, T Item) where T : class `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L25)

Detached edit of one loaded row. Original must correspond to the committed ViewModel shadow.


### ` Passero.Framework.NT.BusinessAttributes `

` public static class BusinessAttributes `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L7)

DEV business-system, object and member metadata. Names are descriptive, never authorization grants.

- ` public static Object Describe<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L31). Explicit opt-in reflection for an annotated model; no assembly scanning or property value reads.
- ` public static BusinessNode BuildBusinessHierarchy(IEnumerable<Object> objects); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L47). Build a read-only hierarchy from explicit descriptors (usable without reflection).

### ` Passero.Framework.NT.BusinessAttributes.BusinessNode `

` public sealed record BusinessNode(string Name, string FullPath, string Description, string? PropertyName, IReadOnlyList<BusinessNode> Children) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L24)

- ` public bool IsProperty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L27)

### ` Passero.Framework.NT.BusinessAttributes.Member `

` public sealed record Member(string PropertyName, string Name, string Description = "") `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L22)


### ` Passero.Framework.NT.BusinessAttributes.Object `

` public sealed record Object(string SystemName, string Name, string Description, IReadOnlyList<Member> Members) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L23)


### ` Passero.Framework.NT.BusinessAttributes.ObjectNameAttribute `

` public sealed class ObjectNameAttribute(string name, string description = "") : Attribute `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L15)

- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L18)
- ` public string Description { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L19)

### ` Passero.Framework.NT.BusinessAttributes.SystemNameAttribute `

` public sealed class SystemNameAttribute(string name) : Attribute `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L9)

- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/BusinessAttributes.cs#L12)

### ` Passero.Framework.NT.Change<T> `

` public sealed record Change<T>(ChangeKind Kind, T Item, T? Original = null) where T : class `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L19)

- ` public UpdateMode UpdateMode { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L21)

### ` Passero.Framework.NT.ChangeKind `

` public enum ChangeKind `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L5)

- ` Insert ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L5)
- ` Update ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L5)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L5)

### ` Passero.Framework.NT.ChoiceItem<T> `

` public sealed record ChoiceItem<T>(T Value, string Caption) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L96)

Typed value/caption pairs suitable for lookup lists and data binding.

- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L98)

### ` Passero.Framework.NT.ChoiceList `

` public static class ChoiceList `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L101)

- ` public static IReadOnlyList<ChoiceItem<TEnum>> FromEnum<TEnum>(Func<TEnum, string>? caption = null) where TEnum : struct, Enum; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L104). One entry per distinct declared value. Supply a caption delegate for application localization.
- ` public static IReadOnlyList<ChoiceItem<T>> FromValues<T>(IEnumerable<T> values, Func<T, string> caption); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L107)
- ` public static IReadOnlyList<ChoiceItem<bool>> Boolean(string trueCaption = "True", string falseCaption = "False"); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L115)

### ` Passero.Framework.NT.CodeSequence `

` public static class CodeSequence `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/StringListHelper.cs#L15)

DEV fixed-width alphanumeric sequence helper. This is not a unique identifier allocator.

- ` public static string Next(string value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/StringListHelper.cs#L17)
- ` public static string Next(string value, string mask); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/StringListHelper.cs#L24). 0 = digit, A = uppercase letter, F = fixed character. Carry wraps; length stays unchanged.

### ` Passero.Framework.NT.CollectionRowError `

` public sealed record CollectionRowError(int Position, IReadOnlyList<ValidationResult> Errors) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L6)

Validation failures for one changed working row, by working-list position.


### ` Passero.Framework.NT.CollectionRowState `

` public enum CollectionRowState `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L8)

- ` Unchanged ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L8)
- ` Modified ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L8)
- ` Added ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L8)

### ` Passero.Framework.NT.CollectionValidationException `

` public sealed class CollectionValidationException(IReadOnlyList<CollectionRowError> errors) : InvalidOperationException("One or more collection rows are invalid.") `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L10)

- ` public IReadOnlyList<CollectionRowError> Errors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L13)

### ` Passero.Framework.NT.CommitOutcomeUnknownException `

` public sealed class CommitOutcomeUnknownException(Exception inner) : InvalidOperationException("Commit was attempted but its outcome is unknown. Reconcile persisted state before retrying.", inner) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L23)


### ` Passero.Framework.NT.CommittedPublicationException `

` public sealed class CommittedPublicationException(Exception inner) : InvalidOperationException("Persistence committed, but local publication failed. Reload before retrying.", inner) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L30)


### ` Passero.Framework.NT.CompiledQuery `

` public sealed record CompiledQuery(Criterion? Predicate, IReadOnlyList<Sort> Sorts) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L86)


### ` Passero.Framework.NT.Criterion `

` public abstract record Criterion `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L8)

Structured QBE: use CLR property names, never SQL fragments.

- ` public static Criterion Where(string property, object? value, FilterOperator op = FilterOperator.Equal); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L11)
- ` public static Criterion All(params Criterion[] children); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L13)
- ` public static Criterion Any(params Criterion[] children); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L14)
- ` public static Criterion In(string property, params object?[] values); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L15)
- ` public static Criterion Between(string property, object lower, object upper); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L16)
- ` public static Criterion Contains(string property, string literal); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L17)
- ` public static Criterion StartsWith(string property, string literal); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L18)
- ` public static Criterion EndsWith(string property, string literal); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L19)
- ` public static Criterion IsNull(string property); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L20)
- ` public static Criterion IsNotNull(string property); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L21)

### ` Passero.Framework.NT.CriterionGroup `

` public sealed record CriterionGroup(FilterMatch Match, IReadOnlyList<Criterion> Children) : Criterion `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L24)


### ` Passero.Framework.NT.DataAuthorization `

` public sealed class DataAuthorization(PasseroSessionContext identity, IDataAuthorizationPolicy policy) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L61)

Explicit trusted host configuration. Never construct from client-provided claims or SQL.

- ` public PasseroSessionContext Identity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L63)
- ` public IDataAuthorizationPolicy Policy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L64)

### ` Passero.Framework.NT.DataGrant `

` public sealed class DataGrant `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L16)

Immutable grant. Null grant means deny. Unrestricted rows require an explicit choice. Null Members grants every mapped member; otherwise full-row reads require all mapped members, and writes require every actual application-assigned SET/INSERT member.

- ` public DataGrant(bool allRows, IEnumerable<RowScope>? scope = null, IEnumerable<string>? members = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L18)
- ` public bool AllRows { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L26)
- ` public IReadOnlyList<RowScope> Scope { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L27)
- ` public IReadOnlyList<string>? Members { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L28)
- ` public static DataGrant All(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L29)

### ` Passero.Framework.NT.DataOperation `

` public enum DataOperation `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L5)

- ` Read ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L5)
- ` Insert ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L5)
- ` Update ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L5)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L5)
- ` SqlRead ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L5)

### ` Passero.Framework.NT.DatabaseOptions `

` public sealed record DatabaseOptions(DatabaseProvider Provider, string ConnectionString, int CommandTimeout = 30) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L59)

- ` public IPersistenceInterceptor? PersistenceInterceptor { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L61)
- ` public DataAuthorization? Authorization { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L63). Trusted host opt-in. Null retains the legacy unprotected mode.
- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L64)
- ` public void Validate(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L65)

### ` Passero.Framework.NT.DatabaseProvider `

` public enum DatabaseProvider `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L3)

- ` SqlServer ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L3)
- ` Oracle ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L3)
- ` MySql ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L3)
- ` PostgreSql ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L3)
- ` Sqlite ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L3)

### ` Passero.Framework.NT.EntityMap<T> `

` public sealed class EntityMap<T> : IEntityRuntime<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L9)

Shared scalar POCO mapping and persistence invariants.

- ` public static EntityMap<T> Instance { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L11)
- ` public string Table { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L12)
- ` public string? Schema { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L13)
- ` public IReadOnlyList<PropertyInfo> Properties { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L14)
- ` public IReadOnlyList<PropertyInfo> Keys { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L15)
- ` public PropertyInfo Key { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L16)
- ` public PropertyInfo? Identity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L17)
- ` public PropertyInfo? Version { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L18)
- ` public PropertyInfo? Timestamp { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L19)
- ` public PropertyInfo? ConcurrencyToken { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L20)
- ` public IReadOnlyList<PropertyInfo> Computed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L21)
- ` public IReadOnlyList<PropertyInfo> Insertable { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L22)
- ` public IReadOnlyList<PropertyInfo> Writable { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L23)
- ` public bool RequiresRefresh { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L24)
- ` public IReadOnlyList<ModelField> Fields { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L25)
- ` public IReadOnlyList<IEntityMember<T>> Members { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L28)
- ` public IReadOnlyList<IEntityMember<T>> KeyMembers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L29)
- ` public string Column(PropertyInfo p); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L111)
- ` public IEntityMember<T> Member(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L113)
- ` public object? GetValue(PropertyInfo property, T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L115)
- ` public void SetValue(PropertyInfo property, T item, object? value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L116)
- ` public PropertyInfo Property(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L117)
- ` public ModelField Field(PropertyInfo p); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L119)
- ` public T Clone(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L120)
- ` public bool Equal(T a, T b); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L131)
- ` public IReadOnlyList<string> ChangedMembers(T first, T second); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L138)
- ` public static bool ValuesEqual(object? a, object? b); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L141)
- ` public IReadOnlyList<Sort> EffectiveSorts(QuerySpec query); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L143)
- ` public void ValidateQuery(QuerySpec query); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L149)
- ` public bool HasKeyChange(Change<T> change); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L181)
- ` public IReadOnlyList<PropertyInfo> UpdateProperties(Change<T> change); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L185)
- ` public void ApplyPersistedValues(T item, T persisted, Change<T> change); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L199). Merge a database row into a detached item, preserving NotMapped state.
- ` public Change<T> PrepareChange(Change<T> change); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L211)
- ` public IReadOnlyList<ValidationResult> ValidateModel(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L223)
- ` public void ValidateChange(Change<T> change); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L263)
- ` public void ApplyGeneratedValues(T item, T persisted, Change<T> change); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMap.cs#L314)

### ` Passero.Framework.NT.EntityRuntime<T> `

` public static class EntityRuntime<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L18)

- ` public static void RegisterGenerated(IEntityRuntime<T> metadata); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L22)
- ` public static IEntityRuntime<T> GetGenerated(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L29)
- ` public static bool TryGetGenerated(out IEntityRuntime<T>? metadata); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L32)
- ` public static IEntityRuntime<T> Resolve(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L39)

### ` Passero.Framework.NT.ExecutionErrorKind `

` public enum ExecutionErrorKind `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)

- ` None ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Validation ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Concurrency ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Authorization ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Canceled ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Unavailable ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Vetoed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` CommitOutcomeUnknown ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` CommittedNeedsReload ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` RollbackFailed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)
- ` Other ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L9)

### ` Passero.Framework.NT.ExecutionResult `

` public class ExecutionResult `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L12)

Immutable operation metadata. Exceptions are for trusted diagnostic consumers, not client display.

- ` public string Context { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L53)
- ` public OperationOutcome Outcome { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L54)
- ` public ExecutionResultCodes ResultCode { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L55)
- ` public ExecutionErrorKind ErrorKind { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L56)
- ` public int ErrorCode { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L57)
- ` public string ResultMessage { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L58)
- ` public Exception? Exception { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L59)
- ` public Exception? CleanupError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L60)
- ` public object? Value { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L61)
- ` public bool HasValue { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L62)
- ` public bool Success { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L63)
- ` public bool Failed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L64)
- ` public bool Warning { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L65)
- ` public bool IsCanceled { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L66)
- ` public bool IsCommitted { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L67)
- ` public bool RequiresReconciliation { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L68)
- ` public static ExecutionResult FromOutcome(string context, OperationOutcome outcome, Exception? error = null, Exception? cleanupError = null, ExecutionErrorKind? errorKind = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L70)
- ` public static ExecutionResult FromException(string context, Exception error, bool cancellationRequested = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L74)
- ` public void ThrowIfFailed(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L108). Opt back into exception-based control flow without losing the original stack.

### ` Passero.Framework.NT.ExecutionResult<T> `

` public sealed class ExecutionResult<T> : ExecutionResult `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L124)

Typed payload, present only for a successful result; use HasValue to distinguish default values.

- ` public new T? Value { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L130)
- ` public static ExecutionResult<T> Failure(string context, Exception error, bool cancellationRequested = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L138)
- ` public ExecutionResult ToExecutionResult(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L141)

### ` Passero.Framework.NT.ExecutionResultCodes `

` public enum ExecutionResultCodes `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L8)

Dev-compatible severity; a warning is not a failure.

- ` Success = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L8)
- ` Warning = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L8)
- ` Failed = 2 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ExecutionResult.cs#L8)

### ` Passero.Framework.NT.FieldPresentation `

` public enum FieldPresentation `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L4)

Restricts presentation of an already authorized editor. Never grants data access.

- ` Hidden ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L4)
- ` ReadOnly ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L4)
- ` Editable ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L4)

### ` Passero.Framework.NT.FieldPresentationContext `

` public sealed record FieldPresentationContext(PasseroSessionContext? Identity, Type Model, string Member, DataOperation EditOperation) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L6)


### ` Passero.Framework.NT.FileUtilities `

` public static class FileUtilities `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FileUtilities.cs#L7)

Portable file helpers for trusted host paths. No implicit directories, overwrite or path authorization.

- ` public static async Task<MemoryStream> ReadToMemoryAsync(string path, int maxBytes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FileUtilities.cs#L11). Read a bounded file into a caller-owned MemoryStream positioned at zero. The bound is checked both before and during the read; large files should be streamed instead.
- ` public static FileStream CreateUniqueFile(string path, int maxAttempts = 1000); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FileUtilities.cs#L40). Reserve and open a unique output file atomically. Returns the owned stream; its Name is the reserved path. Never opens/truncates an existing file.
- ` public static string SanitizeFileName(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FileUtilities.cs#L60). Turn untrusted text into a portable leaf filename, not a path. This does not authorize file access or ensure filesystem-specific length/uniqueness.

### ` Passero.Framework.NT.Filter `

` public sealed record Filter(string Property, object? Value, FilterOperator Operator = FilterOperator.Equal) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L9)


### ` Passero.Framework.NT.FilterCriterion `

` public sealed record FilterCriterion(Filter Filter) : Criterion `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L23)


### ` Passero.Framework.NT.FilterMatch `

` public enum FilterMatch `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L8)

- ` All ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L8)
- ` Any ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L8)

### ` Passero.Framework.NT.FilterOperator `

` public enum FilterOperator `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)

- ` Equal ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` NotEqual ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` GreaterThan ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` GreaterOrEqual ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` LessThan ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` LessOrEqual ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` Like ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` In ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` Between ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` IsNull ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` IsNotNull ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` Contains ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` StartsWith ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)
- ` EndsWith ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L7)

### ` Passero.Framework.NT.ForeignKeyBinding `

` public sealed record ForeignKeyBinding(string ParentKey, string ChildMember) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L14)

Map one parent primary-key member to a writable child scalar member (CLR names).


### ` Passero.Framework.NT.FormScaffold `

` public sealed class FormScaffold `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L13)

Previewable source files. The generator does not open a model, session or database.

- ` public IReadOnlyList<ScaffoldFile> Files { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L21)
- ` public IReadOnlyList<string> Warnings { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L22)
- ` public void WriteNewFiles(string directory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L26). Write to a caller-authorized directory. Existing files are never replaced. Preflight checks all names; a concurrent collision or I/O failure can leave partial new output.

### ` Passero.Framework.NT.FormScaffolder `

` public static class FormScaffolder `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L48)

Development-time form, designer, ViewModel and repository factory templates based on NT entity metadata. The result is a starting point for the owning UI project, not a runtime form builder.

- ` public static FormScaffold Generate<T>(ScaffoldOptions options, IEntityMetadata<T>? metadata = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L50)

### ` Passero.Framework.NT.GenerateEntityMetadataAttribute `

` public sealed class GenerateEntityMetadataAttribute : Attribute `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L7)


### ` Passero.Framework.NT.GeneratedEntityRuntime<T> `

` public sealed class GeneratedEntityRuntime<T> : IEntityRuntime<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L106)

- ` public GeneratedEntityRuntime(string table, string? schema, GeneratedMember<T>[] members, string[] keys); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L111)
- ` public string Table { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L120)
- ` public string? Schema { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L121)
- ` public IReadOnlyList<IEntityMember<T>> Members { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L122)
- ` public IReadOnlyList<IEntityMember<T>> KeyMembers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L123)
- ` public IEntityMember<T> Member(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L124)
- ` public T Clone(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L126)
- ` public bool Equal(T first, T second); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L133)
- ` public IReadOnlyList<string> ChangedMembers(T first, T second); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L139)
- ` public IReadOnlyList<ValidationResult> ValidateModel(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L147)

### ` Passero.Framework.NT.GeneratedMember<T, TValue> `

` public sealed class GeneratedMember<T, TValue>(string name, string column, bool mapped, bool required, int? maxLength, int? precision, int? scale, bool? unicode, bool key, bool computed, bool identity, bool concurrency, ValidationAttribute[] validation, Func<T, TValue> get, Action<T, TValue> set) : GeneratedMember<T>(name, column, mapped, required, maxLength, precision, scale, unicode, key, computed, identity, concurrency, validation) where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L72)

- ` public override Type ValueType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L78)
- ` public override object? GetValue(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L89)
- ` public override void SetValue(T item, object? value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L90)

### ` Passero.Framework.NT.GeneratedMember<T> `

` public abstract class GeneratedMember<T> : IEntityMember<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L42)

- ` protected GeneratedMember(string name, string column, bool mapped, bool required, int? maxLength, int? precision, int? scale, bool? unicode, bool key, bool computed, bool identity, bool concurrency, ValidationAttribute[] validation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L44)
- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L52)
- ` public string Column { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L53)
- ` public bool Mapped { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L54)
- ` public bool Required { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L55)
- ` public int? MaxLength { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L56)
- ` public int? Precision { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L57)
- ` public int? Scale { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L58)
- ` public bool? Unicode { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L59)
- ` public bool IsKey { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L60)
- ` public bool IsComputed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L61)
- ` public bool IsIdentity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L62)
- ` public bool IsConcurrencyToken { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L63)
- ` public abstract Type ValueType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L65)
- ` public abstract object? GetValue(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L66)
- ` public abstract void SetValue(T item, object? value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L67)

### ` Passero.Framework.NT.IAuthorizationBoundFactory `

` public interface IAuthorizationBoundFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L55)

Exposes the identity captured by an authorization-enabled factory for session consistency.

- ` PasseroSessionContext? AuthorizationIdentity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L57)

### ` Passero.Framework.NT.ICollectionChangeRepository<T> `

` public interface ICollectionChangeRepository<T> : IPartialUpdateRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L53)

Opt-in mixed insert/update/delete transaction returning one value per input, including deletes, with changed-column updates and committed generated values.


### ` Passero.Framework.NT.IDataAuthorizationPolicy `

` public interface IDataAuthorizationPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L32)

- ` DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L34)
- ` IReadOnlyList<SqlQuerySpec> GetApprovedSql(PasseroSessionContext identity, Type projection); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L37). Returns trusted, server-created query objects for this identity and result type. Their SQL must enforce row/member policies on all sources before joins/aggregation/paging.

### ` Passero.Framework.NT.IEntityMember<T> `

` public interface IEntityMember<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L20)

- ` string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L22)
- ` Type ValueType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L23)
- ` string Column { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L24)
- ` bool Required { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L25)
- ` int? MaxLength { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L26)
- ` int? Precision { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L27)
- ` int? Scale { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L28)
- ` bool? Unicode { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L29)
- ` bool IsKey { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L30)
- ` bool IsComputed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L31)
- ` bool IsIdentity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L32)
- ` bool IsConcurrencyToken { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L33)
- ` object? GetValue(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L34)
- ` void SetValue(T item, object? value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L35)

### ` Passero.Framework.NT.IEntityMetadata<T> `

` public interface IEntityMetadata<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L11)

Mapped scalar metadata independent of PropertyInfo in the public contract.

- ` string Table { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L13)
- ` string? Schema { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L14)
- ` IReadOnlyList<IEntityMember<T>> Members { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L15)
- ` IReadOnlyList<IEntityMember<T>> KeyMembers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L16)
- ` IEntityMember<T> Member(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EntityMetadata.cs#L17)

### ` Passero.Framework.NT.IEntityRuntime<T> `

` public interface IEntityRuntime<T> : IEntityMetadata<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L10)

- ` T Clone(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L12)
- ` bool Equal(T first, T second); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L13)
- ` IReadOnlyList<string> ChangedMembers(T first, T second); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L14)
- ` IReadOnlyList<ValidationResult> ValidateModel(T item); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/GeneratedMetadata.cs#L15)

### ` Passero.Framework.NT.IExecutionResultRepository<T> `

` public interface IExecutionResultRepository<T> : IPasseroRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L4)

Optional native write-result capability. It preserves the actual transaction and cleanup outcome.

- ` Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L6)

### ` Passero.Framework.NT.IFieldPresentationPolicy `

` public interface IFieldPresentationPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L9)

- ` FieldPresentation GetPresentation(FieldPresentationContext context); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FieldPresentationPolicy.cs#L11)

### ` Passero.Framework.NT.IPartialUpdateRepository<T> `

` public interface IPartialUpdateRepository<T> : IPasseroRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L45)

Atomic changed-column UPDATEs returning full committed rows in input order.

- ` Task<IReadOnlyList<T>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L47)

### ` Passero.Framework.NT.IPasseroRepository<T> `

` public interface IPasseroRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L29)

Stateless persistence; each Apply call is an atomic transaction.

- ` Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L31)
- ` Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L32)
- ` async Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L34). Returns committed values in input order, including framework-managed versions and generated keys.

### ` Passero.Framework.NT.IPersistenceInterceptor `

` public interface IPersistenceInterceptor `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L38)

Trusted, per-factory write hooks. BeforeWrite receives detached copies, never the tracked buffers. Throw to reject a write before commit. Completed is observational; exceptions cannot change the transaction outcome.

- ` ValueTask BeforeWriteAsync<T>(PersistenceOperation operation, IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L40)
- ` ValueTask AfterValidationAsync<T>(PersistenceOperation operation, int changeCount, CancellationToken ct) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L42)
- ` ValueTask BeforeCommitAsync(PersistenceOperation operation, CancellationToken ct); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L44)
- ` void Completed(PersistenceCompletion completion); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L45)
- ` void ObserverFailed(PersistenceCompletion completion, Exception error); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L46)

### ` Passero.Framework.NT.IQbeReportRenderer `

` public interface IQbeReportRenderer `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L48)

Implement using a licensed or open-source report engine in the host, not the ORM or UI layer.

- ` IReadOnlyList<QbeReportFormat> Formats { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L50)
- ` Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L51)

### ` Passero.Framework.NT.IReportOutputPolicy `

` public interface IReportOutputPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L9)

Trusted host-supplied restriction, scoped to the report/session. No implicit grants.

- ` bool IsAllowed(ReportOutputAccess request); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L11)

### ` Passero.Framework.NT.IRepositoryAuthorization `

` public interface IRepositoryAuthorization `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L43)

Optional capability for command hints only; persistence independently enforces every operation.

- ` bool CanAccess(DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L45)

### ` Passero.Framework.NT.IRepositoryFactory `

` public interface IRepositoryFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L55)

- ` IPasseroRepository<T> Create<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L57)

### ` Passero.Framework.NT.IRepositoryMemberAuthorization `

` public interface IRepositoryMemberAuthorization : IRepositoryAuthorization `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L49)

Optional field-level editor hints; not a substitute for repository authorization.

- ` bool CanWriteMember(DataOperation operation, string member); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L51)

### ` Passero.Framework.NT.ISchemaAuthorizationPolicy `

` public interface ISchemaAuthorizationPolicy `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L6)

- ` bool IsAllowed(PasseroSessionContext identity, SchemaRequest request); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L8)

### ` Passero.Framework.NT.ISqlQueryRepository<T> `

` public interface ISqlQueryRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L127)

Independent read repository; does not require table metadata or a primary key.

- ` Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L129)

### ` Passero.Framework.NT.ISqlQueryRepositoryFactory `

` public interface ISqlQueryRepositoryFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L132)

- ` ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L134)

### ` Passero.Framework.NT.IUnitOfWorkFactory `

` public interface IUnitOfWorkFactory : IRepositoryFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L8)

- ` UnitOfWork CreateUnitOfWork(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L10)

### ` Passero.Framework.NT.IViewModel `

` public interface IViewModel `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L4)

Non-generic identity and state for heterogeneous presentation controllers.

- ` int Position { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L6)
- ` int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L7)
- ` long RowsRevision { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L8)
- ` ViewModelState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L9)
- ` bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L10)
- ` bool IsDirty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L11)
- ` bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L12)
- ` bool RequiresReconciliation { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L13)
- ` bool IsDisposed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L14)
- ` ExecutionResult? LastExecutionResult { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/IViewModel.cs#L15)

### ` Passero.Framework.NT.KeysetPage `

` public sealed record KeysetPage(IReadOnlyList<object?>? After = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L27)

Null cursor is the first page; values follow the effective sort order.


### ` Passero.Framework.NT.LookupOutcome `

` public enum LookupOutcome `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L3)

- ` EmptyKey ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L3)
- ` NotFound ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L3)
- ` Found ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L3)
- ` Ambiguous ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L3)

### ` Passero.Framework.NT.LookupResult<T> `

` public sealed record LookupResult<T>(LookupOutcome Outcome, T? Item) where T : class `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L4)


### ` Passero.Framework.NT.LookupSession<T> `

` public sealed class LookupSession<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L5)

Single-editor asynchronous lookup. Borrowed repositories are serialized; superseded requests are canceled and cannot publish a result.

- ` public LookupSession(IPasseroRepository<T> repository, QuerySpec? scope = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L14)
- ` public LookupSession(Func<IPasseroRepository<T>> source, QuerySpec? scope = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L18). Resolve the borrowed source once per operation, on the owning editor context.
- ` public void Invalidate(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L29)
- ` public Task<ExecutionResult<LookupResult<T>>> FindAsync(IReadOnlyList<Filter> key, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L31)
- ` public Task<ExecutionResult<LookupResult<T>>> SelectAsync(Func<CancellationToken, Task<T?>> pick, Func<T, IReadOnlyList<Filter>> key, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L40). A host-owned QBE picker returns a candidate; always re-read its exact, authorized key before returning it. A canceled picker is a no-op.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L91)

### ` Passero.Framework.NT.LookupTarget `

` public static class LookupTarget `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L105)

Capture the destination buffer before starting a lookup, then stage only explicitly mapped members. Clear is optional and never saves the edit.

- ` public static Func<TSource?, ExecutionResult> ForEdit<TSource, TTarget, TDto>( ViewModel<TTarget> target, ModelDtoMap<TTarget, TDto> map, Func<TSource, TDto> project, Func<TDto>? clear = null, Func<bool>? canApply = null) where TSource : class, new() where TTarget : class, new() where TDto : class; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/LookupSession.cs#L107)

### ` Passero.Framework.NT.MasterDetailCoordinator<TMaster, TDetail> `

` public sealed class MasterDetailCoordinator<TMaster, TDetail> : IDisposable where TMaster : class, new() where TDetail : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L8)

Portable, explicit master/detail coordination on the owning VM context. The application awaits RefreshAsync after a parent selection. No implicit async event handler, query, save or discard occurs. Borrowed ViewModels must outlive the coordinator. While stale, detail transitions are vetoed; the presentation must hide/disable stale rows. For deferred control edits pass a guard that reports whether the detail editor can be left.

- ` public MasterDetailCoordinator(ViewModel<TMaster> master, ViewModel<TDetail> detail, Func<TMaster, QuerySpec> query, IReadOnlyList<ForeignKeyBinding>? foreignKeys = null, Func<bool>? canLeaveDetail = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L19)
- ` public bool HasWritableKeyMapping { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L49)
- ` public bool IsRefreshing { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L50)
- ` public bool IsSynchronized { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L51)
- ` public async Task<OperationOutcome> RefreshAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L55)
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/MasterDetailCoordinator.cs#L155)

### ` Passero.Framework.NT.ModelDtoMap<TModel, TDto> `

` public sealed class ModelDtoMap<TModel, TDto> where TModel : class, new() where TDto : class `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L28)

Explicit bidirectional projection and staged reverse mapping. DTOs are caller-owned; the ViewModel remains the only editor and no repository operation is implicit.

- ` public ModelDtoMap(Func<TModel, TDto> project, params ModelDtoMember<TModel, TDto>[] reverse); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L33)
- ` public TDto Project(TModel model); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L43). Project a caller-provided snapshot; this is not a data-access API.
- ` public TDto ProjectCurrent(ViewModel<TModel> editor); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L50)
- ` public ExecutionResult Apply(ViewModel<TModel> editor, TModel expectedItem, TDto dto, bool allowExistingKeyEdit = false, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L64). Stage only declared reverse fields. The expected buffer must be the current one; resolve deferred UI edits first. Validation stays on the ViewModel; Save remains explicit.

### ` Passero.Framework.NT.ModelDtoMember<TModel, TDto> `

` public sealed class ModelDtoMember<TModel, TDto> where TModel : class, new() where TDto : class `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L6)

Explicit reverse mapping to a direct mapped property; no convention-based assignments.

- ` public static ModelDtoMember<TModel, TDto> Create<TValue>( Expression<Func<TModel, TValue>> model, Func<TDto, TValue> dto); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelDtoMap.cs#L15)

### ` Passero.Framework.NT.ModelField `

` public sealed record ModelField(PropertyInfo Property, string Column, bool Required, int? MaxLength, int? Precision, int? Scale, bool? Unicode, bool IsKey, bool IsComputed = false, bool IsIdentity = false, bool IsConcurrencyToken = false) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelField.cs#L11)

Database and validation facets derived from standard .NET and EF Core attributes.

- ` public bool IsReadOnly { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelField.cs#L15)

### ` Passero.Framework.NT.ModelValidationException `

` public sealed class ModelValidationException(IReadOnlyList<ValidationResult> errors) : ValidationException(string.Join("; ", errors.Select(e => e.ErrorMessage))) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelField.cs#L53)

- ` public IReadOnlyList<ValidationResult> Errors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ModelField.cs#L56)

### ` Passero.Framework.NT.OperationOutcome `

` public enum OperationOutcome `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)

- ` None ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` NoOp ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` Succeeded ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` Vetoed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` Canceled ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` Failed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` Committed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` RolledBack ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` CommitOutcomeUnknown ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` CommittedNeedsReload ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)
- ` RollbackFailed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L4)

### ` Passero.Framework.NT.OrmEngine `

` public enum OrmEngine `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L4)

- ` Dapper ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L4)
- ` EntityFrameworkCore ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L4)

### ` Passero.Framework.NT.PasseroAuthorizationException `

` public sealed class PasseroAuthorizationException() : UnauthorizedAccessException("The data operation is not authorized.") `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L40)


### ` Passero.Framework.NT.PasseroSession `

` public sealed class PasseroSession : IAsyncDisposable `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L22)

Explicit edit/persistence lifetime. The factory is borrowed; resources it creates through this session are owned by the session. Use one session per edit scope, not as a singleton. ViewModels remain owner-context confined; direct repository consumers must finish their work before closing.

- ` public PasseroSession(PasseroSessionContext context, IRepositoryFactory factory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L34)
- ` public PasseroSessionContext Context { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L42)
- ` public CancellationToken LifetimeToken { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L43)
- ` public bool IsClosing { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L44)
- ` public bool SupportsSqlQueries { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L45)
- ` public bool SupportsUnitOfWork { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L46)
- ` public IPasseroRepository<T> CreateRepository<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L59). Returns the actual repository, preserving IPartialUpdateRepository/ISqlQueryRepository capabilities.
- ` public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L68)
- ` public ViewModel<T> CreateViewModel<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L79)
- ` public ViewModel<T> CreateViewModel<T>(IEntityRuntime<T> metadata) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L88)
- ` public TViewModel CreateViewModel<T, TViewModel>(Func<IPasseroRepository<T>, TViewModel> create) where T : class, new() where TViewModel : ViewModel<T>; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L103). Create a fresh specialized ViewModel with the exact repository owned by this session. The trusted factory may compose services but must not run or close the session.
- ` public UnitOfWork CreateUnitOfWork(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L123)
- ` public ValueTask DisposeAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L138)

### ` Passero.Framework.NT.PasseroSessionContext `

` public sealed record PasseroSessionContext `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L4)

Immutable host-supplied session identity. These identifiers are correlation context, not authorization.

- ` public PasseroSessionContext(Guid sessionId, string? subjectId = null, string? tenantId = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L6)
- ` public Guid SessionId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L13)
- ` public string? SubjectId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L14)
- ` public string? TenantId { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L15)
- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Session.cs#L16)

### ` Passero.Framework.NT.PasseroTelemetry `

` public static class PasseroTelemetry `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Telemetry.cs#L8)

Optional standard .NET instrumentation. No exporter, logger or external dependency. Only fixed operation/component/engine/outcome labels, duration and row counts are emitted.

- ` public const string ActivitySourceName = "Passero.Framework.NT"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Telemetry.cs#L10)
- ` public const string MeterName = "Passero.Framework.NT"; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Telemetry.cs#L11)

### ` Passero.Framework.NT.PersistenceCompletion `

` public sealed record PersistenceCompletion(PersistenceOperation Operation, OperationOutcome Outcome, Exception? Error, Exception? CleanupError) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L34)


### ` Passero.Framework.NT.PersistenceOperation `

` public sealed record PersistenceOperation(Guid Id, bool IsUnitOfWork) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L33)


### ` Passero.Framework.NT.QbeField<T> `

` public sealed class QbeField<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L12)

Explicit field allowlist and typed display accessor; no UI property discovery.

- ` public string Property { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L14)
- ` public string Caption { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L15)
- ` public Type ValueType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L16)
- ` public Func<T, object?> GetValue { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L17)
- ` public IReadOnlyList<FilterOperator> Operators { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L18)
- ` public IReadOnlyList<QbeLookupItem> LookupItems { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L19)
- ` public bool IsCode { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L22). Opt-in for codes stored in uppercase; affects literals, never database collation.
- ` public bool ExactText { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L25). Opt-in default equality instead of Contains for text grid input.
- ` public QbeField(string property, string caption, Type valueType, Func<T, object?> getValue, IEnumerable<QbeLookupItem>? lookupItems = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L27)
- ` public static QbeField<T> Create<TValue>(string property, Func<T, TValue> getValue, string? caption = null, IEnumerable<QbeLookupItem>? lookupItems = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L55)
- ` public static QbeField<T> CreateCode(string property, Func<T, string?> getValue, string? caption = null, IEnumerable<QbeLookupItem>? lookupItems = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L61)

### ` Passero.Framework.NT.QbeGroupInput `

` public sealed record QbeGroupInput(FilterMatch Match, IReadOnlyList<QbeInput> Rules, IReadOnlyList<QbeGroupInput> Groups) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L111)

Portable tree shared by native and compatibility query editors.


### ` Passero.Framework.NT.QbeInput `

` public sealed record QbeInput(string Property, FilterOperator Operator, string? Value = null, string? Upper = null, IReadOnlyList<string>? Values = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L107)

IN values are separate strings (never a comma-delimited SQL expression).


### ` Passero.Framework.NT.QbeLookupItem `

` public sealed record QbeLookupItem(string Value, string Caption) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L6)

Invariant literal and user-facing lookup caption, independent of persistence or UI.

- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L8)

### ` Passero.Framework.NT.QbePropertyMapping<TSource, TTarget> `

` public sealed class QbePropertyMapping<TSource, TTarget> where TSource : class, new() where TTarget : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L14)

- ` public static QbePropertyMapping<TSource, TTarget> Create<TValue>(Func<TSource, TValue> source, Expression<Func<TTarget, TValue>> target); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L22)

### ` Passero.Framework.NT.QbeQuery<T> `

` public sealed class QbeQuery<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L120)

Build a parameterizable QuerySpec from explicit fields. Fixed criteria are always ANDed.

- ` public IReadOnlyList<QbeField<T>> Fields { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L125)
- ` public bool IsProjection { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L126)
- ` public Func<DateOnly>? WorkDateProvider { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L130). Resolve relative date tokens against the application work date. Evaluated once per query build; null keeps the legacy literal-only behavior.
- ` public static QbeQuery<T> ForEntity(IEntityMetadata<T> metadata, IEnumerable<QbeField<T>>? fields = null, QuerySpec? fixedQuery = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L149)
- ` public static QbeQuery<T> ForEntity(IEnumerable<QbeField<T>>? fields = null, QuerySpec? fixedQuery = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L157)
- ` public static QbeQuery<T> ForProjection(IEnumerable<QbeField<T>> fields, QuerySpec? fixedQuery = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L160)
- ` public QuerySpec Build(IEnumerable<QbeInput> inputs, FilterMatch match = FilterMatch.All, IReadOnlyList<Sort>? sorts = null, int limit = 100, int offset = 0, CultureInfo? culture = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L163)
- ` public QuerySpec BuildTree(QbeGroupInput root, IReadOnlyList<Sort>? sorts = null, int limit = 100, int offset = 0, CultureInfo? culture = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L180). Translate nested UI rules; empty groups contribute no predicate.
- ` public SqlQuerySpec Compose(SqlQuerySpec source, QuerySpec query, DatabaseProvider provider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L218)

### ` Passero.Framework.NT.QbeReport<T> `

` public sealed class QbeReport<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L73)

Report definition and execution. Primary criteria come from F11; secondary queries stay independent. Instances are intended for one UI/session, not concurrent rendering.

- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L79)
- ` public string Description { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L80)
- ` public string Template { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L81)
- ` public string PrimaryDataSetName { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L82)
- ` public QbeSession<T> Session { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L83)
- ` public IReadOnlyList<QbeReportFormat> Formats { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L84)
- ` public IReadOnlyDictionary<string, IReadOnlyList<string>> Parameters { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L85)
- ` public bool HasOutputPolicy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L86)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L87)
- ` public event EventHandler<QbeReportRenderingEventArgs>? ReportRenderRequest; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L88)
- ` public event EventHandler<QbeReportRenderedEventArgs>? ReportAfterRender; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L89)
- ` public QbeReport(string name, string description, string template, string primaryDataSetName, QbeSession<T> session, IQbeReportRenderer renderer, IEnumerable<QbeReportDataSet>? secondary = null, IReadOnlyDictionary<string, IReadOnlyList<string>>? parameters = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L91)
- ` public QbeReport(string name, string description, string template, string primaryDataSetName, QbeSession<T> session, IQbeReportRenderer renderer, IEnumerable<QbeReportDataSet>? secondary, IReadOnlyDictionary<string, IReadOnlyList<string>>? parameters, IReportOutputPolicy? outputPolicy); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L96)
- ` public bool CanOutput(QbeReportFormat format, ReportOutputAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L129). Advisory format availability, rechecked at execution boundaries. Policy exceptions deny.
- ` public IReadOnlyList<QbeReportFormat> AvailableFormats(ReportOutputAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L137)
- ` public void EnsureOutputAllowed(QbeReportFormat format, ReportOutputAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L140)
- ` public Task<QbeReportOutput> RenderAsync(QuerySpec query, QbeReportFormat format, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L148). Raw output bytes are an export. Use a trusted QuerySpec built by Session.Definition.
- ` public Task<QbeReportOutput> RenderForAsync(QuerySpec query, QbeReportFormat format, ReportOutputAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L152). Render for a specified application output boundary, not a native viewer.
- ` public Task<QbeReportRequest> PresentNativeAsync(QuerySpec query, QbeReportFormat format, Func<QbeReportRequest, CancellationToken, Task> present, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L169). Present native report data once, without an unnecessary PDF/other export.

### ` Passero.Framework.NT.QbeReportData `

` public sealed record QbeReportData(string Name, Type RowType, object Rows, int Count) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L6)

A named, typed snapshot for a renderer. No database or UI dependency.


### ` Passero.Framework.NT.QbeReportDataSet `

` public sealed class QbeReportDataSet `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L13)

Secondary dataset using independently configured F11 criteria and repository authorization.

- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L15)
- ` public static QbeReportDataSet Create<T>(string name, QbeSession<T> session, QuerySpec trustedQuery) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L24)

### ` Passero.Framework.NT.QbeReportFormat `

` public sealed record QbeReportFormat(string Name, string Extension, string MediaType) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L36)

- ` public static QbeReportFormat Pdf { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L38)
- ` public static QbeReportFormat Excel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L39)
- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L40)

### ` Passero.Framework.NT.QbeReportOutput `

` public sealed record QbeReportOutput(QbeReportRequest Request, byte[] Bytes) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L54)


### ` Passero.Framework.NT.QbeReportRenderedEventArgs `

` public sealed class QbeReportRenderedEventArgs(QbeReportRequest? request, QbeReportOutput? output, Exception? error, bool presented = false) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L62)

- ` public QbeReportRequest? Request { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L64)
- ` public QbeReportOutput? Output { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L65)
- ` public Exception? Error { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L66)
- ` public bool Presented { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L67)
- ` public bool Success { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L68)

### ` Passero.Framework.NT.QbeReportRenderingEventArgs `

` public sealed class QbeReportRenderingEventArgs(QbeReportRequest request) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L56)

- ` public QbeReportRequest Request { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L58)
- ` public bool Cancel { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L59)

### ` Passero.Framework.NT.QbeReportRequest `

` public sealed record QbeReportRequest(string Name, string Template, QbeReportFormat Format, IReadOnlyDictionary<string, QbeReportData> DataSets, IReadOnlyDictionary<string, IReadOnlyList<string>>? Parameters = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeReport.cs#L43)


### ` Passero.Framework.NT.QbeResult<T> `

` public sealed record QbeResult<T>(QbeResultMode Mode, IReadOnlyList<T> Rows, QuerySpec? Query, bool TargetApplied, Exception? CallbackError = null) where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L11)


### ` Passero.Framework.NT.QbeResultMode `

` public enum QbeResultMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L5)

- ` BoundControls = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L7)
- ` SingleRowSQLQuery = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L7)
- ` AllRowsSQLQuery = 2 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L7)
- ` MultipleRowsSQLQuery = 3 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L8)
- ` MultipleRowsItems = 4 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L8)
- ` SingleRowItem = 5 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L8)
- ` AllRowsItems = 6 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L8)

### ` Passero.Framework.NT.QbeResultTarget<T> `

` public sealed class QbeResultTarget<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L75)

Explicit destination for a query reload or a bound-control lookup, independent of UI platform.

- ` public static QbeResultTarget<T> ForQuery<TTarget>(ViewModel<TTarget> target, QbeTargetMapping<T, TTarget> mapping, QuerySpec? scope = null, Action? flushEditors = null, Func<bool>? canApply = null) where TTarget : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L84)
- ` public static QbeResultTarget<T> ForEdit<TTarget>(ViewModel<TTarget> target, TTarget expectedItem, QbeTargetMapping<T, TTarget> mapping, Action? flushEditors = null, Func<bool>? canApply = null) where TTarget : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L107)
- ` public static QbeResultTarget<T> ForControls(Action<T> apply); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L133)

### ` Passero.Framework.NT.QbeRuleSetJson `

` public static class QbeRuleSetJson `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeRuleSetJson.cs#L8)

Portable, bounded JSON rule sets using the PasseroFramework.Dev condition/rules format. Only literals and registered field/operator keys are represented, never executable SQL.

- ` public static string OperatorKey(FilterOperator op); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeRuleSetJson.cs#L15)
- ` public static string Serialize(QbeGroupInput root); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeRuleSetJson.cs#L39)
- ` public static QbeGroupInput Deserialize(string json); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeRuleSetJson.cs#L87)

### ` Passero.Framework.NT.QbeSelectionMode `

` public enum QbeSelectionMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L272)

Explicit row acceptance is distinct from applying a filter to a ViewModel.

- ` Single ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L272)
- ` Multiple ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L272)

### ` Passero.Framework.NT.QbeSession<T> `

` public sealed class QbeSession<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L275)

One UI-context search session; preview does not modify the target ViewModel.

- ` public QbeQuery<T> Definition { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L286)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L287)
- ` public bool HasTarget { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L288)
- ` public QbeSession(QbeQuery<T> definition, IPasseroRepository<T> repository, ViewModel<T>? target = null, Action? flushEditors = null, Func<bool>? canApply = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L290)
- ` public QbeSession(QbeQuery<T> definition, ISqlQueryRepository<T> repository, SqlQuerySpec source, DatabaseProvider provider, ViewModel<T>? target = null, Action? flushEditors = null, Func<bool>? canApply = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L301)
- ` public async Task<IReadOnlyList<T>> PreviewAsync(QuerySpec query, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L313)
- ` public IReadOnlyList<T> SelectRows(IReadOnlyList<T> preview, IEnumerable<int> positions, QbeSelectionMode mode); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L335). Accept rows from the latest successful preview only, in preview order. No persistence, target VM mutation or second query occurs.
- ` public async Task<ExecutionResult<QbeResult<T>>> CompleteResultAsync(QbeResultMode mode, IReadOnlyList<T>? preview = null, IEnumerable<int>? positions = null, QuerySpec? query = null, QbeResultTarget<T>? target = null, Func<QbeResult<T>, CancellationToken, Task>? callback = null, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L364)
- ` public async Task<OperationOutcome> ApplyAsync(QuerySpec query, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L439)
- ` public void Cancel(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L482)

### ` Passero.Framework.NT.QbeTargetMapping<TSource, TTarget> `

` public sealed class QbeTargetMapping<TSource, TTarget> where TSource : class, new() where TTarget : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L35)

- ` public QbeTargetMapping(params QbePropertyMapping<TSource, TTarget>[] members); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L39)
- ` public QuerySpec BuildQuery(IReadOnlyList<TSource> rows, QuerySpec? scope = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeResults.cs#L48)

### ` Passero.Framework.NT.QbeValidationException `

` public sealed class QbeValidationException(string property, string message, Exception? inner = null) : ArgumentException(message, property, inner) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L113)

- ` public string Property { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QbeQuery.cs#L116)

### ` Passero.Framework.NT.QueryBuilder<T> `

` public sealed class QueryBuilder<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L29)

- ` public QueryBuilder<T> Where(Criterion criterion); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L35)
- ` public QueryBuilder<T> OrderBy(string property, bool descending = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L41)
- ` public QueryBuilder<T> Page(int offset, int limit); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L46)
- ` public QueryBuilder<T> Seek(int limit, params object?[] after); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L51)
- ` public QuerySpec Build(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L57)
- ` public static KeysetPage Cursor(T last, QuerySpec query); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L60). Extract a continuation cursor including implicitly appended primary keys.
- ` public static KeysetPage Cursor(T last, QuerySpec query, IEntityMetadata<T> metadata); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L71). Extract a continuation cursor using explicitly supplied metadata without property discovery.
- ` public SqlQuerySpec Compose(SqlQuerySpec source, DatabaseProvider provider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L83). Compose outside a trusted SELECT (including joins, unions and aggregates).

### ` Passero.Framework.NT.QueryCompiler<T> `

` public static class QueryCompiler<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L89)

Common validation and lowering: IN, BETWEEN and seek become ordinary boolean predicates.

- ` public static CompiledQuery ForEntity(QuerySpec query); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L91)
- ` public static CompiledQuery ForEntity(QuerySpec query, IEntityMetadata<T> metadata); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L99). Validate and lower an entity query without reflection-based property discovery.
- ` public static bool IsLiteralSearch(FilterOperator op); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L221)
- ` public static string LiteralPattern(Filter filter, bool sqlServer); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L224)
- ` public static string Render(Criterion? predicate, Func<string, string> column, Func<object, string> bind, Func<string, PropertyInfo> property, bool sqlServer = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L234)
- ` public static SqlQuerySpec Compose(SqlQuerySpec source, QuerySpec query, DatabaseProvider provider); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/QueryBuilder.cs#L257)

### ` Passero.Framework.NT.QuerySpec `

` public sealed record QuerySpec(int Offset = 0, int Limit = 100, IReadOnlyList<Filter>? Filters = null, IReadOnlyList<Sort>? Sorts = null, FilterMatch Match = FilterMatch.All) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L11)

- ` public Criterion? Criteria { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L14)
- ` public KeysetPage? Keyset { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L15)
- ` public bool UsesAdvancedCriteria { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L16)

### ` Passero.Framework.NT.RecordLookup<T> `

` public sealed class RecordLookup<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L9)

Portable exact-match lookup. The repository is borrowed and enforces its normal authorization and scope. Empty keys never execute a query; multiple matches never select an arbitrary row. Callers own the input/editor mapping and repository lifetime.

- ` public RecordLookup(IPasseroRepository<T> repository, IEntityMetadata<T>? metadata = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L14)
- ` public Task<LookupResult<T>> FindAsync(string property, object? value, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L20)
- ` public Task<LookupResult<T>> FindAsync(IReadOnlyList<Filter> key, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L23)
- ` public Task<LookupResult<T>> FindScopedAsync(IReadOnlyList<Filter> key, QuerySpec scope, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RecordLookup.cs#L26)

### ` Passero.Framework.NT.ReportOutputAccess `

` public sealed record ReportOutputAccess(string ReportName, ReportOutputAction Action, QbeReportFormat Format) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L6)


### ` Passero.Framework.NT.ReportOutputAction `

` public enum ReportOutputAction `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L4)

Application output boundary. NativePreview grants the capabilities of the supplied viewer.

- ` Preview ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L4)
- ` Export ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L4)
- ` NativePreview ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L4)

### ` Passero.Framework.NT.ReportOutputSelection `

` public static class ReportOutputSelection `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L16)

Preview is restricted to rendered PDF/HTML. Native viewers can consume dataset requests without an intermediate document; export supports any advertised renderer format.

- ` public static bool Supports(QbeReportFormat format, ReportOutputAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L18)
- ` public static QbeReportFormat? PreferredPreview(IEnumerable<QbeReportFormat> choices, bool preferHtml); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ReportOutputPolicy.cs#L25)

### ` Passero.Framework.NT.RepositoryExecutionResults `

` public static class RepositoryExecutionResults `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L11)

Opt-in result APIs for native and custom repositories; existing throwing methods are unchanged.

- ` public static Task<ExecutionResult<IReadOnlyList<T>>> QueryWithResultAsync<T>(this IPasseroRepository<T> repository, QuerySpec query, CancellationToken ct = default) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L13)
- ` public static Task<ExecutionResult<IReadOnlyList<T>>> QuerySqlWithResultAsync<T>(this ISqlQueryRepository<T> repository, SqlQuerySpec query, CancellationToken ct = default) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L17)
- ` public static async Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync<T>(this IPasseroRepository<T> repository, IReadOnlyList<Change<T>> changes, CancellationToken ct = default) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L21)
- ` public static async Task<ExecutionResult> ApplyWithResultAsync<T>(this IPasseroRepository<T> repository, IReadOnlyList<Change<T>> changes, CancellationToken ct = default) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L34)
- ` public static async Task<ExecutionResult<IReadOnlyList<T>>> ApplyChangedWithResultAsync<T>(this IPartialUpdateRepository<T> repository, IReadOnlyList<Change<T>> changes, CancellationToken ct = default) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RepositoryExecutionResult.cs#L48)

### ` Passero.Framework.NT.ResponsiveLayout `

` public static class ResponsiveLayout `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ResponsiveLayout.cs#L7)

Calculates a wrapping layout without physical DPI assumptions or rounding drift. The host supplies the available inner logical width and spacing in the same units.

- ` public static ResponsiveLayoutPlan Calculate(int availableWidth, int minimumItemWidth, int gap, int maximumColumns = 4); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ResponsiveLayout.cs#L9)

### ` Passero.Framework.NT.ResponsiveLayoutPlan `

` public sealed record ResponsiveLayoutPlan(int Columns, int ItemWidth, int Gap) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ResponsiveLayout.cs#L3)


### ` Passero.Framework.NT.RollbackFailedException `

` public sealed class RollbackFailedException(Exception inner, Exception cleanup) : InvalidOperationException("Rollback failed. Reconcile persisted state before retrying.", inner) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L25)

- ` public Exception CleanupError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L28)

### ` Passero.Framework.NT.RowScope `

` public sealed record RowScope(string Property, object Value) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L8)

One mandatory integral equality predicate. Numeric scope keys avoid cross-provider collation ambiguity.

- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Security.cs#L10)

### ` Passero.Framework.NT.RowsChangeKind `

` public enum RowsChangeKind `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L3)

- ` Reset ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L3)
- ` Insert ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L3)
- ` Replace ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L3)
- ` Remove ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L3)

### ` Passero.Framework.NT.RowsChangedEventArgs `

` public sealed class RowsChangedEventArgs : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L8)

Positional delta of committed rows, not of the editable current buffer. Reset invalidates all positions; insert/replace use new positions, remove uses the old position. No row objects are exposed. Re-read the necessary window using GetModelItems.

- ` public RowsChangeKind Kind { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L18)
- ` public long Revision { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L19)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L20)
- ` public IReadOnlyList<int> Positions { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/RowsChanged.cs#L21)

### ` Passero.Framework.NT.ScaffoldFile `

` public sealed record ScaffoldFile(string Name, string Content) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L10)


### ` Passero.Framework.NT.ScaffoldOptions `

` public sealed record ScaffoldOptions(ScaffoldPlatform Platform, string Namespace, string? Name = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L8)


### ` Passero.Framework.NT.ScaffoldPlatform `

` public enum ScaffoldPlatform `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L6)

- ` WinFormsNT ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L6)
- ` Wisej ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/FormScaffolder.cs#L6)

### ` Passero.Framework.NT.ScalarConversion `

` public static class ScalarConversion `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L6)

Culture-explicit scalar conversion for application data and editors, without reflection-based object mapping.

- ` public static bool IsNumeric(Type type); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L8)
- ` public static object? ConvertTo(object? value, Type destination, CultureInfo? culture = null, bool emptyTextAsNull = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L20). Null/DBNull are accepted only for nullable/reference destinations. Empty text becomes null for nullable non-string destinations only when requested. Default culture is invariant; enum names/numeric values follow Enum.Parse semantics.
- ` public static T? ConvertTo<T>(object? value, CultureInfo? culture = null, bool emptyTextAsNull = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L73)
- ` public static bool TryConvertTo<T>(object? value, out T? converted, CultureInfo? culture = null, bool emptyTextAsNull = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ScalarConversion.cs#L76)

### ` Passero.Framework.NT.SchemaAdministration `

` public sealed class SchemaAdministration `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L13)

Explicit privileged administration, independent of sessions, ORM factories and row grants. The trusted host supplies a fresh, closed connection for every authorized operation.

- ` public SchemaAdministration(DatabaseProvider provider, Func<DbConnection> connectionFactory, PasseroSessionContext identity, ISchemaAuthorizationPolicy policy, int commandTimeout = 30); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L19)
- ` public DatabaseProvider Provider { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L31)
- ` public int CommandTimeout { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L32)
- ` public Task<ExecutionResult> PingAsync(CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L35). Open a fresh connection and execute a provider-specific read-only health probe.
- ` public Task<ExecutionResult> ExecuteAsync(SchemaPlan plan, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaAdministration.cs#L40). Execute exactly one plan. No automatic retries, transactions spanning DDL or destructive commands.

### ` Passero.Framework.NT.SchemaOperation `

` public enum SchemaOperation `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L7)

Administrative permissions are independent of repository row/member permissions.

- ` Probe ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L7)
- ` CreateSchema ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L7)
- ` CreateTable ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L7)

### ` Passero.Framework.NT.SchemaPlan `

` public sealed class SchemaPlan `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L13)

One immutable, provider-specific, create-only DDL statement. Planning never opens a connection.

- ` public SchemaRequest Request { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L22)
- ` public string Statement { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L23)
- ` public IReadOnlyList<string> Warnings { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L24)

### ` Passero.Framework.NT.SchemaPlanner `

` public static class SchemaPlanner `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L28)

Plans initial tables from NT metadata, not arbitrary SQL or EF migration internals.

- ` public static SchemaPlan CreateSchema(DatabaseProvider provider, string schema); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L32). Plan a namespace on SQL Server, PostgreSQL or MySQL (where a schema is a database). Oracle users and SQLite attached databases have different lifecycles and are not created here.
- ` public static SchemaPlan CreateTable<T>(DatabaseProvider provider) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L41)
- ` public static SchemaPlan CreateTable<T>(DatabaseProvider provider, IEntityMetadata<T> metadata) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L46). Explicit metadata also supports generated/AOT callers. A schema must already exist. No IF NOT EXISTS: an existing object is not proof of schema compatibility.

### ` Passero.Framework.NT.SchemaRequest `

` public sealed record SchemaRequest(DatabaseProvider Provider, SchemaOperation Operation, string? Schema, string? Table, Type? ModelType) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SchemaPlanner.cs#L9)


### ` Passero.Framework.NT.Sort `

` public sealed record Sort(string Property, bool Descending = false) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L10)


### ` Passero.Framework.NT.SqlProjection<T> `

` public static class SqlProjection<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L138)

Custom SQL result columns use CLR property names, not physical table column names.

- ` public static IReadOnlyList<PropertyInfo> Properties { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L140)

### ` Passero.Framework.NT.SqlQueryParameter `

` public sealed record SqlQueryParameter(string Name, object? Value, DbType? Type = null, int? Size = null, byte? Precision = null, byte? Scale = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L8)

Input-only parameter; Name excludes the provider-specific marker (@ or :).

- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L11)

### ` Passero.Framework.NT.SqlQuerySpec `

` public sealed class SqlQuerySpec `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L15)

Developer-authored, single SELECT/CTE with separately bound values. Not a SQL sandbox.

- ` public string CommandText { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L18)
- ` public IReadOnlyList<SqlQueryParameter> Parameters { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L19)
- ` public int? CommandTimeout { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L20)
- ` public SqlQuerySpec(string commandText, IEnumerable<SqlQueryParameter>? parameters = null, int? commandTimeout = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L22)
- ` public override string ToString(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/SqlQuery.cs#L48)

### ` Passero.Framework.NT.StringListHelper `

` public static class StringListHelper `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/StringListHelper.cs#L4)

DEV comma/semicolon list convention for application metadata, not CSV or ACLs.

- ` public static List<string> ConvertToList(string? value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/StringListHelper.cs#L6)
- ` public static string ConvertToString(IEnumerable<string>? list); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/StringListHelper.cs#L10)

### ` Passero.Framework.NT.TabularColumn<T> `

` public sealed class TabularColumn<T> `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L7)

Explicit projection column. The accessor is supplied by the caller or NT metadata.

- ` public TabularColumn(string name, Type valueType, Func<T, object?> getValue); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L9)
- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L18)
- ` public Type ValueType { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L19)
- ` public Func<T, object?> GetValue { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L20)
- ` public static TabularColumn<T> Create<TValue>(string name, Func<T, TValue> getValue); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L22)

### ` Passero.Framework.NT.TabularData `

` public static class TabularData `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L44)

Transforms already-authorized caller-owned data; never queries a repository.

- ` public static IReadOnlyList<TabularColumn<T>> EntityColumns<T>(IEnumerable<string>? members = null, bool useMappedNames = false, IEntityMetadata<T>? metadata = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L47). Mapped model columns in metadata or explicit member order, using CLR member names by default.
- ` public static DataTable ToDataTable<T>(IEnumerable<T> rows, IEnumerable<TabularColumn<T>> columns, string tableName = "", CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L58). Materialize a detachable DataTable. Enum columns use their underlying integral type; nullable types become nullable DataColumns, and binary data is copied.
- ` public static async Task WriteCsvAsync<T>(TextWriter writer, IEnumerable<T> rows, IEnumerable<TabularColumn<T>> columns, char delimiter = ',', CultureInfo? culture = null, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L93). Stream CSV to a caller-owned writer. An exception/cancellation can leave partial output. Cells and headers are quoted and untrusted text is protected from spreadsheet formula prefixes.
- ` public static async Task WriteCsvAsync(TextWriter writer, DataTable table, char delimiter = ',', CultureInfo? culture = null, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/TabularData.cs#L112). Stream an existing DataTable using its declared column order.

### ` Passero.Framework.NT.TransitionFinishedEventArgs `

` public sealed class TransitionFinishedEventArgs(ViewModelTransition transition, OperationOutcome outcome, Exception? error) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L15)

- ` public ViewModelTransition Transition { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L17)
- ` public OperationOutcome Outcome { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L18)
- ` public Exception? Error { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L19)
- ` public ExecutionResult? ExecutionResult { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L20)

### ` Passero.Framework.NT.TransitionRequestEventArgs `

` public sealed class TransitionRequestEventArgs(ViewModelTransition transition, int? targetPosition = null) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L6)

- ` public ViewModelTransition Transition { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L8)
- ` public int? TargetPosition { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L9)
- ` public bool IsVetoed { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L11)
- ` public void Veto(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L12)

### ` Passero.Framework.NT.UnitOfWork `

` public abstract class UnitOfWork : IAsyncDisposable `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L67)

Single-use, ordered, multi-model persistence. All operations execute within one provider-owned transaction. No implicit retry, no provisional results.

- ` public PasseroSessionContext? SessionContext { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L75)
- ` public UnitOfWorkState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L87)
- ` public Exception? Failure { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L88)
- ` public ExecutionResult? LastExecutionResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L89)
- ` public IPersistenceInterceptor? PersistenceInterceptor { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L90)
- ` public Exception? CleanupError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L92). Rollback/disposal failure, if any; never hides the primary failure or changes a known commit.
- ` protected abstract Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L106)
- ` protected OrmEngine? TelemetryEngine { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L107)
- ` public UnitOfWorkResult<T> Enqueue<T>(IReadOnlyList<Change<T>> changes) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L132). Queue a batch of one model; capture independent input and original snapshots immediately.
- ` public UnitOfWorkResult<TChild> EnqueueDependent<TParent, TChild>( UnitOfWorkResult<TParent> parent, int parentIndex, IReadOnlyList<Change<TChild>> changes, params ForeignKeyBinding[] bindings) where TParent : class, new() where TChild : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L147). Queue child inserts/updates linked to a previously queued parent row. Copies the complete persisted parent key into each child before validation/write, without exposing provisional results or modifying caller objects or original shadows.
- ` public void Rollback(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L222). Discard queued changes before any database connection is opened.
- ` public async Task CommitAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L234)
- ` public async Task<ExecutionResult> CommitWithResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L315). Commit once and return the actual terminal result, without hiding an uncertain commit or cleanup failure.
- ` public ValueTask DisposeAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L352)

### ` Passero.Framework.NT.UnitOfWork.IUnitOfWorkTransaction `

` protected interface IUnitOfWorkTransaction : IAsyncDisposable `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L94)

- ` Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, CancellationToken ct) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L96)
- ` Task<IReadOnlyList<T>> ApplyAsync<T>(IReadOnlyList<Change<T>> changes, Func<CancellationToken, ValueTask>? validated, CancellationToken ct) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L99)
- ` void RecheckAuthorization(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L101)
- ` Task CommitAsync(CancellationToken ct); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L102)
- ` Task RollbackAsync(CancellationToken ct); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L103)

### ` Passero.Framework.NT.UnitOfWorkResult<T> `

` public sealed class UnitOfWorkResult<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L17)

Access to detached results only after the entire unit commits.

- ` public bool IsCommitted { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L31)
- ` public IReadOnlyList<T> Values { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L32)

### ` Passero.Framework.NT.UnitOfWorkState `

` public enum UnitOfWorkState `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L3)

- ` Pending ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L5)
- ` Committing ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L5)
- ` Committed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L5)
- ` RolledBack ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L5)
- ` Failed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L5)
- ` CommitOutcomeUnknown ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/UnitOfWork.cs#L5)

### ` Passero.Framework.NT.UpdateMode `

` public enum UpdateMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L6)

- ` AllWritable ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L6)
- ` ChangedColumns ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Repository.cs#L6)

### ` Passero.Framework.NT.ViewModel<T> `

` public partial class ViewModel<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EditorMetadata.cs#L3)

- ` public IEntityMetadata<T> Metadata { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EditorMetadata.cs#L6). The exact metadata selected for this editor, including generated metadata.
- ` public bool CanEditMember(string member, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/EditorMetadata.cs#L9). Advisory editor permission; persistence still independently enforces row and member grants.

` public partial class ViewModel<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L16)

- ` public bool IsCollectionEditing { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L23)
- ` public event EventHandler? CollectionRowsChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L25). Working-list structure/buffer replacement, distinct from committed RowsChanged.
- ` public CollectionRowState GetCollectionRowState(int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L29)
- ` public T? GetCollectionRowShadow(int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L40). Original of a working position, even after other positions were removed.
- ` public IReadOnlyList<int> GetDeletedCollectionPositions(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L49). Positions in ModelItemsShadow that are staged for deletion.
- ` public void BeginCollectionEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L117). Opt in on a clean mapped editor. ModelItems then exposes live working row references; ModelItemsShadow remains detached committed snapshots.
- ` public void EndCollectionEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L134). Return to single-record mode, only after saving or undoing collection edits.
- ` public void NotifyCollectionEdited(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L207). Notify after user edits, including plain POCO or in-place mutable-value edits. Validation of all changed rows is performed by GetCollectionValidationErrors and Save.
- ` public IReadOnlyList<CollectionRowError> GetCollectionValidationErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L217). Validate all inserted or changed live rows, without writing or changing selection.
- ` public void UndoCollectionRow(int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L232). Restore one working row from its original, or discard a new row.
- ` public void RestoreCollectionRow(int originalPosition); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L257). Restore a staged deletion by its position in ModelItemsShadow (not working position).
- ` public void UndoCollectionChanges(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L277). Discard all collection changes, including staged inserts and deletes, without I/O.
- ` public async Task<int> SaveCollectionAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.CollectionEditing.cs#L293). Atomically persist all staged deletes, changed-column updates and inserts. Results are published only after the single repository transaction commits.

` public partial class ViewModel<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L3)

- ` public Task<ExecutionResult> LoadWithResultAsync(QuerySpec? query = null, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L6). Result-based counterparts of existing commands. Legacy methods keep throwing.
- ` public Task<ExecutionResult> LoadSqlWithResultAsync(SqlQuerySpec query, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L9)
- ` public Task<ExecutionResult> ReloadWithResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L12)
- ` public Task<ExecutionResult> ReconcileWithResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L15)
- ` public Task<ExecutionResult> SaveWithResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L18)
- ` public Task<ExecutionResult> DeleteWithResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L21)
- ` public Task<ExecutionResult<int>> SaveBatchWithResultAsync(IReadOnlyList<BatchEdit<T>> edits, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L24)
- ` public Task<ExecutionResult<int>> SaveCollectionWithResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L27)
- ` public Task<ExecutionResult> ExecuteWithResultAsync(ViewModelCommand command, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.ExecutionResult.cs#L30)

` public partial class ViewModel<T> : INotifyPropertyChanged, INotifyPropertyChanging, INotifyDataErrorInfo, IAsyncDisposable, ISessionEditLifetime, IViewModel where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L13)

UI-thread confined edit session, independent of both ORM and UI platform.

- ` public ViewModel(IPasseroRepository<T> repository); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L17)
- ` public ViewModel(IPasseroRepository<T> repository, IEntityRuntime<T> metadata); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L18)
- ` public PasseroSessionContext? SessionContext { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L39)
- ` public bool IsDisposed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L40)
- ` public IPasseroRepository<T> Repository { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L52)
- ` public event PropertyChangedEventHandler? PropertyChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L53)
- ` public event PropertyChangingEventHandler? PropertyChanging; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L54)
- ` public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L55)
- ` public event EventHandler? CommandsChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L56)
- ` public event EventHandler<RowsChangedEventArgs>? RowsChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L58). Opt-in committed collection deltas; legacy property notifications remain unchanged.
- ` public long RowsRevision { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L59)
- ` public event Action<T>? InitializingNewItem; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L61). Trusted initialization of the staged New buffer before publication. Throwing aborts AddNew.
- ` public event EventHandler<TransitionRequestEventArgs>? TransitionRequested; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L62)
- ` public event EventHandler<TransitionFinishedEventArgs>? TransitionFinished; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L63)
- ` public event EventHandler? ValidationStarted; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L64)
- ` public event EventHandler? ValidationCompleted; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L65)
- ` public OperationOutcome LastOutcome { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L66)
- ` public ExecutionResult? LastExecutionResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L67)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L69)
- ` public bool RequiresReconciliation { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L70)
- ` public ViewModelOperation Operation { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L71)
- ` public Exception? LastOperationError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L72)
- ` public bool WasOperationCanceled { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L73)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L74)
- ` public ViewModelState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L75)
- ` public IReadOnlyList<string> ChangedMembers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L78)
- ` public bool CanAccess(DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L80)
- ` public bool CanExecute(ViewModelCommand command); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L81)
- ` public Task ExecuteAsync(ViewModelCommand command, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L97). Dispatch a command without async-void or platform-specific dependencies.
- ` public void BeginEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L119)
- ` public void EditCurrent(T expectedItem, Action<T> edit); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L131). Atomically stage a multi-member application edit, for example a lookup result. The caller supplies the buffer identity captured when the selection opened and resolves any deferred UI editor values before calling. No repository write occurs.
- ` public void CancelEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L158)
- ` public void CancelOperation(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L159)
- ` public IReadOnlyList<T> ModelItems { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L165)
- ` public IReadOnlyList<T> GetModelItems(int offset, int count); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L168). In normal mode, detached committed snapshots. In collection editing mode, a bounded array of live working-row references. Neither exposes committed objects.
- ` public T GetModelItem(int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L179). One detached committed row in normal mode, or the live working row in collection mode.
- ` public IReadOnlyList<T> GetModelItemsShadow(int offset, int count); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L185)
- ` public int CommittedCount { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L197). Committed row count. In ordinary mode observe Count or RowsChanged; collection mode also publishes CommittedCount with committed row resets.
- ` public T GetCommittedModelItem(int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L198)
- ` public T? ModelItem { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L204)
- ` public T? ModelItemShadow { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L206). Independent copy of the current committed snapshot; null for an unsaved new row.
- ` public IReadOnlyList<T> ModelItemsShadow { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L208). Independent copies of the committed loaded rows, in ViewModel order.
- ` public int Position { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L209)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L210)
- ` public bool AddNewState { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L211)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L212)
- ` public bool IsDirty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L213)
- ` public bool HasCurrent { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L214)
- ` public QuerySpec CurrentQuery { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L215)
- ` public SqlQuerySpec? CurrentSqlQuery { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L216)
- ` public bool IsReadOnlyQuery { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L217)
- ` protected void Notify([CallerMemberName] string? name = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L238)
- ` public void MoveAt(int index); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L380)
- ` public void ClearLoadedRows(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L388). Clear the loaded buffers without issuing a database query or changing the query scope. Pending edits and uncertain commits must be resolved first.
- ` public void MoveFirst(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L406)
- ` public void MoveLast(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L407)
- ` public void MoveNext(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L408)
- ` public void MovePrevious(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L409)
- ` public virtual void AddNew(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L410)
- ` public void Undo(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L430)
- ` public IEnumerable GetErrors(string? propertyName); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L437)
- ` public IReadOnlyList<string> GetModelErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L443). Only object-level errors; GetErrors(null) remains the aggregate of all members.
- ` public IReadOnlyList<ValidationResult> ValidateCurrent(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L467)
- ` public void NotifyEdited(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L482). Call after changing a detached POCO, including in-place changes to byte arrays.
- ` public Task LoadAsync(QuerySpec? query = null, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L567)
- ` public Task LoadSqlAsync(SqlQuerySpec query, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L619). Load a full mapped row projection. Arbitrary/projection-only DTOs should use a query repository directly.
- ` public Task ReloadAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L654)
- ` public Task ReconcileAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L658). Explicitly discard the uncertain local buffer only after a successful reload.
- ` public Task SaveAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L666)
- ` public BatchEdit<T> CreateBatchEdit(int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L697). Create independent original and editable buffers for a loaded position.
- ` public async Task<int> SaveBatchAsync(IReadOnlyList<BatchEdit<T>> edits, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L709). Save changed rows in one transaction. Unchanged rows are skipped; no buffers or shadows are published until the repository returns committed rows.
- ` public Task DeleteAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L767)
- ` public ValueTask DisposeAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L802). Close on the owning context, cancel pending work, await its terminal publication, detach subscribers. The repository is borrowed and never disposed by the ViewModel.

### ` Passero.Framework.NT.ViewModelCommand `

` public enum ViewModelCommand `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)

- ` First ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Last ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Next ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Previous ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` AddNew ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Edit ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Save ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Undo ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` Reload ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)
- ` CancelOperation ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L10)

### ` Passero.Framework.NT.ViewModelOperation `

` public enum ViewModelOperation `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)

- ` None ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)
- ` Load ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)
- ` Reload ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)
- ` Save ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)
- ` SaveBatch ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)
- ` SaveCollection ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L9)

### ` Passero.Framework.NT.ViewModelState `

` public enum ViewModelState `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L8)

- ` Empty ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L8)
- ` Browsing ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L8)
- ` Editing ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L8)
- ` Adding ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L8)
- ` ReadOnly ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/ViewModel.cs#L8)

### ` Passero.Framework.NT.ViewModelTransition `

` public enum ViewModelTransition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)

- ` Load ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Reload ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Move ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` AddNew ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Edit ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Undo ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Save ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` SaveBatch ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` Clear ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` BeginCollection ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` EndCollection ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` SaveCollection ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)
- ` RestoreCollectionRow ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Core/Lifecycle.cs#L3)

## Passero.Framework.NT.Dapper

### ` Passero.Framework.NT.Dapper.DapperRepository<T> `

` public sealed class DapperRepository<T> : ICollectionChangeRepository<T>, IExecutionResultRepository<T>, ISqlQueryRepository<T>, IRepositoryMemberAuthorization where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L20)

- ` public DapperRepository(DatabaseOptions options); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L25)
- ` public bool CanAccess(DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L31)
- ` public bool CanWriteMember(DataOperation operation, string member); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L32)
- ` public (string Sql, DynamicParameters Parameters) BuildQuery(QuerySpec query); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L35)
- ` public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L106)
- ` public Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L135)
- ` public async Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L138)
- ` public Task<IReadOnlyList<T>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L141)
- ` public Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L151)
- ` public Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L154)

### ` Passero.Framework.NT.Dapper.DapperRepositoryFactory `

` public sealed class DapperRepositoryFactory(DatabaseOptions options) : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAuthorizationBoundFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L12)

- ` public PasseroSessionContext? AuthorizationIdentity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L14)
- ` public IPasseroRepository<T> Create<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L15)
- ` public UnitOfWork CreateUnitOfWork(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L16)
- ` public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperRepository.cs#L17)

### ` Passero.Framework.NT.Dapper.DapperSqlQueryRepository<T> `

` public sealed class DapperSqlQueryRepository<T>(DatabaseOptions options) : ISqlQueryRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperSqlQueryRepository.cs#L5)

- ` public async Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperSqlQueryRepository.cs#L7)

### ` Passero.Framework.NT.Dapper.DapperUnitOfWork `

` public sealed class DapperUnitOfWork : UnitOfWork `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperUnitOfWork.cs#L6)

All model repositories share one physical connection and transaction.

- ` public DapperUnitOfWork(DatabaseOptions options); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperUnitOfWork.cs#L9)
- ` protected override async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/DapperUnitOfWork.cs#L17)

### ` Passero.Framework.NT.Dapper.SqlDialect `

` public sealed class SqlDialect(DatabaseProvider provider) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/SqlDialect.cs#L3)

- ` public string Quote(string identifier); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/SqlDialect.cs#L5)
- ` public string Parameter(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/SqlDialect.cs#L15)
- ` public string Paging { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Dapper/SqlDialect.cs#L16)

## Passero.Framework.NT.DependencyInjection

### ` Passero.Framework.NT.DependencyInjection.ServiceCollectionExtensions `

` public static class ServiceCollectionExtensions `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.DependencyInjection/ServiceCollectionExtensions.cs#L7)

Optional Microsoft DI composition root. The Core is independent of the container. Register an explicit child scope per user/session/edit window, not a global current session.

- ` public static IServiceCollection AddPasseroSession(this IServiceCollection services, Func<IServiceProvider, PasseroSessionContext> contextFactory, Func<IServiceProvider, IRepositoryFactory> repositoryFactory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.DependencyInjection/ServiceCollectionExtensions.cs#L12). Context, factory and session are scoped. The factory delegate is invoked once per scope, can resolve the context and scoped persistence interceptor, and must return a fresh factory (or a truly stateless non-disposable one). The session borrows the DI-owned factory.
- ` public static IServiceCollection AddPasseroViewModel<T>(this IServiceCollection services) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.DependencyInjection/ServiceCollectionExtensions.cs#L33). Optional typed registration for constructor injection; every resolution creates a fresh edit buffer. No runtime generic activation or assembly scanning. Use an async DI scope for disposal.
- ` public static IServiceCollection AddPasseroViewModel<T, TViewModel>(this IServiceCollection services, Func<IServiceProvider, IPasseroRepository<T>, TViewModel> create) where T : class, new() where TViewModel : ViewModel<T>; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.DependencyInjection/ServiceCollectionExtensions.cs#L42). Register a specialized editor with a session-owned repository and explicit constructor factory.

## Passero.Framework.NT.EntityFramework

### ` Passero.Framework.NT.EntityFramework.EfRepository<T> `

` public sealed class EfRepository<T>(Func<DbContext> contextFactory, ISqlQueryRepository<T>? sqlRepository) : ICollectionChangeRepository<T>, IExecutionResultRepository<T>, ISqlQueryRepository<T>, IRepositoryMemberAuthorization where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L78)

Fresh context per operation, with detached results and atomic batches.

- ` public EfRepository(Func<DbContext> contextFactory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L80)
- ` public IPersistenceInterceptor? PersistenceInterceptor { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L81)
- ` public DataAuthorization? Authorization { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L82)
- ` public bool CanAccess(DataOperation operation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L83)
- ` public bool CanWriteMember(DataOperation operation, string member); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L84)
- ` public async Task<IReadOnlyList<T>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L86)
- ` public Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L189)
- ` public async Task ApplyAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L197)
- ` public Task<IReadOnlyList<T>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L200)
- ` public Task<IReadOnlyList<T>> ApplyAndReturnAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L210)
- ` public Task<ExecutionResult<IReadOnlyList<T>>> ApplyAndReturnWithResultAsync(IReadOnlyList<Change<T>> changes, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L213)

### ` Passero.Framework.NT.EntityFramework.EfRepositoryFactory `

` public sealed class EfRepositoryFactory(DatabaseOptions options) : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAuthorizationBoundFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L13)

- ` public PasseroSessionContext? AuthorizationIdentity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L15)
- ` public IPasseroRepository<T> Create<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L16)
- ` public UnitOfWork CreateUnitOfWork(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L18)
- ` public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L19)
- ` public static DbContextOptions<PasseroDbContext<T>> CreateOptions<T>(DatabaseOptions options) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L20)

### ` Passero.Framework.NT.EntityFramework.EfSqlQueryRepository<T> `

` public sealed class EfSqlQueryRepository<T>(DatabaseOptions options) : ISqlQueryRepository<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfSqlQueryRepository.cs#L19)

- ` public async Task<IReadOnlyList<T>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfSqlQueryRepository.cs#L21)

### ` Passero.Framework.NT.EntityFramework.EfUnitOfWork `

` public sealed class EfUnitOfWork : UnitOfWork `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfUnitOfWork.cs#L7)

Fresh typed contexts enlisted in one EF-owned relational transaction.

- ` public EfUnitOfWork(DatabaseOptions options); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfUnitOfWork.cs#L10)
- ` protected override async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfUnitOfWork.cs#L18)

### ` Passero.Framework.NT.EntityFramework.PasseroDbContext<T> `

` public sealed class PasseroDbContext<T>(DbContextOptions<PasseroDbContext<T>> options) : DbContext(options) where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L41)

- ` protected override void OnModelCreating(ModelBuilder modelBuilder); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.EntityFramework/EfRepository.cs#L43)

## Passero.Framework.NT.Hybrid

### ` Passero.Framework.NT.Hybrid.HybridRepositoryFactory `

` public sealed class HybridRepositoryFactory : IUnitOfWorkFactory, ISqlQueryRepositoryFactory, IAuthorizationBoundFactory `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L12)

One trusted set of database options and an immutable model-to-engine routing table. Standalone operations keep their native provider behavior. The factory can be used by a single PasseroSession or optional DI scope. Neither individual repository performs a hybrid commit.

- ` public HybridRepositoryFactory(DatabaseOptions options, IReadOnlyDictionary<Type, OrmEngine> routes, OrmEngine defaultEngine = OrmEngine.Dapper); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L20)
- ` public PasseroSessionContext? AuthorizationIdentity { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L37)
- ` public OrmEngine GetEngine<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L38)
- ` public IPasseroRepository<T> Create<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L41)
- ` public ISqlQueryRepository<T> CreateSqlQuery<T>() where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L44)
- ` public UnitOfWork CreateUnitOfWork(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Hybrid/HybridRepositoryFactory.cs#L47)

## Passero.Framework.NT.Reports

### ` Passero.Framework.NT.Reports.FastReportRenderer `

` public sealed class FastReportRenderer : IQbeReportRenderer `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/FastReportRenderer.cs#L11)

FRX rendering with injected data, adapted from the Dev report-schema injection path. This optional engine module uses reflection for template-schema binding and is not certified for AOT/WASM.

- ` public IReadOnlyList<QbeReportFormat> Formats { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/FastReportRenderer.cs#L25)
- ` public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/FastReportRenderer.cs#L27)

## Passero.Framework.NT.Reports.WinFormsNT

### ` Passero.Framework.NT.Reports.WinFormsNT.SsrsReportPresenter `

` public sealed class SsrsReportPresenter : IQbeNativeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports.WinFormsNT/SsrsReportPresenter.cs#L9)

Native WinForms-NT RDL viewer with print/navigation toolbar and desktop file export. The viewer is created per preview and owns its LocalReport; no second repository read.

- ` public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports.WinFormsNT/SsrsReportPresenter.cs#L11)
- ` public static ReportViewer CreateViewer(QbeReportRequest request, CancellationToken cancellationToken = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports.WinFormsNT/SsrsReportPresenter.cs#L31). Prepares a native control for a host form; caller owns it and starts RefreshReport after attachment.
- ` public Task PresentNativeAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports.WinFormsNT/SsrsReportPresenter.cs#L43)

### ` Passero.Framework.NT.Reports.WinFormsNT.SsrsReportRenderer `

` public sealed class SsrsReportRenderer : IQbeReportRenderer `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/SsrsReportRenderer.cs#L16)

Local RDL/RDLC rendering. Templates must be trusted application assets. Rendering is synchronous inside the engine; cancellation is checked at its boundaries.

- ` public IReadOnlyList<QbeReportFormat> Formats { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/SsrsReportRenderer.cs#L31)
- ` public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/SsrsReportRenderer.cs#L33)

## Passero.Framework.NT.Reports.Wisej

### ` Passero.Framework.NT.Reports.SsrsReportRenderer `

` public sealed class SsrsReportRenderer : IQbeReportRenderer `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/SsrsReportRenderer.cs#L16)

Local RDL/RDLC rendering. Templates must be trusted application assets. Rendering is synchronous inside the engine; cancellation is checked at its boundaries.

- ` public IReadOnlyList<QbeReportFormat> Formats { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/SsrsReportRenderer.cs#L31)
- ` public Task<byte[]> RenderAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Reports/SsrsReportRenderer.cs#L33)

## Passero.Framework.NT.SourceGenerators

### ` Passero.Framework.NT.SourceGenerators.EntityMetadataGenerator `

` public sealed class EntityMetadataGenerator : IIncrementalGenerator `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.SourceGenerators/EntityMetadataGenerator.cs#L12)

- ` public void Initialize(IncrementalGeneratorInitializationContext context); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.SourceGenerators/EntityMetadataGenerator.cs#L23)

## Passero.Framework.NT.WinFormsNT

### ` Passero.Framework.NT.WinFormsNT.BindingAdapter<T> `

` public sealed class BindingAdapter<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L12)

Connects a dedicated BindingSource to the detached ViewModel edit buffer. Use on the ViewModel&#39;s owning UI context; the source and VM remain caller-owned.

- ` public BindingAdapter(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L21)
- ` public void EndEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L31). Flush platform bindings and notify the VM, including plain POCOs.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L77)

### ` Passero.Framework.NT.WinFormsNT.CollectionRowsBinding<T> `

` public sealed class CollectionRowsBinding<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L13)

Bind the grid to the live working rows of an explicitly enabled collection editor. Grid edits are staged; use the navigator/VM for structural changes and commit. Source and VM remain caller-owned.

- ` public long Revision { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L19)
- ` public CollectionRowsBinding(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L21)
- ` public void Refresh(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L33)
- ` public void EndEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L62). Call after the grid has ended and validated its cell edit. Plain POCOs need this explicit notification; it never writes to the database.
- ` public void SelectPosition(int position, long revision); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L72). Select in working-list order after validating/flushing UI input.
- ` public bool TryResolvePosition(object? displayedRow, long revision, out int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L84). Resolve the actual bound record, not a visual grid/repeater index. Reject replaced rows, detached sources and stale revisions, including after a sort/filter.
- ` public Task<NavigatorResult> SelectRowAsync(DataNavigator navigator, DataNavigatorViewModel entry, object? displayedRow, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L100). Dispatch through the active navigator so editor and permission guards remain in force.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L110)

### ` Passero.Framework.NT.WinFormsNT.CommittedRowsBinding<T> `

` public sealed class CommittedRowsBinding<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L12)

Separate grid/list source containing detached committed rows, not edit buffers. Configure the visual grid as read-only and use the ViewModel for editing and selection.

- ` public long Revision { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L18)
- ` public CommittedRowsBinding(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L20)
- ` public void Refresh(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L29). Rebind from committed snapshots, including recovery after a failed UI notification.
- ` public void SelectPosition(int position, long revision); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L79). Select a position in the unsorted ViewModel order. Flush editor bindings first. A stale grid revision is rejected, rather than selecting a different record.
- ` public bool TryResolvePosition(object? displayedRow, long revision, out int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L92). Resolve the actual bound record, not a visual grid/repeater index. Reject replaced rows, detached sources and stale revisions, including after a sort/filter.
- ` public Task<NavigatorResult> SelectRowAsync(DataNavigator navigator, DataNavigatorViewModel entry, object? displayedRow, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L108). Dispatch through the active navigator so editor and permission guards remain in force.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L118)

### ` Passero.Framework.NT.WinFormsNT.ControlsUtilities `

` public static class ControlsUtilities `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L32)

Portable subset of DEV ControlsUtilities; uses caller-owned native controls and typed data.

- ` public static void TreeViewLoad<TKey>(TreeView tree, IEnumerable<TreeItem<TKey>> items, int maxNodes = 10000, int maxDepth = 128) where TKey : notnull; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L36). Replace a tree with a validated snapshot. Reject duplicate keys, missing parents, cycles and excessive depth before changing the control. Node.Tag contains the typed key.
- ` public static TreeNode? GetTreeNodeByName(TreeNodeCollection nodes, string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L81)
- ` public static void LoadChoices<T>(ComboBox comboBox, IEnumerable<ChoiceItem<T>> choices); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L96). Populate an unbound combo with typed choices, retaining no existing selection.
- ` public static bool TryGetSelectedChoice<T>(ComboBox comboBox, out T value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L108)
- ` public static T? GetComboBoxSelectedItemData<T>(ComboBox comboBox) where T : class; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L120)
- ` public static void CenterControlInParent(Control control, ControlCenteringMode mode = ControlCenteringMode.Both); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L127). Center once in the parent client area; leave layout ownership with the caller.

### ` Passero.Framework.NT.WinFormsNT.ControlsUtilities.ControlCenteringMode `

` public enum ControlCenteringMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L123)

- ` None = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)
- ` Horizontal = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)
- ` Vertical = 2 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)
- ` Both = 3 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)

### ` Passero.Framework.NT.WinFormsNT.DataNavigator `

` public sealed class DataNavigator : System.ComponentModel.Component `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L49)

Multi-ViewModel navigator on a single owning UI context. Each registration uses the existing typed command controller and its own editors.

- ` public DataNavigator(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L60)
- ` public IReadOnlyDictionary<string, DataNavigatorViewModel> ViewModels { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L61)
- ` public DataNavigatorViewModel? ActiveDataNavigatorViewModel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L62)
- ` public IViewModel? ActiveViewModel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L63)
- ` public string? ActiveViewModelKey { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L64)
- ` public int Position { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L65)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L66)
- ` public ViewModelState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L67)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L68)
- ` public bool IsDirty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L69)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L70)
- ` public bool RequiresReconciliation { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L71)
- ` public bool HasPendingEditor { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L72)
- ` public NavigatorResult? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L73)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L74)
- ` public event EventHandler? ActiveViewModelChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L75)
- ` public event EventHandler? StateChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L76)
- ` public event EventHandler<NavigatorResult>? ActionFinished; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L77)
- ` public event EventHandler<NavigatorErrorEventArgs>? Error; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L78)
- ` public DataNavigatorViewModel AddViewModel<T>(ViewModel<T> viewModel, BindingSource source, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L80)
- ` public DataNavigatorViewModel AddViewModel<T>(ViewModel<T> viewModel, Action flushEditors, Action discardEditors, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L89)
- ` public DataNavigatorViewModel AddValidatedViewModel<T>(ViewModel<T> viewModel, BindingSource source, ValidationAdapter<T> validation, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L95)
- ` public DataNavigatorViewModel AddValidatedViewModel<T>(ViewModel<T> viewModel, Action flushEditors, Action discardEditors, ValidationAdapter<T> validation, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L106)
- ` public bool ActiveViewModelIs(IViewModel? viewModel); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L152)
- ` public bool SetActiveViewModel(IViewModel viewModel); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L154)
- ` public bool SetActiveViewModel(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L162)
- ` public bool ClearActiveViewModel(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L169)
- ` public bool RemoveViewModel(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L208)
- ` public bool CanExecute(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L250)
- ` public void MarkEditorPending(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L254)
- ` public bool MarkEditorPending(DataNavigatorViewModel displayedViewModel); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L260). Use when an editor event carries its own registration identity.
- ` public void FlushEditors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L268)
- ` public async Task ExecuteAsync(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L277)
- ` public Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L282)
- ` public Task<NavigatorResult> SelectPositionAsync(DataNavigatorViewModel displayedViewModel, int position, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L286). Reject events from another ViewModel even if the row revisions coincide.
- ` public void ConfigureAfterDispatch(Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? callback); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L294). Optional awaited presentation follow-up. Commands and activation stay blocked until it completes. A follow-up failure is reported separately and never changes the persistence outcome.
- ` public void ConfigureAfterDispatch(NavigationAction action, Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? callback); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L302). Register an awaited follow-up for one standard command. No callback runs for cancellation requests. The global follow-up, if any, runs first. Observer failures do not change the command result.
- ` public void Connect(Button button, NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L341)
- ` public bool Disconnect(Button button); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L352)
- ` public IDisposable BindState(NavigationAction action, Action<bool> setEnabled); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L360)
- ` public void RefreshState(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L370)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L403)

### ` Passero.Framework.NT.WinFormsNT.DataNavigator<T> `

` public sealed class DataNavigator<T> : System.ComponentModel.Component, INavigatorController where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L13)

Single-ViewModel command controller for designer buttons or custom UI. Use on the VM&#39;s owning context; the VM, controls and sources remain caller-owned.

- ` public event EventHandler<NavigatorErrorEventArgs>? Error; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L25)
- ` public event EventHandler? StateChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L26)
- ` public event EventHandler<NavigatorResult>? ActionFinished; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L27)
- ` public NavigatorResult? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L28)
- ` public ExecutionResult? LastExecutionResult { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L29)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L30)
- ` public bool HasPendingEditor { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L31)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L32)
- ` public int Position { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L33)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L34)
- ` public ViewModelState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L35)
- ` public bool IsDirty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L36)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L37)
- ` public bool RequiresReconciliation { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L38)
- ` public DataNavigator(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L40)
- ` public DataNavigator(ViewModel<T> vm, Action flushEditors, Action discardEditors); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L50). Use F09 DirectBindingAdapter.ReadControls/WriteControls or custom editor callbacks.
- ` public void AttachValidation(ValidationAdapter<T> validation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L60). Attach one caller-owned F15 adapter for this ViewModel.
- ` public bool CanExecute(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L142)
- ` public void MarkEditorPending(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L149). Host calls this on deferred editor input (not on programmatic model-to-control updates).
- ` public void FlushEditors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L159). Flush control values and notify the VM, useful on editor change or validation. On conversion failure the pending flag remains set so Undo is still available.
- ` public void Connect(Button button, NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L181)
- ` public bool Disconnect(Button button); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L193)
- ` public IDisposable BindState(NavigationAction action, Action<bool> setEnabled); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L206). Bind command availability without requiring a Button (menus, toolbar items, custom controls).
- ` public void RefreshState(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L217)
- ` public async Task ExecuteAsync(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L231). Legacy API: report errors through Error; if no subscriber, propagate the exception.
- ` public Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L238). Non-throwing command result for UI dispatch. Rejected actions do not run a VM transition.
- ` public Task<NavigatorResult> SelectPositionAsync(int position, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L242). Explicit grid selection in the committed ViewModel order (no local sort/filter).
- ` public async Task<ExecutionResult> ExecuteWithExecutionResultAsync(NavigationAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L245)
- ` public async Task<ExecutionResult> SelectPositionWithExecutionResultAsync(int position, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L248)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L368)

### ` Passero.Framework.NT.WinFormsNT.DataNavigatorBar `

` public sealed class DataNavigatorBar : UserControl `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L76)

One runtime toolbar for heterogeneous ViewModels; owns its navigator, not the ViewModels.

- ` public DataNavigator Navigator { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L79)
- ` public Exception? LastHostActionError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L82)
- ` public void ConfigureHostActions(Action? find = null, Action? print = null, Action? close = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L85)
- ` public bool TryInvokeHostAction(NavigatorHostAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L87)
- ` public void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus = true, bool compact = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L90). Ordered, explicit button list. Omitted commands are hidden; null restores default order.
- ` public void RegisterCustomAction(string id, string caption, Action handler); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L93)
- ` public bool TryInvokeCustomAction(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L95)
- ` public Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L98). Wire in the owning form&#39;s KeyDown (opt-in). Only configured F-keys are consumed.
- ` public DataNavigatorBar(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L102)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L125)

### ` Passero.Framework.NT.WinFormsNT.DataNavigatorBar<T> `

` public sealed class DataNavigatorBar<T> : UserControl where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L12)

Ready-to-use runtime toolbar on either presentation platform. For designer-authored/localized layouts use DataNavigator with existing buttons.

- ` public DataNavigator<T> Navigator { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L15)
- ` public Exception? LastHostActionError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L18)
- ` public void ConfigureHostActions(Action? find = null, Action? print = null, Action? close = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L21)
- ` public bool TryInvokeHostAction(NavigatorHostAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L23)
- ` public void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus = true, bool compact = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L26). Ordered, explicit button list. Omitted commands are hidden; null restores default order.
- ` public void RegisterCustomAction(string id, string caption, Action handler); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L29)
- ` public bool TryInvokeCustomAction(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L31)
- ` public Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L34). Wire in the owning form&#39;s KeyDown (opt-in). Only configured F-keys are consumed.
- ` public DataNavigatorBar(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L38)
- ` public DataNavigatorBar(ViewModel<T> vm, Action flushEditors, Action discardEditors); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L39)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L63)

### ` Passero.Framework.NT.WinFormsNT.DataNavigatorViewModel `

` public sealed class DataNavigatorViewModel `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L28)

Immutable registration; the ViewModel and BindingSource remain caller-owned.

- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L40)
- ` public string FriendlyName { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L41)
- ` public IViewModel ViewModel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L42)
- ` public BindingSource? BindingSource { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L43)

### ` Passero.Framework.NT.WinFormsNT.DbLookUpTextBox `

` public class DbLookUpTextBox : UserControl `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L21)

Designable value/display lookup editor. Attach a typed repository at runtime. The editor owns requests, not repositories or ViewModels.

- ` public DbLookUpTextBox(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L37)
- ` public string ValueMember { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L54)
- ` public string DisplayMember { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L56)
- ` public LookUpMode Mode { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L58)
- ` public bool ShowSearchTool { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L61)
- ` public bool ShowClearTool { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L63)
- ` public bool LookUpOnEdit { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L65)
- ` public bool ReadOnly { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L67)
- ` public bool ValidLookUp { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L74)
- ` public object? Model { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L76)
- ` public ExecutionResult? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L78)
- ` public string DisplayText { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L80)
- ` public string SearchText { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L82)
- ` public bool HasPendingInput { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L84)
- ` public object? Value { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L86)
- ` public event EventHandler? ValueChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L102)
- ` public event EventHandler<LookupCompletedEventArgs>? LookUpCompleted; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L103)
- ` public TValue ReadValue<TValue>(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L106). Use with RadBinding.BindValue; unaccepted input must not flush as a previous key.
- ` public void Attach<T>(IPasseroRepository<T> repository, Func<T, IReadOnlyList<Filter>>? selectedKey = null, Func<CancellationToken, Task<T?>>? search = null, Func<Func<T?, ExecutionResult>>? captureTarget = null, Func<bool>? canEdit = null, Func<IReadOnlyList<Filter>>? additionalKey = null, QuerySpec? scope = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L113)
- ` public void Attach<T>(Func<IPasseroRepository<T>> source, Func<T, IReadOnlyList<Filter>>? selectedKey = null, Func<CancellationToken, Task<T?>>? search = null, Func<Func<T?, ExecutionResult>>? captureTarget = null, Func<bool>? canEdit = null, Func<IReadOnlyList<Filter>>? additionalKey = null, QuerySpec? scope = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L121)
- ` public Task<ExecutionResult> LookUpAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L161)
- ` public Task<ExecutionResult> SearchAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L162)
- ` public Task<ExecutionResult> RefreshValueAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L164). Resolve an externally bound key to a display value; never edit the target.
- ` public ExecutionResult ClearLookup(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L205)
- ` public void Detach(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L261)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L267)

### ` Passero.Framework.NT.WinFormsNT.DbLookUpTextBoxN `

` public sealed class DbLookUpTextBoxN : DbLookUpTextBox `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L275)

Enhanced DEV control name; shares the same typed lookup engine.


### ` Passero.Framework.NT.WinFormsNT.DirectBindingAdapter<T> `

` public sealed class DirectBindingAdapter<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L10)

Explicit, typed control bindings for forms that do not use a BindingSource. No reflection or control discovery. All calls belong to the owning UI context.

- ` public DirectBindingAdapter(ViewModel<T> vm); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L18)
- ` public void Bind<TValue>(Func<T, TValue> getModel, Action<TValue> setControl, Func<TValue>? getControl = null, Action<T, TValue>? setModel = null, TValue emptyValue = default!); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L26)
- ` public void BindValidated<TValue>(ValidationAdapter<T> validation, string member, Func<T, TValue> getModel, Action<TValue> setControl, Func<TValue> getControl, Action<T, TValue> setModel, TValue emptyValue = default!, string errorMessage = "Invalid value."); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L42). Bind a writable typed slot with F15 conversion presentation. The same staged read semantics apply: no assignments occur if any read fails.
- ` public void WriteControls(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L56). Copy the current buffer to controls, clearing them to their configured empty values.
- ` public void ReadControls(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L71). Read all editable controls before assigning any values, then notify the ViewModel.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L94)

### ` Passero.Framework.NT.WinFormsNT.GDGTextBox `

` public class GDGTextBox : TextBox `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L12)

DEV security-aware textbox metadata, using the existing NT restrictive RAD binding. Legacy flags and lists are descriptive metadata only; they never grant or revoke access.

- ` public string BusinessObjectName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L20)
- ` public string BusinessSystemName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L23)
- ` public bool EnableVisibilityCheck { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L26)
- ` public bool EnableEditabilityCheck { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L28)
- ` public List<string> VisibilityAllowedUsers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L31)
- ` public List<string> EditabilityAllowedUsers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L33)
- ` public void BindSecurityPolicy<T>(RadBinding<T> binding, string propertyName) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L38). Register with one active caller-owned direct RAD editor configured with a presentation policy. The repository, pending-edit guards and binding lifecycle remain authoritative.
- ` public void ApplySecurityRules(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L48)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L53)

### ` Passero.Framework.NT.WinFormsNT.GridEditorNavigation `

` public static class GridEditorNavigation `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GridEditorNavigation.cs#L10)

Find editable cells without changing selection, ending edits or writing data.

- ` public static DataGridViewCell? FindNextEditableCell(DataGridView grid, int row, int column, bool backwards = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GridEditorNavigation.cs#L14). Traverse visible columns in display order, skipping hidden/read-only cells and new-row placeholders. Use (-1, -1) to start at the first (or last when backwards) cell. No wrap at the end.

### ` Passero.Framework.NT.WinFormsNT.IQbeNativeReportPresenter `

` public interface IQbeNativeReportPresenter : IQbeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L17)

Presenter using a native report viewer directly, with no intermediate rendered document.

- ` Task PresentNativeAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L19)

### ` Passero.Framework.NT.WinFormsNT.IQbeReportPresenter `

` public interface IQbeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L11)

Host-specific PDF viewing, printing and file delivery. The report form is identical on both platforms.

- ` Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L13)

### ` Passero.Framework.NT.WinFormsNT.LookUpMode `

` public enum LookUpMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L11)

- ` Standard ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L11)
- ` Enhanced ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L11)

### ` Passero.Framework.NT.WinFormsNT.LookupCompletedEventArgs `

` public sealed class LookupCompletedEventArgs(ExecutionResult result, LookupOutcome? outcome) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L13)

- ` public ExecutionResult Result { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L15)
- ` public LookupOutcome? Outcome { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L16)

### ` Passero.Framework.NT.WinFormsNT.ModelComponent `

` public sealed class ModelComponent : System.ComponentModel.Component `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L12)

Toolbox component for a caller-owned designer BindingSource and runtime Model editor. Construction never connects to a repository or loads data.

- ` public ModelComponent(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L19)
- ` public ModelComponent(IContainer container); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L20)
- ` public string Name { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L26)
- ` public BindingSource? DataSource { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L29)
- ` public RadBinding<T> Attach<T>(ViewModel<T> viewModel, ValidationAdapter<T> validation) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L41)
- ` public RadBinding<T> Attach<T>(ViewModel<T> viewModel, ValidationAdapter<T> validation, IFieldPresentationPolicy? presentationPolicy) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L44)
- ` public void Detach(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L54)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L60)

### ` Passero.Framework.NT.WinFormsNT.NavigationAction `

` public enum NavigationAction `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)

- ` First ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Previous ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Next ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Last ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` New ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Save ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Undo ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Refresh ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Edit ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` CancelOperation ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Reconcile ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` SelectPosition ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)

### ` Passero.Framework.NT.WinFormsNT.NavigatorButtonOptions `

` public sealed record NavigatorButtonOptions(string Id, string? Caption = null, Keys Shortcut = Keys.None) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L142)

Use NavigationAction/NavigatorHostAction names or an explicitly registered custom id. F1–F12 shortcuts (optionally with modifiers) are unique. Caption null retains the default caption.


### ` Passero.Framework.NT.WinFormsNT.NavigatorDisposition `

` public enum NavigatorDisposition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)

- ` Unavailable ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` Executed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` CancellationRequested ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` EditorDiscarded ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` Failed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)

### ` Passero.Framework.NT.WinFormsNT.NavigatorErrorEventArgs `

` public sealed class NavigatorErrorEventArgs(Exception exception) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L418)

- ` public Exception Exception { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L420)

### ` Passero.Framework.NT.WinFormsNT.NavigatorHostAction `

` public enum NavigatorHostAction `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)

Optional presentation actions; the application owns query/report/close lifecycle.

- ` Find ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)
- ` Print ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)
- ` Close ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)

### ` Passero.Framework.NT.WinFormsNT.NavigatorResult `

` public sealed record NavigatorResult(NavigationAction Action, NavigatorDisposition Disposition, OperationOutcome Outcome, Exception? Error = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L404)

- ` public ExecutionResult? UnifiedResult { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L407)
- ` public ExecutionResult ExecutionResult { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L408)

### ` Passero.Framework.NT.WinFormsNT.QBEForm<T> `

` public class QBEForm<T> : Form where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L12)

Shared runtime QBE editor and read-only result preview for both UI platforms.

- ` public DataGridView QueryGrid { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L20)
- ` public QbeQueryBuilder<T> QueryBuilder { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L43)
- ` public bool UseQueryBuilder { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L45)
- ` protected FlowLayoutPanel Actions { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L59)
- ` protected Label StatusLabel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L60)
- ` public bool UseContainsOperator { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L63)
- ` public bool ShowFilterPresetButtons { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L66)
- ` public event EventHandler<QbeGridPresetEventArgs>? QueryGridSaving; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L68)
- ` public event EventHandler<QbeGridPresetEventArgs>? QueryGridLoading; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L69)
- ` public CultureInfo FilterCulture { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L71)
- ` public Func<DateOnly>? WorkDateProvider { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L75)
- ` public DataGridView ResultGrid { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L81)
- ` public IReadOnlyList<T> Results { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L86)
- ` public QuerySpec? LastPreviewQuery { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L87)
- ` public OperationOutcome LastApplyOutcome { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L88)
- ` public Exception? LastError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L89)
- ` public IReadOnlyList<T>? AcceptedSelection { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L92). The explicitly accepted rows, or null until selection succeeds. Closing cancels.
- ` public QBEForm(QbeSession<T> session); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L96)
- ` public QBEForm(QbeSession<T> session, QbeSelectionMode selectionMode); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L98)
- ` public ExecutionResult<QbeResult<T>>? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L100)
- ` public QbeResult<T>? AcceptedResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L104)
- ` public QBEForm(QbeSession<T> session, QbeResultMode mode, QbeResultTarget<T>? target = null, Func<QbeResult<T>, CancellationToken, Task>? callback = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L108)
- ` public void SetFilter(string property, FilterOperator op, string value = "", string upper = ""); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L241). Set or clear an individual editor by registered property name.
- ` public void SetCondition(string property, string condition); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L252). Set the same text that a user enters in the Value/Condition cell.
- ` protected void RequestSaveFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L282)
- ` protected void RequestLoadFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L288)
- ` public virtual void ClearFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L299)
- ` protected virtual IReadOnlyList<Sort>? GetSorts(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L311)
- ` protected void ConfigureReportTabs(Control sortControls, Control exportControls); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L315). Report mode keeps typed criteria and builder, with separate report sort and document export.
- ` protected void HideSingleSort(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L327)
- ` public int PageLimit { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L334)
- ` public string SaveGridRules(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L342)
- ` public void LoadGridRules(string json); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L350)
- ` public QuerySpec BuildQuery(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L366)
- ` public async Task SearchAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L377)
- ` public IReadOnlyList<T> AcceptSelection(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L403). Accept the displayed selection without applying a query or touching a target editor.
- ` public async Task<OperationOutcome> ApplyAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L416)
- ` public async Task<ExecutionResult<QbeResult<T>>> CompleteResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L433)
- ` protected void SetRunning(bool running); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L484)
- ` protected virtual void OnRunningChanged(bool running); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L500)
- ` protected virtual void CancelActiveOperation(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L501)
- ` protected bool IsFormDisposed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L502)
- ` protected void EnsureIdle(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L504)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L510)
- ` protected virtual void EnsureResultExportAllowed(QbeExportFormat format); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L521). Export only the authorized query preview, not a second query.
- ` public byte[] ExportResults(QbeExportFormat format); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L523)

### ` Passero.Framework.NT.WinFormsNT.QBEReport<T> `

` public sealed class QBEReport<T> : QBEForm<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L29)

Report-specific extension of the F11 editors; never applies data to a ViewModel.

- ` public QbeReportFormat PreviewFormat { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L53)
- ` public QbeReportOutput? LastOutput { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L66)
- ` public QbeReportRequest? LastNativePreview { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L67)
- ` public Exception? LastRenderError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L68)
- ` public QBEReport(QbeReport<T> report, IQbeReportPresenter presenter); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L70)
- ` public void RefreshOutputOptions(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L118). Refresh UI availability after a host policy change. Dispatch does not trust this snapshot.
- ` public IReadOnlyList<Sort> Sorts { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L167)
- ` public void SetSorts(IEnumerable<Sort> sorts); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L169)
- ` protected override IReadOnlyList<Sort>? GetSorts(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L195)
- ` public override void ClearFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L197)
- ` public async Task<QbeReportOutput> RenderAsync(QbeReportFormat format, bool export = false, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L203)
- ` public async Task PreviewAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L244)
- ` protected override void EnsureResultExportAllowed(QbeExportFormat format); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L298)
- ` protected override void OnRunningChanged(bool running); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L303)
- ` protected override void CancelActiveOperation(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L308)

### ` Passero.Framework.NT.WinFormsNT.QBEReportManager `

` public sealed class QBEReportManager : Form `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L312)

Heterogeneous catalog. Each registration owns its own report/session factory and UI presenter.

- ` public string? DefaultReport { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L320)
- ` public IReadOnlyList<string> AvailableReports { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L322)
- ` public QBEReportManager(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L325)
- ` public void Register<T>(string name, Func<QBEReport<T>> factory) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L341)
- ` public void Register<T>(string name, Func<QBEReport<T>> factory, Func<bool> canOpen) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L345). Register with a live catalog permission. Factories run only on authorized Open.
- ` public void RefreshReports(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L362)
- ` public void OpenSelected(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L374)
- ` public void OpenDefault(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L379)
- ` public void Open(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L381)

### ` Passero.Framework.NT.WinFormsNT.QbeExportFormat `

` public enum QbeExportFormat `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)

- ` JSON ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)
- ` XML ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)
- ` CSV ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)
- ` Excel ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)

### ` Passero.Framework.NT.WinFormsNT.QbeGridPresetEventArgs `

` public sealed class QbeGridPresetEventArgs(string? json = null) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L22)

- ` public string? Json { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L24)
- ` public bool Cancel { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L25)

### ` Passero.Framework.NT.WinFormsNT.QbeQueryBuilder<T> `

` public sealed class QbeQueryBuilder<T> : UserControl where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L14)

Shared port of the PasseroFramework.Dev QueryBuilderControl. All Core operators are available on both platforms. WinForms-NT additionally offers its native subset editor.

- ` public event EventHandler? RulesChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L29)
- ` public event EventHandler<QbeQueryRequestEventArgs>? SaveQueryRequest; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L30)
- ` public event EventHandler<QbeQueryRequestEventArgs>? LoadQueryRequest; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L31)
- ` public bool UseNativeEditor { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L35)
- ` public System.Windows.Forms.QueryBuilder NativeBuilder { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L36)
- ` public Func<DateOnly>? WorkDateProvider { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L39)
- ` public QbeQueryBuilder(IEnumerable<QbeField<T>> fields); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L46)
- ` public void SetOperatorCaptions(Func<FilterOperator, CultureInfo, string?>? resolver, CultureInfo? culture = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L85). DEV-style operator caption customization scoped to this editor/session. The native WinForms-NT subset editor keeps its own labels. Rule identities and values are unchanged.
- ` public QbeGroupInput GetTree(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L108)
- ` public string GetRulesJson(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L116)
- ` public void LoadRulesJson(string json); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L123)
- ` public void LoadTree(QbeGroupInput rules); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L126). Validate before replacing the old tree. Presets cannot bypass registered fields.
- ` public void Clear(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L137)
- ` public void SetNativeEditor(bool enabled); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L302). Switch only when the complete current tree is representable; no silent truncation.

### ` Passero.Framework.NT.WinFormsNT.QbeQueryRequestEventArgs `

` public sealed class QbeQueryRequestEventArgs : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L634)

- ` public bool Handled { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L636)

### ` Passero.Framework.NT.WinFormsNT.RadBinding<T> `

` public sealed class RadBinding<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L13)

Metadata-driven editor bindings. Register existing controls without reflection or platform-specific model access. Edits are staged only on explicit Flush.

- ` public event EventHandler? EditorPending; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L24)
- ` public bool HasPendingEditor { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L25)
- ` public RadBinding(ViewModel<T> vm, ValidationAdapter<T> validation, BindingSource? source = null, CultureInfo? culture = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L29)
- ` public RadBinding(ViewModel<T> vm, ValidationAdapter<T> validation, BindingSource? source, CultureInfo? culture, IFieldPresentationPolicy? presentationPolicy); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L35). Restrictive UI policy is supported only for direct editors, never a native BindingSource that could independently republish a hidden value.
- ` public void BindText(TextBox control, string member, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L54). Text editors support strings, nullable primitive values, dates and enums. A blank non-string nullable member is null; blank required input is a conversion error.
- ` public void BindCheck(CheckBox control, string member, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L80)
- ` public void BindValue<TValue>(Control control, string member, Func<TValue> read, Action<TValue> write, Action<EventHandler> subscribe, Action<EventHandler> unsubscribe, Action<bool> setWritable, TValue emptyValue = default!, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L101). Bind any typed editor (for example ComboBox.SelectedValue) using explicit value and event adapters. Null is valid only for nullable members.
- ` public int BindControls(Control root); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L122). Opt-in discovery: a TextBox or CheckBox with Tag &quot;passero:Member&quot; is bound; unrelated controls and tags are left alone.
- ` public int BindDesignerControls(Control root); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L147). Adopt existing designer Text/Checked bindings to this component&#39;s dedicated BindingSource. Native display is retained; immediate write-back is disabled while attached so all conversion and validation follows the staged editor path. Other controls and data sources remain untouched.
- ` public void RefreshState(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L246)
- ` public void WriteControls(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L255). Discard unflushed values and present the current VM buffer.
- ` public void Flush(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L274). Convert every changed editor first; publish one detached candidate only if all conversions succeed and target identity and field permissions still match.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L345)

### ` Passero.Framework.NT.WinFormsNT.ResponsiveFieldPanel `

` public sealed class ResponsiveFieldPanel : FlowLayoutPanel `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L12)

Native wrapping container for field groups. Widths are recalculated in platform logical units, not multiplied by physical DPI on each resize. Child heights remain designer-owned.

- ` public ResponsiveFieldPanel(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L18)
- ` public int MinimumItemWidth { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L28)
- ` public int Spacing { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L35)
- ` public int MaximumColumns { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L42)
- ` public ResponsiveLayoutPlan CurrentPlan { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L49)
- ` public void Reflow(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L54). Reflow after a host replaces field groups; native layout owns wrapping and scrolling. The panel owns child horizontal margins and widths; use a container per field group.

### ` Passero.Framework.NT.WinFormsNT.TextBoxFramed `

` public class TextBoxFramed : TextBox `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L9)

DEV-compatible single-line text editor with character and group separators.

- ` public TextBoxFramed(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L24)
- ` public int VerticalLineHeight { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L37)
- ` public Color PenColor { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L52)
- ` public float PenSize { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L66)
- ` public DashStyle PenStyle { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L81)
- ` public int VerticalLineStep { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L96)
- ` public override int MaxLength { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L111)
- ` public bool AutoFitWidth { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L124)
- ` public void RefreshFrameLayout(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L139). Recalculate character metrics and layout after font or tool configuration changes.
- ` protected override void OnPaint(PaintEventArgs e); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L180)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/TextBoxFramed.cs#L203)

### ` Passero.Framework.NT.WinFormsNT.TreeItem<TKey> `

` public sealed record TreeItem<TKey> where TKey : notnull `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L12)

Typed tree row. Parent identity is explicit; default(TKey) is a valid key.

- ` public TKey Key { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L14)
- ` public string Text { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L15)
- ` public bool HasParent { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L16)
- ` public TKey ParentKey { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L17)
- ` public static TreeItem<TKey> Root(TKey key, string text); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L27)
- ` public static TreeItem<TKey> Child(TKey key, TKey parentKey, string text); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L28)

### ` Passero.Framework.NT.WinFormsNT.ValidationAdapter<T> `

` public sealed class ValidationAdapter<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L12)

Presentation bridge for current-buffer validation and unassigned editor conversion errors. The host supplies error display callbacks (for example an ErrorProvider or label). All operations belong to the VM&#39;s owning UI context. No validation rules are duplicated.

- ` public event EventHandler? Changed; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L19)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L20)
- ` public bool HasConversionErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L21)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L22)
- ` public ValidationAdapter(ViewModel<T> vm); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L24)
- ` public IReadOnlyList<string> GetMemberErrors(string member); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L39)
- ` public IReadOnlyList<string> GetModelErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L46)
- ` public IReadOnlyList<string> GetAllErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L47)
- ` public void BindMember(string member, Action<string> display); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L51). Register one display slot per control; multiple controls may share a CLR member.
- ` public void BindModel(Action<string> display); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L57)
- ` public void BindSummary(Action<string> display); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L58)
- ` public void SetConversionError(string member, string? message); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L70). Report an editor error without modifying the model. Pass null to clear that member. Use a safe, localized message, not raw input or an exception dump.
- ` public TValue ReadConverted<TValue>(string member, Func<TValue> read, string message = "Invalid value."); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L89). Use inside F09 typed read delegates: failed conversions are not assigned; successful retries clear only the corresponding conversion error.
- ` public void EnsureNoConversionErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L106)
- ` public void ClearConversionErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L112)
- ` public void Refresh(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L134)
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L170)

### ` Passero.Framework.NT.WinFormsNT.WinFormsNtEditSession `

` public sealed class WinFormsNtEditSession : IAsyncDisposable #endif `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L17)

One edit-window scope. All operations run on the owning presentation context. The caller supplies the authenticated server principal, policy, and an authorization-bound factory. No static or ambient user state.

- ` public PasseroSession Session { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L24)
- ` public bool IsClosing { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L25)
- ` public bool IsRunning { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L26)
- ` public static PlatformEditSession OpenAuthenticated(ClaimsPrincipal principal, IDataAuthorizationPolicy policy, Func<DataAuthorization, IRepositoryFactory> createFactory, string subjectClaimType = ClaimTypes.NameIdentifier, string? tenantClaimType = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L33)
- ` public static PlatformEditSession OpenAuthorized(DataAuthorization authorization, Func<DataAuthorization, IRepositoryFactory> createFactory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L52). Open a window using an existing trusted host authorization (including revocable scopes). The caller retains ownership of the authorization lifetime and factory.
- ` public T Own<T>(T adapter) where T : class, IDisposable; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L75). Transfer ownership of an adapter (not its borrowed controls or ViewModel). Register dependencies first so the navigator detaches before validation and sources.
- ` public async Task RunAsync(Func<CancellationToken, Task> action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L86). Serialize window actions and link report/query work to the edit-window lifetime. Await the returned task; do not close or reenter the scope inside an action.
- ` public ValueTask DisposeAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L99). Cancel/await tracked work, detach UI adapters in reverse order, then asynchronously close the Core edit scope. Never implicitly save.

### ` Passero.Framework.NT.WinFormsNT.WinFormsNtReportPresenter `

` public sealed class WinFormsNtReportPresenter : IQbeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/WinFormsNtReportPresenter.cs#L8)

HTML preview for non-RDL reports and desktop file export. SSRS RDL preview belongs to the native ReportViewerCore-NT presenter.

- ` public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.WinFormsNT/WinFormsNtReportPresenter.cs#L10)

## Passero.Framework.NT.Wisej

### ` Passero.Framework.NT.Wisej.BindingAdapter<T> `

` public sealed class BindingAdapter<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L12)

Connects a dedicated BindingSource to the detached ViewModel edit buffer. Use on the ViewModel&#39;s owning UI context; the source and VM remain caller-owned.

- ` public BindingAdapter(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L21)
- ` public void EndEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L31). Flush platform bindings and notify the VM, including plain POCOs.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/BindingAdapter.cs#L77)

### ` Passero.Framework.NT.Wisej.CollectionRowsBinding<T> `

` public sealed class CollectionRowsBinding<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L13)

Bind the grid to the live working rows of an explicitly enabled collection editor. Grid edits are staged; use the navigator/VM for structural changes and commit. Source and VM remain caller-owned.

- ` public long Revision { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L19)
- ` public CollectionRowsBinding(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L21)
- ` public void Refresh(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L33)
- ` public void EndEdit(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L62). Call after the grid has ended and validated its cell edit. Plain POCOs need this explicit notification; it never writes to the database.
- ` public void SelectPosition(int position, long revision); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L72). Select in working-list order after validating/flushing UI input.
- ` public bool TryResolvePosition(object? displayedRow, long revision, out int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L84). Resolve the actual bound record, not a visual grid/repeater index. Reject replaced rows, detached sources and stale revisions, including after a sort/filter.
- ` public Task<NavigatorResult> SelectRowAsync(DataNavigator navigator, DataNavigatorViewModel entry, object? displayedRow, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L100). Dispatch through the active navigator so editor and permission guards remain in force.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CollectionRowsBinding.cs#L110)

### ` Passero.Framework.NT.Wisej.CommittedRowsBinding<T> `

` public sealed class CommittedRowsBinding<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L12)

Separate grid/list source containing detached committed rows, not edit buffers. Configure the visual grid as read-only and use the ViewModel for editing and selection.

- ` public long Revision { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L18)
- ` public CommittedRowsBinding(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L20)
- ` public void Refresh(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L29). Rebind from committed snapshots, including recovery after a failed UI notification.
- ` public void SelectPosition(int position, long revision); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L79). Select a position in the unsorted ViewModel order. Flush editor bindings first. A stale grid revision is rejected, rather than selecting a different record.
- ` public bool TryResolvePosition(object? displayedRow, long revision, out int position); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L92). Resolve the actual bound record, not a visual grid/repeater index. Reject replaced rows, detached sources and stale revisions, including after a sort/filter.
- ` public Task<NavigatorResult> SelectRowAsync(DataNavigator navigator, DataNavigatorViewModel entry, object? displayedRow, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L108). Dispatch through the active navigator so editor and permission guards remain in force.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/CommittedRowsBinding.cs#L118)

### ` Passero.Framework.NT.Wisej.ControlsUtilities `

` public static class ControlsUtilities `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L32)

Portable subset of DEV ControlsUtilities; uses caller-owned native controls and typed data.

- ` public static void TreeViewLoad<TKey>(TreeView tree, IEnumerable<TreeItem<TKey>> items, int maxNodes = 10000, int maxDepth = 128) where TKey : notnull; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L36). Replace a tree with a validated snapshot. Reject duplicate keys, missing parents, cycles and excessive depth before changing the control. Node.Tag contains the typed key.
- ` public static TreeNode? GetTreeNodeByName(TreeNodeCollection nodes, string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L81)
- ` public static void LoadChoices<T>(ComboBox comboBox, IEnumerable<ChoiceItem<T>> choices); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L96). Populate an unbound combo with typed choices, retaining no existing selection.
- ` public static bool TryGetSelectedChoice<T>(ComboBox comboBox, out T value); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L108)
- ` public static T? GetComboBoxSelectedItemData<T>(ComboBox comboBox) where T : class; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L120)
- ` public static void CenterControlInParent(Control control, ControlCenteringMode mode = ControlCenteringMode.Both); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L127). Center once in the parent client area; leave layout ownership with the caller.

### ` Passero.Framework.NT.Wisej.ControlsUtilities.ControlCenteringMode `

` public enum ControlCenteringMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L123)

- ` None = 0 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)
- ` Horizontal = 1 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)
- ` Vertical = 2 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)
- ` Both = 3 ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L124)

### ` Passero.Framework.NT.Wisej.DataNavigator `

` public sealed class DataNavigator : System.ComponentModel.Component `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L49)

Multi-ViewModel navigator on a single owning UI context. Each registration uses the existing typed command controller and its own editors.

- ` public DataNavigator(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L60)
- ` public IReadOnlyDictionary<string, DataNavigatorViewModel> ViewModels { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L61)
- ` public DataNavigatorViewModel? ActiveDataNavigatorViewModel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L62)
- ` public IViewModel? ActiveViewModel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L63)
- ` public string? ActiveViewModelKey { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L64)
- ` public int Position { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L65)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L66)
- ` public ViewModelState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L67)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L68)
- ` public bool IsDirty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L69)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L70)
- ` public bool RequiresReconciliation { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L71)
- ` public bool HasPendingEditor { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L72)
- ` public NavigatorResult? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L73)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L74)
- ` public event EventHandler? ActiveViewModelChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L75)
- ` public event EventHandler? StateChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L76)
- ` public event EventHandler<NavigatorResult>? ActionFinished; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L77)
- ` public event EventHandler<NavigatorErrorEventArgs>? Error; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L78)
- ` public DataNavigatorViewModel AddViewModel<T>(ViewModel<T> viewModel, BindingSource source, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L80)
- ` public DataNavigatorViewModel AddViewModel<T>(ViewModel<T> viewModel, Action flushEditors, Action discardEditors, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L89)
- ` public DataNavigatorViewModel AddValidatedViewModel<T>(ViewModel<T> viewModel, BindingSource source, ValidationAdapter<T> validation, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L95)
- ` public DataNavigatorViewModel AddValidatedViewModel<T>(ViewModel<T> viewModel, Action flushEditors, Action discardEditors, ValidationAdapter<T> validation, string friendlyName = "", string? name = null, [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L106)
- ` public bool ActiveViewModelIs(IViewModel? viewModel); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L152)
- ` public bool SetActiveViewModel(IViewModel viewModel); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L154)
- ` public bool SetActiveViewModel(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L162)
- ` public bool ClearActiveViewModel(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L169)
- ` public bool RemoveViewModel(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L208)
- ` public bool CanExecute(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L250)
- ` public void MarkEditorPending(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L254)
- ` public bool MarkEditorPending(DataNavigatorViewModel displayedViewModel); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L260). Use when an editor event carries its own registration identity.
- ` public void FlushEditors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L268)
- ` public async Task ExecuteAsync(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L277)
- ` public Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L282)
- ` public Task<NavigatorResult> SelectPositionAsync(DataNavigatorViewModel displayedViewModel, int position, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L286). Reject events from another ViewModel even if the row revisions coincide.
- ` public void ConfigureAfterDispatch(Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? callback); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L294). Optional awaited presentation follow-up. Commands and activation stay blocked until it completes. A follow-up failure is reported separately and never changes the persistence outcome.
- ` public void ConfigureAfterDispatch(NavigationAction action, Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? callback); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L302). Register an awaited follow-up for one standard command. No callback runs for cancellation requests. The global follow-up, if any, runs first. Observer failures do not change the command result.
- ` public void Connect(Button button, NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L341)
- ` public bool Disconnect(Button button); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L352)
- ` public IDisposable BindState(NavigationAction action, Action<bool> setEnabled); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L360)
- ` public void RefreshState(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L370)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L403)

### ` Passero.Framework.NT.Wisej.DataNavigator<T> `

` public sealed class DataNavigator<T> : System.ComponentModel.Component, INavigatorController where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L13)

Single-ViewModel command controller for designer buttons or custom UI. Use on the VM&#39;s owning context; the VM, controls and sources remain caller-owned.

- ` public event EventHandler<NavigatorErrorEventArgs>? Error; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L25)
- ` public event EventHandler? StateChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L26)
- ` public event EventHandler<NavigatorResult>? ActionFinished; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L27)
- ` public NavigatorResult? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L28)
- ` public ExecutionResult? LastExecutionResult { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L29)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L30)
- ` public bool HasPendingEditor { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L31)
- ` public bool IsBusy { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L32)
- ` public int Position { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L33)
- ` public int Count { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L34)
- ` public ViewModelState State { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L35)
- ` public bool IsDirty { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L36)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L37)
- ` public bool RequiresReconciliation { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L38)
- ` public DataNavigator(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L40)
- ` public DataNavigator(ViewModel<T> vm, Action flushEditors, Action discardEditors); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L50). Use F09 DirectBindingAdapter.ReadControls/WriteControls or custom editor callbacks.
- ` public void AttachValidation(ValidationAdapter<T> validation); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L60). Attach one caller-owned F15 adapter for this ViewModel.
- ` public bool CanExecute(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L142)
- ` public void MarkEditorPending(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L149). Host calls this on deferred editor input (not on programmatic model-to-control updates).
- ` public void FlushEditors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L159). Flush control values and notify the VM, useful on editor change or validation. On conversion failure the pending flag remains set so Undo is still available.
- ` public void Connect(Button button, NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L181)
- ` public bool Disconnect(Button button); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L193)
- ` public IDisposable BindState(NavigationAction action, Action<bool> setEnabled); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L206). Bind command availability without requiring a Button (menus, toolbar items, custom controls).
- ` public void RefreshState(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L217)
- ` public async Task ExecuteAsync(NavigationAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L231). Legacy API: report errors through Error; if no subscriber, propagate the exception.
- ` public Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L238). Non-throwing command result for UI dispatch. Rejected actions do not run a VM transition.
- ` public Task<NavigatorResult> SelectPositionAsync(int position, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L242). Explicit grid selection in the committed ViewModel order (no local sort/filter).
- ` public async Task<ExecutionResult> ExecuteWithExecutionResultAsync(NavigationAction action, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L245)
- ` public async Task<ExecutionResult> SelectPositionWithExecutionResultAsync(int position, long revision, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L248)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L368)

### ` Passero.Framework.NT.Wisej.DataNavigatorBar `

` public sealed class DataNavigatorBar : UserControl `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L76)

One runtime toolbar for heterogeneous ViewModels; owns its navigator, not the ViewModels.

- ` public DataNavigator Navigator { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L79)
- ` public Exception? LastHostActionError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L82)
- ` public void ConfigureHostActions(Action? find = null, Action? print = null, Action? close = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L85)
- ` public bool TryInvokeHostAction(NavigatorHostAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L87)
- ` public void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus = true, bool compact = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L90). Ordered, explicit button list. Omitted commands are hidden; null restores default order.
- ` public void RegisterCustomAction(string id, string caption, Action handler); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L93)
- ` public bool TryInvokeCustomAction(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L95)
- ` public Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L98). Wire in the owning form&#39;s KeyDown (opt-in). Only configured F-keys are consumed.
- ` public DataNavigatorBar(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L102)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L125)

### ` Passero.Framework.NT.Wisej.DataNavigatorBar<T> `

` public sealed class DataNavigatorBar<T> : UserControl where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L12)

Ready-to-use runtime toolbar on either presentation platform. For designer-authored/localized layouts use DataNavigator with existing buttons.

- ` public DataNavigator<T> Navigator { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L15)
- ` public Exception? LastHostActionError { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L18)
- ` public void ConfigureHostActions(Action? find = null, Action? print = null, Action? close = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L21)
- ` public bool TryInvokeHostAction(NavigatorHostAction action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L23)
- ` public void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus = true, bool compact = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L26). Ordered, explicit button list. Omitted commands are hidden; null restores default order.
- ` public void RegisterCustomAction(string id, string caption, Action handler); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L29)
- ` public bool TryInvokeCustomAction(string id); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L31)
- ` public Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L34). Wire in the owning form&#39;s KeyDown (opt-in). Only configured F-keys are consumed.
- ` public DataNavigatorBar(ViewModel<T> vm, BindingSource source); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L38)
- ` public DataNavigatorBar(ViewModel<T> vm, Action flushEditors, Action discardEditors); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L39)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L63)

### ` Passero.Framework.NT.Wisej.DataNavigatorViewModel `

` public sealed class DataNavigatorViewModel `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L28)

Immutable registration; the ViewModel and BindingSource remain caller-owned.

- ` public string Name { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L40)
- ` public string FriendlyName { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L41)
- ` public IViewModel ViewModel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L42)
- ` public BindingSource? BindingSource { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/MultiDataNavigator.cs#L43)

### ` Passero.Framework.NT.Wisej.DbLookUpTextBox `

` public class DbLookUpTextBox : UserControl `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L21)

Designable value/display lookup editor. Attach a typed repository at runtime. The editor owns requests, not repositories or ViewModels.

- ` public DbLookUpTextBox(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L37)
- ` public string ValueMember { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L54)
- ` public string DisplayMember { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L56)
- ` public LookUpMode Mode { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L58)
- ` public bool ShowSearchTool { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L61)
- ` public bool ShowClearTool { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L63)
- ` public bool LookUpOnEdit { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L65)
- ` public bool ReadOnly { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L67)
- ` public bool ValidLookUp { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L74)
- ` public object? Model { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L76)
- ` public ExecutionResult? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L78)
- ` public string DisplayText { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L80)
- ` public string SearchText { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L82)
- ` public bool HasPendingInput { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L84)
- ` public object? Value { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L86)
- ` public event EventHandler? ValueChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L102)
- ` public event EventHandler<LookupCompletedEventArgs>? LookUpCompleted; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L103)
- ` public TValue ReadValue<TValue>(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L106). Use with RadBinding.BindValue; unaccepted input must not flush as a previous key.
- ` public void Attach<T>(IPasseroRepository<T> repository, Func<T, IReadOnlyList<Filter>>? selectedKey = null, Func<CancellationToken, Task<T?>>? search = null, Func<Func<T?, ExecutionResult>>? captureTarget = null, Func<bool>? canEdit = null, Func<IReadOnlyList<Filter>>? additionalKey = null, QuerySpec? scope = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L113)
- ` public void Attach<T>(Func<IPasseroRepository<T>> source, Func<T, IReadOnlyList<Filter>>? selectedKey = null, Func<CancellationToken, Task<T?>>? search = null, Func<Func<T?, ExecutionResult>>? captureTarget = null, Func<bool>? canEdit = null, Func<IReadOnlyList<Filter>>? additionalKey = null, QuerySpec? scope = null) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L121)
- ` public Task<ExecutionResult> LookUpAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L161)
- ` public Task<ExecutionResult> SearchAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L162)
- ` public Task<ExecutionResult> RefreshValueAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L164). Resolve an externally bound key to a display value; never edit the target.
- ` public ExecutionResult ClearLookup(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L205)
- ` public void Detach(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L261)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L267)

### ` Passero.Framework.NT.Wisej.DbLookUpTextBoxN `

` public sealed class DbLookUpTextBoxN : DbLookUpTextBox `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L275)

Enhanced DEV control name; shares the same typed lookup engine.


### ` Passero.Framework.NT.Wisej.DirectBindingAdapter<T> `

` public sealed class DirectBindingAdapter<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L10)

Explicit, typed control bindings for forms that do not use a BindingSource. No reflection or control discovery. All calls belong to the owning UI context.

- ` public DirectBindingAdapter(ViewModel<T> vm); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L18)
- ` public void Bind<TValue>(Func<T, TValue> getModel, Action<TValue> setControl, Func<TValue>? getControl = null, Action<T, TValue>? setModel = null, TValue emptyValue = default!); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L26)
- ` public void BindValidated<TValue>(ValidationAdapter<T> validation, string member, Func<T, TValue> getModel, Action<TValue> setControl, Func<TValue> getControl, Action<T, TValue> setModel, TValue emptyValue = default!, string errorMessage = "Invalid value."); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L42). Bind a writable typed slot with F15 conversion presentation. The same staged read semantics apply: no assignments occur if any read fails.
- ` public void WriteControls(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L56). Copy the current buffer to controls, clearing them to their configured empty values.
- ` public void ReadControls(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L71). Read all editable controls before assigning any values, then notify the ViewModel.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DirectBindingAdapter.cs#L94)

### ` Passero.Framework.NT.Wisej.GDGTextBox `

` public class GDGTextBox : TextBox `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L12)

DEV security-aware textbox metadata, using the existing NT restrictive RAD binding. Legacy flags and lists are descriptive metadata only; they never grant or revoke access.

- ` public string BusinessObjectName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L20)
- ` public string BusinessSystemName { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L23)
- ` public bool EnableVisibilityCheck { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L26)
- ` public bool EnableEditabilityCheck { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L28)
- ` public List<string> VisibilityAllowedUsers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L31)
- ` public List<string> EditabilityAllowedUsers { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L33)
- ` public void BindSecurityPolicy<T>(RadBinding<T> binding, string propertyName) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L38). Register with one active caller-owned direct RAD editor configured with a presentation policy. The repository, pending-edit guards and binding lifecycle remain authoritative.
- ` public void ApplySecurityRules(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L48)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GDGTextBox.cs#L53)

### ` Passero.Framework.NT.Wisej.GridEditorNavigation `

` public static class GridEditorNavigation `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GridEditorNavigation.cs#L10)

Find editable cells without changing selection, ending edits or writing data.

- ` public static DataGridViewCell? FindNextEditableCell(DataGridView grid, int row, int column, bool backwards = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/GridEditorNavigation.cs#L14). Traverse visible columns in display order, skipping hidden/read-only cells and new-row placeholders. Use (-1, -1) to start at the first (or last when backwards) cell. No wrap at the end.

### ` Passero.Framework.NT.Wisej.IQbeNativeReportPresenter `

` public interface IQbeNativeReportPresenter : IQbeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L17)

Presenter using a native report viewer directly, with no intermediate rendered document.

- ` Task PresentNativeAsync(QbeReportRequest request, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L19)

### ` Passero.Framework.NT.Wisej.IQbeReportPresenter `

` public interface IQbeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L11)

Host-specific PDF viewing, printing and file delivery. The report form is identical on both platforms.

- ` Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L13)

### ` Passero.Framework.NT.Wisej.LookUpMode `

` public enum LookUpMode `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L11)

- ` Standard ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L11)
- ` Enhanced ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L11)

### ` Passero.Framework.NT.Wisej.LookupCompletedEventArgs `

` public sealed class LookupCompletedEventArgs(ExecutionResult result, LookupOutcome? outcome) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L13)

- ` public ExecutionResult Result { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L15)
- ` public LookupOutcome? Outcome { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DbLookUpTextBox.cs#L16)

### ` Passero.Framework.NT.Wisej.ModelComponent `

` public sealed class ModelComponent : System.ComponentModel.Component `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L12)

Toolbox component for a caller-owned designer BindingSource and runtime Model editor. Construction never connects to a repository or loads data.

- ` public ModelComponent(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L19)
- ` public ModelComponent(IContainer container); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L20)
- ` public string Name { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L26)
- ` public BindingSource? DataSource { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L29)
- ` public RadBinding<T> Attach<T>(ViewModel<T> viewModel, ValidationAdapter<T> validation) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L41)
- ` public RadBinding<T> Attach<T>(ViewModel<T> viewModel, ValidationAdapter<T> validation, IFieldPresentationPolicy? presentationPolicy) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L44)
- ` public void Detach(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L54)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ModelComponent.cs#L60)

### ` Passero.Framework.NT.Wisej.NavigationAction `

` public enum NavigationAction `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)

- ` First ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Previous ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Next ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Last ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` New ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Save ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Delete ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Undo ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Refresh ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Edit ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` CancelOperation ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` Reconcile ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)
- ` SelectPosition ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L402)

### ` Passero.Framework.NT.Wisej.NavigatorButtonOptions `

` public sealed record NavigatorButtonOptions(string Id, string? Caption = null, Keys Shortcut = Keys.None) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L142)

Use NavigationAction/NavigatorHostAction names or an explicitly registered custom id. F1–F12 shortcuts (optionally with modifiers) are unique. Caption null retains the default caption.


### ` Passero.Framework.NT.Wisej.NavigatorDisposition `

` public enum NavigatorDisposition `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)

- ` Unavailable ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` Executed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` CancellationRequested ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` EditorDiscarded ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)
- ` Failed ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L403)

### ` Passero.Framework.NT.Wisej.NavigatorErrorEventArgs `

` public sealed class NavigatorErrorEventArgs(Exception exception) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L418)

- ` public Exception Exception { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L420)

### ` Passero.Framework.NT.Wisej.NavigatorHostAction `

` public enum NavigatorHostAction `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)

Optional presentation actions; the application owns query/report/close lifecycle.

- ` Find ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)
- ` Print ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)
- ` Close ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigatorBar.cs#L138)

### ` Passero.Framework.NT.Wisej.NavigatorResult `

` public sealed record NavigatorResult(NavigationAction Action, NavigatorDisposition Disposition, OperationOutcome Outcome, Exception? Error = null) `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L404)

- ` public ExecutionResult? UnifiedResult { get; init; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L407)
- ` public ExecutionResult ExecutionResult { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/DataNavigator.cs#L408)

### ` Passero.Framework.NT.Wisej.QBEForm<T> `

` public class QBEForm<T> : Form where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L12)

Shared runtime QBE editor and read-only result preview for both UI platforms.

- ` public DataGridView QueryGrid { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L20)
- ` public QbeQueryBuilder<T> QueryBuilder { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L43)
- ` public bool UseQueryBuilder { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L45)
- ` protected FlowLayoutPanel Actions { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L59)
- ` protected Label StatusLabel { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L60)
- ` public bool UseContainsOperator { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L63)
- ` public bool ShowFilterPresetButtons { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L66)
- ` public event EventHandler<QbeGridPresetEventArgs>? QueryGridSaving; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L68)
- ` public event EventHandler<QbeGridPresetEventArgs>? QueryGridLoading; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L69)
- ` public CultureInfo FilterCulture { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L71)
- ` public Func<DateOnly>? WorkDateProvider { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L75)
- ` public DataGridView ResultGrid { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L81)
- ` public IReadOnlyList<T> Results { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L86)
- ` public QuerySpec? LastPreviewQuery { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L87)
- ` public OperationOutcome LastApplyOutcome { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L88)
- ` public Exception? LastError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L89)
- ` public IReadOnlyList<T>? AcceptedSelection { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L92). The explicitly accepted rows, or null until selection succeeds. Closing cancels.
- ` public QBEForm(QbeSession<T> session); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L96)
- ` public QBEForm(QbeSession<T> session, QbeSelectionMode selectionMode); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L98)
- ` public ExecutionResult<QbeResult<T>>? LastResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L100)
- ` public QbeResult<T>? AcceptedResult { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L104)
- ` public QBEForm(QbeSession<T> session, QbeResultMode mode, QbeResultTarget<T>? target = null, Func<QbeResult<T>, CancellationToken, Task>? callback = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L108)
- ` public void SetFilter(string property, FilterOperator op, string value = "", string upper = ""); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L241). Set or clear an individual editor by registered property name.
- ` public void SetCondition(string property, string condition); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L252). Set the same text that a user enters in the Value/Condition cell.
- ` protected void RequestSaveFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L282)
- ` protected void RequestLoadFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L288)
- ` public virtual void ClearFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L299)
- ` protected virtual IReadOnlyList<Sort>? GetSorts(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L311)
- ` protected void ConfigureReportTabs(Control sortControls, Control exportControls); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L315). Report mode keeps typed criteria and builder, with separate report sort and document export.
- ` protected void HideSingleSort(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L327)
- ` public int PageLimit { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L334)
- ` public string SaveGridRules(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L342)
- ` public void LoadGridRules(string json); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L350)
- ` public QuerySpec BuildQuery(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L366)
- ` public async Task SearchAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L377)
- ` public IReadOnlyList<T> AcceptSelection(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L403). Accept the displayed selection without applying a query or touching a target editor.
- ` public async Task<OperationOutcome> ApplyAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L416)
- ` public async Task<ExecutionResult<QbeResult<T>>> CompleteResultAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L433)
- ` protected void SetRunning(bool running); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L484)
- ` protected virtual void OnRunningChanged(bool running); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L500)
- ` protected virtual void CancelActiveOperation(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L501)
- ` protected bool IsFormDisposed { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L502)
- ` protected void EnsureIdle(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L504)
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L510)
- ` protected virtual void EnsureResultExportAllowed(QbeExportFormat format); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L521). Export only the authorized query preview, not a second query.
- ` public byte[] ExportResults(QbeExportFormat format); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEForm.cs#L523)

### ` Passero.Framework.NT.Wisej.QBEReport<T> `

` public sealed class QBEReport<T> : QBEForm<T> where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L29)

Report-specific extension of the F11 editors; never applies data to a ViewModel.

- ` public QbeReportFormat PreviewFormat { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L53)
- ` public QbeReportOutput? LastOutput { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L66)
- ` public QbeReportRequest? LastNativePreview { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L67)
- ` public Exception? LastRenderError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L68)
- ` public QBEReport(QbeReport<T> report, IQbeReportPresenter presenter); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L70)
- ` public void RefreshOutputOptions(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L118). Refresh UI availability after a host policy change. Dispatch does not trust this snapshot.
- ` public IReadOnlyList<Sort> Sorts { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L167)
- ` public void SetSorts(IEnumerable<Sort> sorts); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L169)
- ` protected override IReadOnlyList<Sort>? GetSorts(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L195)
- ` public override void ClearFilters(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L197)
- ` public async Task<QbeReportOutput> RenderAsync(QbeReportFormat format, bool export = false, CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L203)
- ` public async Task PreviewAsync(CancellationToken ct = default); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L244)
- ` protected override void EnsureResultExportAllowed(QbeExportFormat format); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L298)
- ` protected override void OnRunningChanged(bool running); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L303)
- ` protected override void CancelActiveOperation(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L308)

### ` Passero.Framework.NT.Wisej.QBEReportManager `

` public sealed class QBEReportManager : Form `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L312)

Heterogeneous catalog. Each registration owns its own report/session factory and UI presenter.

- ` public string? DefaultReport { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L320)
- ` public IReadOnlyList<string> AvailableReports { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L322)
- ` public QBEReportManager(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L325)
- ` public void Register<T>(string name, Func<QBEReport<T>> factory) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L341)
- ` public void Register<T>(string name, Func<QBEReport<T>> factory, Func<bool> canOpen) where T : class, new(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L345). Register with a live catalog permission. Factories run only on authorized Open.
- ` public void RefreshReports(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L362)
- ` public void OpenSelected(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L374)
- ` public void OpenDefault(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L379)
- ` public void Open(string name); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L381)

### ` Passero.Framework.NT.Wisej.QbeExportFormat `

` public enum QbeExportFormat `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)

- ` JSON ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)
- ` XML ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)
- ` CSV ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)
- ` Excel ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeResultExport.cs#L12)

### ` Passero.Framework.NT.Wisej.QbeGridPresetEventArgs `

` public sealed class QbeGridPresetEventArgs(string? json = null) : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L22)

- ` public string? Json { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L24)
- ` public bool Cancel { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QBEReport.cs#L25)

### ` Passero.Framework.NT.Wisej.QbeQueryBuilder<T> `

` public sealed class QbeQueryBuilder<T> : UserControl where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L14)

Shared port of the PasseroFramework.Dev QueryBuilderControl. All Core operators are available on both platforms. WinForms-NT additionally offers its native subset editor.

- ` public event EventHandler? RulesChanged; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L29)
- ` public event EventHandler<QbeQueryRequestEventArgs>? SaveQueryRequest; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L30)
- ` public event EventHandler<QbeQueryRequestEventArgs>? LoadQueryRequest; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L31)
- ` public Func<DateOnly>? WorkDateProvider { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L39)
- ` public QbeQueryBuilder(IEnumerable<QbeField<T>> fields); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L46)
- ` public void SetOperatorCaptions(Func<FilterOperator, CultureInfo, string?>? resolver, CultureInfo? culture = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L85). DEV-style operator caption customization scoped to this editor/session. The native WinForms-NT subset editor keeps its own labels. Rule identities and values are unchanged.
- ` public QbeGroupInput GetTree(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L108)
- ` public string GetRulesJson(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L116)
- ` public void LoadRulesJson(string json); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L123)
- ` public void LoadTree(QbeGroupInput rules); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L126). Validate before replacing the old tree. Presets cannot bypass registered fields.
- ` public void Clear(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L137)

### ` Passero.Framework.NT.Wisej.QbeQueryRequestEventArgs `

` public sealed class QbeQueryRequestEventArgs : EventArgs `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L634)

- ` public bool Handled { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/QbeQueryBuilder.cs#L636)

### ` Passero.Framework.NT.Wisej.RadBinding<T> `

` public sealed class RadBinding<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L13)

Metadata-driven editor bindings. Register existing controls without reflection or platform-specific model access. Edits are staged only on explicit Flush.

- ` public event EventHandler? EditorPending; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L24)
- ` public bool HasPendingEditor { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L25)
- ` public RadBinding(ViewModel<T> vm, ValidationAdapter<T> validation, BindingSource? source = null, CultureInfo? culture = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L29)
- ` public RadBinding(ViewModel<T> vm, ValidationAdapter<T> validation, BindingSource? source, CultureInfo? culture, IFieldPresentationPolicy? presentationPolicy); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L35). Restrictive UI policy is supported only for direct editors, never a native BindingSource that could independently republish a hidden value.
- ` public void BindText(TextBox control, string member, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L54). Text editors support strings, nullable primitive values, dates and enums. A blank non-string nullable member is null; blank required input is a conversion error.
- ` public void BindCheck(CheckBox control, string member, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L80)
- ` public void BindValue<TValue>(Control control, string member, Func<TValue> read, Action<TValue> write, Action<EventHandler> subscribe, Action<EventHandler> unsubscribe, Action<bool> setWritable, TValue emptyValue = default!, bool allowExistingKeyEdit = false); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L101). Bind any typed editor (for example ComboBox.SelectedValue) using explicit value and event adapters. Null is valid only for nullable members.
- ` public int BindControls(Control root); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L122). Opt-in discovery: a TextBox or CheckBox with Tag &quot;passero:Member&quot; is bound; unrelated controls and tags are left alone.
- ` public int BindDesignerControls(Control root); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L147). Adopt existing designer Text/Checked bindings to this component&#39;s dedicated BindingSource. Native display is retained; immediate write-back is disabled while attached so all conversion and validation follows the staged editor path. Other controls and data sources remain untouched.
- ` public void RefreshState(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L246)
- ` public void WriteControls(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L255). Discard unflushed values and present the current VM buffer.
- ` public void Flush(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L274). Convert every changed editor first; publish one detached candidate only if all conversions succeed and target identity and field permissions still match.
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/RadBinding.cs#L345)

### ` Passero.Framework.NT.Wisej.ResponsiveFieldPanel `

` public sealed class ResponsiveFieldPanel : FlowLayoutPanel `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L12)

Native wrapping container for field groups. Widths are recalculated in platform logical units, not multiplied by physical DPI on each resize. Child heights remain designer-owned.

- ` public ResponsiveFieldPanel(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L18)
- ` public int MinimumItemWidth { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L28)
- ` public int Spacing { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L35)
- ` public int MaximumColumns { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L42)
- ` public ResponsiveLayoutPlan CurrentPlan { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L49)
- ` public void Reflow(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ResponsiveFieldPanel.cs#L54). Reflow after a host replaces field groups; native layout owns wrapping and scrolling. The panel owns child horizontal margins and widths; use a container per field group.

### ` Passero.Framework.NT.Wisej.TextBoxFramed `

` public class TextBoxFramed : TextBox `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L9)

DEV-compatible single-line text editor with character and group separators.

- ` public TextBoxFramed(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L25)
- ` public int VerticalLineHeight { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L39)
- ` public Color PenColor { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L54)
- ` public float PenSize { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L68)
- ` public DashStyle PenStyle { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L83)
- ` public int VerticalLineStep { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L98)
- ` public override int MaxLength { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L113)
- ` public bool AutoFitWidth { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L126)
- ` public int ToolSlotWidth { get; set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L140)
- ` public void RefreshFrameLayout(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L156). Recalculate character metrics and layout after font or tool configuration changes.
- ` protected override void Dispose(bool disposing); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/TextBoxFramed.cs#L221)

### ` Passero.Framework.NT.Wisej.TreeItem<TKey> `

` public sealed record TreeItem<TKey> where TKey : notnull `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L12)

Typed tree row. Parent identity is explicit; default(TKey) is a valid key.

- ` public TKey Key { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L14)
- ` public string Text { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L15)
- ` public bool HasParent { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L16)
- ` public TKey ParentKey { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L17)
- ` public static TreeItem<TKey> Root(TKey key, string text); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L27)
- ` public static TreeItem<TKey> Child(TKey key, TKey parentKey, string text); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ControlsUtilities.cs#L28)

### ` Passero.Framework.NT.Wisej.ValidationAdapter<T> `

` public sealed class ValidationAdapter<T> : IDisposable where T : class, new() `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L12)

Presentation bridge for current-buffer validation and unassigned editor conversion errors. The host supplies error display callbacks (for example an ErrorProvider or label). All operations belong to the VM&#39;s owning UI context. No validation rules are duplicated.

- ` public event EventHandler? Changed; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L19)
- ` public Exception? LastObserverError { get; private set; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L20)
- ` public bool HasConversionErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L21)
- ` public bool HasErrors { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L22)
- ` public ValidationAdapter(ViewModel<T> vm); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L24)
- ` public IReadOnlyList<string> GetMemberErrors(string member); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L39)
- ` public IReadOnlyList<string> GetModelErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L46)
- ` public IReadOnlyList<string> GetAllErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L47)
- ` public void BindMember(string member, Action<string> display); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L51). Register one display slot per control; multiple controls may share a CLR member.
- ` public void BindModel(Action<string> display); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L57)
- ` public void BindSummary(Action<string> display); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L58)
- ` public void SetConversionError(string member, string? message); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L70). Report an editor error without modifying the model. Pass null to clear that member. Use a safe, localized message, not raw input or an exception dump.
- ` public TValue ReadConverted<TValue>(string member, Func<TValue> read, string message = "Invalid value."); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L89). Use inside F09 typed read delegates: failed conversions are not assigned; successful retries clear only the corresponding conversion error.
- ` public void EnsureNoConversionErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L106)
- ` public void ClearConversionErrors(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L112)
- ` public void Refresh(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L134)
- ` public void Dispose(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/ValidationAdapter.cs#L170)

### ` Passero.Framework.NT.Wisej.WisejEditSession `

` public sealed class WisejEditSession : IAsyncDisposable #else public sealed class WinFormsNtEditSession : IAsyncDisposable #endif `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L15)

One edit-window scope. All operations run on the owning presentation context. The caller supplies the authenticated server principal, policy, and an authorization-bound factory. No static or ambient user state.

- ` public PasseroSession Session { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L24)
- ` public bool IsClosing { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L25)
- ` public bool IsRunning { get; } ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L26)
- ` public static PlatformEditSession OpenAuthenticated(ClaimsPrincipal principal, IDataAuthorizationPolicy policy, Func<DataAuthorization, IRepositoryFactory> createFactory, string subjectClaimType = ClaimTypes.NameIdentifier, string? tenantClaimType = null); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L33)
- ` public static PlatformEditSession OpenAuthorized(DataAuthorization authorization, Func<DataAuthorization, IRepositoryFactory> createFactory); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L52). Open a window using an existing trusted host authorization (including revocable scopes). The caller retains ownership of the authorization lifetime and factory.
- ` public T Own<T>(T adapter) where T : class, IDisposable; ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L75). Transfer ownership of an adapter (not its borrowed controls or ViewModel). Register dependencies first so the navigator detaches before validation and sources.
- ` public async Task RunAsync(Func<CancellationToken, Task> action); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L86). Serialize window actions and link report/query work to the edit-window lifetime. Await the returned task; do not close or reenter the scope inside an action.
- ` public ValueTask DisposeAsync(); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Shared.UI/EditWindowSession.cs#L99). Cancel/await tracked work, detach UI adapters in reverse order, then asynchronously close the Core edit scope. Never implicitly save.

### ` Passero.Framework.NT.Wisej.WisejReportPresenter `

` public sealed class WisejReportPresenter : IQbeReportPresenter `

[Type declaration](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/WisejReportPresenter.cs#L7)

Wisej native PDF or HTML preview and client download. The preview stream lives until the viewer closes.

- ` public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken cancellationToken); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/WisejReportPresenter.cs#L9)
- ` public Form CreatePreview(QbeReportOutput output); ` — [source](https://github.com/gdelgiovine/PasseroFramework-NT/blob/aaba838b0f238a915135298edf51dd7e2697d971/src/Passero.Framework.NT.Wisej/WisejReportPresenter.cs#L27). Create an owned native Wisej preview form; caller may show or dispose it. A PDF stream is released on both close and direct disposal.

## Catalog coverage

Generated coverage: **18 source modules, 318 distinct module-qualified type entries, 1731 declared member entries**.
Shared UI declarations appear separately for Wisej and WinFormsNT; shared renderer declarations appear in both optional RDL adapters. Counts intentionally describe source declarations, not unique assembly metadata symbols or all inherited members.
