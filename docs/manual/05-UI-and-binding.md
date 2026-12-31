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

A form's layout can be serialized independently of a live repository. In Visual Studio on Windows, use the installed matching designer tooling. Wisej design-time projects expose the Windows designer TFM in Visual Studio or with PasseroWisejDesigner=true; normal runtime builds target net10.0. The WinForms-NT Designer.cs files in the current demonstration were generated directly to the platform's conventions, not opened visually in Visual Studio. Build and runtime smoke passing are not a guarantee of designer serialization/opening functionality.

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
await vm.LoadAsync();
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

See [collection editing guide](../F21.3.3-Collection-Editing.md) for full wiring
and ownership rules.

## Explicit delegate bindings

Use instead of BindingSource for controls requiring custom read/write:
```csharp
using var fields = new DirectBindingAdapter<Customer>(vm);
fields.Bind(c => c.Name, value => textName.Text = value,
            () => textName.Text, (c, value) => c.Name = value, "");
fields.Bind(c => c.Id, value => labelId.Text = value.ToString());
await vm.LoadAsync();
fields.ReadControls(); // controls -> buffer, then NotifyEdited
await vm.SaveAsync();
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
navigator.Error += (_, e) => ShowError(e.Exception);
navigator.ActionFinished += (_, result) => ShowOutcome(result.Outcome);
await vm.LoadAsync();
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

The shared NavigatorResult exposes ExecutionResult and DataNavigator provides ExecuteWithExecutionResultAsync. Preserve the existing disposition for UI-specific distinctions; unavailable, staged, canceled and committed actions are not interchangeable. See [Unified Execution Result](../F21.3.4-Unified-Execution-Result.md).
