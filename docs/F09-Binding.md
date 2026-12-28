# F09 — Shared presentation binding (0.22.0)

The Wisej and WinForms-NT packages compile the same adapter source against
their own BindingSource object model. No UI dependency enters Core. The
existing DataNavigator constructor and BindingAdapter API remain available;
the command/visual navigator upgrade is F10.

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
pending control values. On Undo, discard rather than flush. Native control
conversion/error display and enabling controls based on field capabilities
remain F15/F10. Configure editors as read-only for SQL projections; the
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

## Verification

Linux CI builds the complete solution and executes the same BindingSource
smoke against both real platform packages, without opening graphical windows.
Tests cover blank AddNew, Undo, detached editing, typed delegate reads,
conversion read failure, selection/revision guards, failed and successful
writes, incremental and batched deltas, reload and disposal. Existing CI,
LIVE ORM matrix, packaging and AOT/deployment checks remain unchanged.
Graphical designer, browser, real control validation and target OS tests
remain future phases F10/F15/F17–F19.

Code head bcc665beeda554bf4ac714733b7455fb294daf37: 11/11 Linux jobs passed.
The main build, both Core suites and both real BindingSource smoke programs
passed ([CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52251206352)).
LIVE, packaged consumers and deployment/benchmarks also passed. These checks
do not launch a graphical application or certify platform UI AOT.
