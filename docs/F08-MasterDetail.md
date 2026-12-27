# F08 — Multi-level Master/Detail

Baseline: v0.7.0 / F07 (982f4eb). The shared UnitOfWork transaction is unchanged.

```csharp
await using var uow = factory.CreateUnitOfWork();
var orders = uow.Enqueue<Order>([new(ChangeKind.Insert, order)]);
var lines = uow.EnqueueDependent<Order, OrderLine>(
    orders, 0, [new(ChangeKind.Insert, line1), new(ChangeKind.Insert, line2)],
    new ForeignKeyBinding(nameof(Order.Id), nameof(OrderLine.OrderId)));
var allocations = uow.EnqueueDependent<OrderLine, Allocation>(
    lines, 1, [new(ChangeKind.Insert, allocation)],
    new ForeignKeyBinding(nameof(OrderLine.Id), nameof(Allocation.LineId)));
await uow.CommitAsync(ct);
var committed = allocations.Values.Single();
```

The parent is a previous result handle in the same UnitOfWork; parentIndex is
its zero-based input row index. Queue multiple batches for different parents.
Children may themselves be parents, without a fixed depth. Dependencies are
forward in enqueue order, so cycles and cross-unit links cannot be formed.

Map every parent primary-key member exactly once using CLR property names
(not column aliases), with distinct writable mapped child members. Types must
match after removing Nullable<T>; computed, identity and concurrency-token
targets are rejected. Composite keys use one binding per component. Byte-array
keys are copied independently. A dependent child may be inserted or updated;
the mapped values replace its queued snapshot, not its Original or caller
object. Partial updates therefore retain F06 original-key/token semantics.
Only one parent row per dependent batch is supported; other foreign keys must
already be supplied by the caller. Alternate keys are not inferred.

Parent results are read internally after their database operation, before
the child's normal validation and write, on the same connection/transaction.
All result handles remain inaccessible until the whole commit succeeds.
Errors, cancellation and uncertain commits follow F07 policy. Explicit deletes
use ordinary Enqueue in child-first order; no automatic cascade, relationship
discovery, graph loading, ViewModel synchronization or UI. Do not change a
parent key with existing dependents unless the schema supports that operation.
Database constraints and caller-defined mappings remain authoritative.

Verification planned: four-level physical FK fixture in SQLite and the four
LIVE DBMSs, both ORMs, generated/reflection metadata; multi-parent fan-out,
two generated identities, composite key, partial update, invalid dependencies,
FK rollback and explicit child-first deletion. Core AOT smoke covers a dependent
chain with a test provider. No database or graphical UI AOT certification.
