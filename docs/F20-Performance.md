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

### Measured results (same runner, generated metadata)

Code commit `dad83a93f915e848c0333b5d6d43e4a35ffba868`,
[benchmark job](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140022164/job/161226547235).
The harness reported 30 iterations per window case after five warm-ups;
elapsed time and allocations per operation are shown exactly as logged.

| Loaded rows | Legacy full-then-slice (ns) | Window 10 (ns) | Legacy allocated B | Window 10 allocated B |
|---:|---:|---:|---:|---:|
| 100 | 173,730 | 7,033 | 13,024 | 1,304 |
| 1,000 | 1,261,957 | 8,427 | 128,224 | 1,304 |
| 10,000 | 2,462,013 | 2,207 | 1,280,231 | 1,304 |

The measured 10-row allocation is constant; the full-then-slice path scales
with loaded rows. At 10,000 rows the measured allocation reduction is 99.90%.
The timing values are illustrative (shared runner/JIT/noise), not a general
speedup guarantee. Full defensive snapshots are still O(N).

At each tested size the harness recorded, per operation, one delta on a
load, save or ten-row batch; zero on move, AddNew/Undo and canceled reload.
Legacy property notifications remained 25, 22, 22, 16, 32 and 11 respectively;
command notifications 3, 3, 3, 1, 2 and 2. Move allocations were 3,016 B
at each size, and canceled reload allocations 3,488 B. The complete 27-row
measurement CSV is in the workflow's existing benchmark artifact.

### CI evidence

- [Linux solution CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140022077):
  success, 13 warnings / 0 errors; F20 structural tests in generated and
  reflection modes and SQLite both ORMs, existing regressions and samples.
- [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140021978):
  success; F20 PASS explicitly in SQL Server, PostgreSQL, Oracle, MySQL logs
  for both ORMs, 10/10 combinations including SQLite.
- [Deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140022164):
  success; existing Core trimmed/native and Node WASM AOT smoke, Dapper
  fixed-query probe, historical metadata benchmarks and F20 harness PASS.
  ORM analyzer 35 warnings / 0 errors (unchanged from F16). No end-to-end ORM,
  active-telemetry AOT or graphical UI certification.
- All 10 jobs across 3 workflows passed. Final documentation-only commit must
  pass CI before merge.
