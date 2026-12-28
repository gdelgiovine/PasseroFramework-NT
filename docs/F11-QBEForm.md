# F11 — QBEForm (0.24.0)

Two independent filter editors feed the same portable QBE engine:

- QueryGrid: field allowlist, enabled flag, typed operators and values, explicit
  NULL, IN (one value per line), BETWEEN, literal contains/start/end and LIKE.
  AND/OR choice applies to grid rules only.
- QueryBuilder: a nested AND/OR tree. WinForms-NT uses the native
  `System.Windows.Forms.QueryBuilder` with its existing package. Wisej.NET 4.1
  uses a compatibility implementation built with standard Wisej controls,
  mirroring the native field/operator/group interaction without native painting
  internals or external widget dependencies. Wisej 4.2 is not targeted.
  The common subset is equality, ordered comparison, Contains, StartsWith and
  NULL checks. Advanced types or operators outside that subset use QueryGrid.
  DateTime rules use date-only input at midnight; precise times use QueryGrid.

## Use

```csharp
var definition = QbeQuery<Customer>.ForEntity();
var session = new QbeSession<Customer>(definition, vm.Repository, vm,
    flushEditors: navigator.FlushEditors,
    canApply: () => !navigator.HasPendingEditor);
using var form = new QBEForm<Customer>(session);
form.ShowDialog();
```

For a multi-VM navigator the host must also verify that the target is still
active, e.g. `canApply: () => navigator.ActiveViewModelIs(vm) &&
!navigator.HasPendingEditor`. Bind the session to a specific VM; there is no
implicit switch. ShowDialog ownership/lifetime is host-specific; use the
platform's modeless callback pattern where appropriate.

Search runs on the repository and shows independent read-only preview values.
Apply runs the current criteria through the target VM's normal load lifecycle,
honoring cancellation, veto and dirty/reconciliation/permission guards. It is
not an implicit save. The host can provide explicit pending-editor/identity
checks. Refresh of a target uses the resulting QuerySpec. Security is enforced
by the repository policy: fixed UI criteria are not an authorization boundary.

A trusted fixed QuerySpec may supply filters and sort defaults; fixed criteria
are ANDed with user criteria. Explicit UI sorting uses registered fields only.
The limit is 1–1000; the headless builder API supports offset. Grid edits are
culture-aware; builder literals are invariant. The QueryBuilder supports a
bounded tree of 100 nodes/rules and max depth eight.

For custom SELECT/DTO results, use `QbeQuery<T>.ForProjection(fields)` with
explicit typed accessors and construct a SQL QbeSession with the trusted
SqlQuerySpec and DatabaseProvider. A projection needs an explicit unique sort
(or fixed sort). Composition delegates to F04, retaining parameters and timeout;
the repository authorization policy may reject the composed SQL unless approved.
Only a compatible full mapped row may be applied to a ViewModel. Entity searches
cannot silently replace a current custom SQL context.

The screen owns no repository or ViewModel. Cancel propagates through the
session; closing while executing requests cancellation and keeps the form alive.
Errors remain available to the host without displaying raw SQL or connection data.

## Validation

Shared headless tests exercise typed grid and nested rules on both ORM engines
and all existing DBMS integration combinations, literal escaping, fixed filters,
preview isolation, target guards/veto, cancellation, and custom SELECT composition.
CI pending. Runtime graphical tests, designer support, saved query presets and UI
AOT are not certified. The Wisej 4.1 compatibility editor mirrors the native
logical model but is not a binary port of the WinForms-NT painted control.
