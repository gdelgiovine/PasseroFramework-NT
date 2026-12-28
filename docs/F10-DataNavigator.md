# F10 — DataNavigator (0.23.0)

Shared Wisej.NET / WinForms-NT component, using F09 edit and committed-row
binding and existing F05/F13/F16 Core capabilities. No Core, ORM, SQL,
authorization or lifecycle contract changes.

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
control and graphical host validation remains F17–F19.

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
synchronize controls when ModelItem changes. Control-level conversion display,
formatting and validation integration remain F15. The host must disable
actual editors during busy/read-only state; button capability is not a
security boundary.

```csharp
// Capture the displayed revision from the independent F09 grid source.
var result = await navigator.SelectPositionAsync(index, displayedRevision);
```

SelectPositionAsync rejects stale revisions, checks dirty state after flush,
and invokes VM MoveAt in committed unsorted order. Never bind grid currency
directly to the current editor. Host selection/highlight and repeater integration
remain explicit, not reflected from control trees. Compose several typed
navigators for master/detail, with F07/F08 transaction orchestration owned by
the application; no automatic commit/cascade or dynamic VM/repository swapping.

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

## Verification

Existing F09 BindingSource smoke programs now execute the same F10 scenarios
on both platform packages: boundary state, blank AddNew, validation, dirty
movement, permissions, SQL reload, stale selection, lifecycle veto, busy guard,
cancel, unknown commit and reconciliation, observer isolation and direct
editor-only discard. Full solution build verifies the toolbar API; no graphical
control interaction, designer, WASM UI or UI AOT certification is claimed.
Code head 0f23f092e0fa54de717ec18ec738462920fb4962: all 11 Linux jobs passed.
[CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52253432230)
logs explicitly report both F10 smoke cases on each platform.
LIVE, packages, native/trim/WASM Node, ORM/Dapper probes and benchmarks
also passed. These checks do not launch the graphical toolbar.

## F10.1 Multi-ViewModel (0.23.1)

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

No new dynamic/reflection dispatch is introduced. Actual platform UI AOT and
graphical event integration are not certified. Shared F10.1 smoke tests are
included in both platform CI programs. Verified on code head `6fd048da1876d785349c98a0debadc5bc95d022e`:
[Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304917),
[LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304965),
[packages](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304905) and
[deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304972)
passed all 11 jobs, including the F10.1 shared smoke suites on both platforms.
