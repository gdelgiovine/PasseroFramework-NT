# F06 — Atomic changed-column ViewModel batch

Baseline 0.5.0 (08979b5), post-merge Linux CI 52091329656 passed.

## API

```csharp
await vm.LoadAsync();
var a = vm.CreateBatchEdit(0);
var b = vm.CreateBatchEdit(1);
a.Item.Name = "New name";
b.Item.City = null;
int changed = await vm.SaveBatchAsync([a, b], cancellationToken);
```

All edits represent loaded committed rows. Original and Item are independent
copies. The ViewModel compares Original against its current committed Shadow;
position alone is insufficient. Duplicate/out-of-range positions and stale
shadows fail before persistence. An unchanged row is skipped, including a row
with changes only to unmapped fields. Discard external edit objects to cancel
before saving. Single-record edits and new rows retain F05 semantics.

## Repository contract

`IPartialUpdateRepository<T>.ApplyChangedAndReturnAsync` accepts update changes
only. Dapper and EF share `Change<T>.UpdateMode` and the metadata-derived
changed-column list. Direct opt-in no-op updates are rejected (the ViewModel
filters them). Application-assigned key changes remain supported; identity,
computed and timestamp columns are not writable. A managed Int64 concurrency
version is advanced once per real update as required. Original primary keys and
tokens remain predicates. EF marks only selected fields modified; its existing
EF-metadata relational path supports changed keys and Oracle physical aliases.

Every batch is one existing repository transaction. Returned complete mapped
rows are reloaded within the transaction, preserving columns not written by
the batch and refreshing generated tokens/values. Copies are published only
after successful commit. On rollback/cancellation, ViewModel Shadows and caller
edit objects remain untouched; batch validation errors are reported as operation
errors rather than assigned to the arbitrary current row.

## Boundaries

- One model, one repository, loaded rows, UPDATE only. No F07 UoW or bulk SQL.
- No automatic retry; ambiguous commit requires reload/reconciliation.
- Same-field concurrent updates without a concurrency token are last-writer-wins.
- Per-row full refresh adds a read but avoids incorrect shadows from stale
  untouched columns. Existing legacy full-column path remains unchanged.
- Observer/model setter exceptions after commit cannot reverse persistence;
  caller must reload before retrying. ViewModel is single-context as in F05.

## Verification

New deterministic gating tests and real SQLite/LIVE tests for both ORMs.
Existing Linux and AOT workflows unchanged. CI pending.
