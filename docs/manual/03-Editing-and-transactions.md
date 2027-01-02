# Application development: editing and transactions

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

See the [collection editing guide](../F21.3.3-Collection-Editing.md) for the example,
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

Use SaveWithResultAsync, SaveCollectionWithResultAsync, SaveBatchWithResultAsync and CommitWithResultAsync for explicit transaction outcomes. Check IsCommitted, HasValue and RequiresReconciliation; a no-op is a successful warning, not a commit. Existing throwing APIs are retained. See [Unified Execution Result](../F21.3.4-Unified-Execution-Result.md).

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
