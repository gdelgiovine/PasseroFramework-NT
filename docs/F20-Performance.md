# F20 — Core performance and observability (0.20.0)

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

## Verification and measurement

Headless regression tests use 100, 1,000 and 10,000 rows and an instrumented
metadata runtime to assert exact clone counts for bounded snapshots, unchanged
legacy behavior, independent byte arrays, batched delta count, observer
isolation and cancellation. Provider suites test trace correlation, tags,
row counts, redaction and failing sinks with Dapper and EF on SQLite and every
LIVE DBMS. Existing F16 policies and prior regression suites remain enabled.

The F20 measurement harness compares the legacy full-snapshot-then-slice
path with a ten-row window using the same generated metadata and in-memory
repository, in the same runner. It reports per-operation elapsed ns,
thread-local allocated bytes and notification counts over repeated operations
on 100, 1,000 and 10,000 loaded rows, including full snapshots, load, movement,
AddNew/Undo, save, a ten-row batch and canceled reload. This is a synthetic
synchronous Core benchmark, not database, UI or end-to-end latency. The
10,000-row fixture deliberately bypasses actual repository page limits.
No absolute runtime threshold is imposed on shared CI runners; structural
clone-count assertions are deterministic. Existing F04.1 historical metadata
benchmarks stay unchanged.

Run:
```sh
dotnet run --project benchmarks/Passero.Framework.NT.Benchmarks -c Release -- --f20
```

CI results pending.
