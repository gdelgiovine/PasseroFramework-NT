# Performance, observability and operational troubleshooting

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

The F20.1 measured gates compare the candidate and baseline on the same runner. The documented representative 10,000-row Move allocated 3,016 bytes on the previous path versus 2,352 on the candidate (~22% reduction); AddNew/Undo 5,792 versus 4,584 (~21%). Full snapshots were intentionally unchanged. See [F20.1 evidence and raw artifact links](../F20.1-Allocations.md) for conditions, complete measurements and structural assertions. These are allocated-byte measurements, not guaranteed improvements for process RSS, response time or database throughput.

## Monitoring and cancellation

Use the Core telemetry sources and trusted persistence callbacks to correlate operation start, completion and failures with the application session. The source catalog lists telemetry names and public contracts; wire the host's appropriate OpenTelemetry listeners/exporters. Avoid recording connection strings, SQL parameter values, personal identifiers or arbitrary raw model records. Use bounded stable dimensions instead of per-row high-cardinality labels. Measure both operation and presentation refresh; a successfully committed write can be followed by a failed UI refresh, which needs different diagnosis.

Async and CancellationToken are operation-control mechanisms, not proof of rollback. Propagate cancellation through async calls and do not block owner contexts. A request to cancel may arrive after the transaction's noncancelable commit boundary. Keep explicit outcomes, operation correlation, cleanup errors and reconciliation state in logs. Provide a clear user message when commit status is unknown; tell the user to verify rather than repeatedly pressing Save. Only retry known safe read/transient operations according to trusted provider/application policy; never add a blind write retry around CommitAsync.

## Troubleshooting guide

| Symptom | Likely contract to inspect | Appropriate corrective action |
|---|---|---|
| New displays previous row | Current editor source shared with grid, stale binding, ignored transition | Separate sources; verify buffer identity and dirty/pending command outcome |
| Save returns but grid unchanged | Veto, validation, unavailable command, observer failure or failed publication | Inspect NavigatorResult and LastOutcome; differentiate commit from presentation |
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
