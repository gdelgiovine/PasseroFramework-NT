# F07 — Single-connection multi-model Unit of Work

Baseline main 0.6.0 (8fc8541), post-merge Linux CI 52092987936 PASS.

## API

```csharp
IUnitOfWorkFactory factory = new DapperRepositoryFactory(options);
// Alternatively new EfRepositoryFactory(options).
await using var uow = factory.CreateUnitOfWork();
var customer = uow.Enqueue<Customer>([new(ChangeKind.Insert, newCustomer)]);
var invoice = uow.Enqueue<Invoice>([new(ChangeKind.Insert, newInvoice)]);
await uow.CommitAsync(ct);
var committedCustomer = customer.Values.Single();
var committedInvoice = invoice.Values.Single();
```

All inputs and originals are cloned through IEntityRuntime when enqueued;
operations execute in enqueue order. Results expose detached clones in input order
only after successful commit of the complete transaction. Use Change.UpdateMode
ChangedColumns to retain F06 partial updates. Input objects and existing ViewModel
shadows are never mutated by the coordinator. Reload or consume the committed
results explicitly. No provisional identity is exposed to dependent operations.

## Transaction ownership

- Dapper: factory creates one DbConnection and one DbTransaction, passes both to
  the existing typed repository write implementation; no nested commit.
- EF Core: one owner context opens the connection and transaction; per-model
  PasseroDbContext instances use the owner's connection with ownership false,
  and enlist via UseTransactionAsync. Their write path is the same as standalone
  EF, including generated value refresh and relational key/Oracle alias paths.
- Coordinator commits only once. Results are staged before that decision. Failed
  operations roll back using CancellationToken.None; no successful prefix is
  published. Cancellation is observed before commit; commit itself is not
  cancelable because its outcome must not be misidentified as rolled back.
- Queue is single-use. Rollback or disposal while Pending discards without
  opening a connection. Commit failure yields CommitOutcomeUnknown even if a
  subsequent rollback reports success; never automatically retry it. A known
  rollback allows a new unit only through explicit caller action. CleanupError
  preserves secondary rollback/disposal errors without masking Failure.

## Scope

Writes only, same ORM and database options; no cross-ORM/distributed transaction,
transactional reads, raw commands, bulk SQL, ViewModel auto-sync or UI.
Master/detail dependent generated keys are F08. Do not use the same physical
row twice with incompatible original tokens; execution order remains explicit.
Commit result snapshots reflect each operation's result at its execution point,
not automatic refresh of earlier result handles after later writes.

## Verification

New deterministic state/ambiguous commit tests, SQLite and LIVE multi-model
tests for both ORMs, and generated Core AOT smoke. Existing CI workflows
unchanged. No local SDK; CI pending.
