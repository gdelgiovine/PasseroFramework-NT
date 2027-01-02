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

Configure NuGet restore to use that feed and the approved sources for dependencies. Follow [distribution and migration](../F21.3.2-NuGet-consolidation.md) to avoid reusing cached adapter-only packages with the same version.

The easiest way to learn is to run the existing minimal sample:

```sh
dotnet run --project samples/Passero.Framework.NT.Sample
dotnet run --project samples/Passero.Framework.NT.Sample -- --ef
```

The first command uses Dapper, the second EF Core. Both create and remove a temporary SQLite database; neither touches production data.

## Lesson 2 - Write the Model

A Model is normally a plain C# class. It does not have to inherit from Form or DbContext. This is the Customer Model from the [actual sample](../../samples/Passero.Framework.NT.Sample/Customer.cs):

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

When a database generates the key, use DatabaseGenerated(Identity) with a supported type and matching schema. Leave the key unset until Save. Use DatabaseGenerated(Computed) for a database-calculated field and NotMapped for an application-only property. They are not synonyms. See [Model definition and persistence](02-Models-and-persistence.md) for composite keys, concurrency and generated values.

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

The [complete executable walkthrough](../../samples/Passero.Framework.NT.Walkthrough/Program.cs) checks a blank New buffer, required fields, commit, undo, update, batch edits, querying and deletion. Look for PASS F21.3 walkthrough. Unlike the adapted fragments above, this program is already part of the CI suite.

## Lesson 5 - Write a specialized ViewModel

When the application needs a particular operation, such as loading customers from one city, create a derived class. This teaching fragment follows the pattern of SalesMasterViewModel in [DemoEditors.cs](../../samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs).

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

- [WinForms-NT PublisherForm.cs](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/PublisherForm.cs) and its [Designer](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/PublisherForm.Designer.cs).
- [Wisej PublisherForm.cs](../../samples/Passero.Framework.NT.PasseroDemo.Wisej/PublisherForm.cs) and its [Designer](../../samples/Passero.Framework.NT.PasseroDemo.Wisej/PublisherForm.Designer.cs).
- [Models.cs](../../samples/Passero.Framework.NT.PasseroDemo/Models.cs): Publisher and other Models.
- [DemoEditors.cs](../../samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs): ViewModel composition.
- [CrudPage.cs](../../samples/Shared.PasseroDemo.UI/CrudPage.cs): runtime form wiring.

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

Do not mark programmatic changes from Load, Undo or navigation as user input. For numeric Id, handle native conversion errors with ValidationAdapter: invalid numeric text must block persistence and navigation that would hide the error. See the numeric handling in [MasterDetailPage.cs](../../samples/Shared.PasseroDemo.UI/MasterDetailPage.cs). For explicitly typed reads, DirectBindingAdapter and BindValidated are alternatives; see [UI and binding](05-UI-and-binding.md).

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

[DemoQueryUi.cs](../../samples/Shared.PasseroDemo.UI/DemoQueryUi.cs) constructs a QBE form. This adaptation assumes a clean Customer editor and navigator with one registration:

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

The demo creates two ViewModels in one session. [DemoEditors.cs](../../samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs) uses MasterDetailCoordinator and ForeignKeyBinding to map the committed parent key to the child.

A master/detail form has two field groups, two grids, four BindingSources (a current-record source and a committed-rows source for each Model), but **one DataNavigatorBar**.

- Master is active initially.
- Changing the master triggers an awaited update of its detail scope.
- When entering the detail, ask the navigator to activate the detail ViewModel. If refused, keep the previous active context.
- New on the detail inherits the saved parent key. Do not ask the user to type it.
- Ordinary Save persists only the active editor.
- Resolve dirty detail changes before switching master.

The real form uses Nav.ConfigureAfterDispatch(AfterDispatchAsync) for an awaited scope refresh following master commands. Do not start another ViewModel operation from a lifecycle notification. Hide or disable stale detail data if synchronization fails.

Read [SalesForm WinForms-NT](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/SalesForm.cs), [SalesForm Wisej](../../samples/Passero.Framework.NT.PasseroDemo.Wisej/SalesForm.cs) and [MasterDetailPage](../../samples/Shared.PasseroDemo.UI/MasterDetailPage.cs).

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

HybridRepositoryFactory follows the same contract even when Dapper handles the header and EF Core handles the lines. It shares one local connection and transaction. Two databases or independent Save operations do not provide that guarantee. See [Hybrid ORM](../F21.3.1-Hybrid-ORM.md).

## Lesson 10 - Add a report

QBEReport lets the user choose report criteria and render output. There is no need to duplicate the screen's search logic.

In PasseroDemo, press Print in Publishers or Sales. The report uses the fixed editor scope; detail reports remain limited to the selected order. DemoQueryUi.Report configures the repository and platform presenter. The standard demo produces HTML. Optional RDLC reporting uses separate Wisej and WinForms-NT integrations; those source-only integrations are not bundled in the consolidated NuGet packages.

See [DemoQueryUi.cs](../../samples/Shared.PasseroDemo.UI/DemoQueryUi.cs), [reporting and output](07-Reporting.md) and [Quickstart](../F21.3-Quickstart.md). A successful preview or export does not certify physical printing or every possible template.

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

[Architecture](01-Architecture.md), [editing and transactions](03-Editing-and-transactions.md), [search and query construction](04-Queries-and-search.md), [sessions and security](06-Sessions-and-security.md), [PasseroDemo manual](08-PasseroDemo.md) and [API contracts](../F21.3-API-reference.md).

The demos use isolated SQLite. For a real application, test the actual provider, schema, authorization and concurrency in a safe test environment. Core AOT validation does not establish AOT support for all providers or the entire UI. Full WinForms-NT browser AOT remains unvalidated; database credentials must remain server-side. See [deployment and limitations](../F21.2-Deployment.md).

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
