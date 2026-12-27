# F05 — ViewModel non-UI (0.5.0)

Baseline: main 0.4.2 (abbee53e), post-merge Linux CI 52089053568 success.

## Comparative audit
Dev splits ViewModel into Core, Navigation, State, Commands, Repository,
Query, Controls and Events. NT already had detached navigation currency,
blank AddNew, independent current/list Shadow, single-row asynchronous CRUD,
read-only SQL projections, reload and dirty navigation protection. These are
retained. Dev's property notifications, command readiness, edit/session states
and undo behavior are represented in the portable NT API rather than copying
Wisej BindingSource, control-state or repository-specific APIs.

## F05 additions
- ViewModelState and ViewModelOperation independently represent edit state and
  in-flight operation; BeginEdit/CancelEdit supplement existing AddNew/Undo.
- CanExecute/ExecuteAsync and CommandsChanged support adapters without async-void.
  Direct API remains available, retaining its original semantics.
- PropertyChanging for ModelItem replacement, PropertyChanged for derived state,
  INotifyDataErrorInfo for explicit validation snapshots and rejected saves.
- ChangedMembers uses IEntityRuntime. No additional reflection introduced.
- CancelOperation cooperatively cancels the linked token; canceled reads leave
  the previous session intact. Repository failure preserves the edit buffer;
  error/cancellation results are exposed while exceptions propagate.
- Notification callbacks cannot initiate nested session operations. Callers must
  remain on one UI/execution context and not edit the exposed POCO during async
  operations. ModelItem is intentionally not a proxy; call NotifyEdited after
  mutating it, including in-place array edits. Validation snapshots are cleared
  on buffer replacement. GetErrors(null/empty) returns aggregate messages.
- Cancellation after successful persistence is not an implicit rollback.
  Database/ORM generated values and concurrency behavior remain unchanged.

## Deferred
Batch editing/updates (F06), multi-model UoW (F07), master/detail (F08),
UI binding and lifecycle/interception phases. Functional coverage is not a
claim of API equivalence to all legacy Dev members.

## Verification
New deterministic memory-repository tests are executed by the existing suite
for both metadata configurations and LIVE invocations. Existing ORM and
deployment workflows are unchanged. CI results pending.
