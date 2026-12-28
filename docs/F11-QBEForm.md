# F11 — QBEForm (0.24.0)

Two independent filter editors feed the same portable QBE engine:

- QueryGrid: field allowlist, enabled flag, typed operators and values, explicit
  NULL, IN (one value per line), BETWEEN, literal contains/start/end and LIKE.
  AND/OR choice applies to grid rules only.
- QueryBuilder: the same full port of the PasseroFramework.Dev
  QueryBuilderControl, GroupEditor, RuleEditor and JsonEditorForm concepts on
  both Wisej.NET 4.1 and WinForms-NT. Both support every operator and field
  type registered by QbeField, nested AND/OR groups, optional lookup captions,
  drag/drop group transfer, and a shared JSON preset with Load/Save events.
  IN is a JSON array of strings in the rule editor (no ambiguity for commas
  or newlines); BETWEEN has separate bounds. Invariant text editors preserve
  numerical and date/time precision. The rule editor exposes no SQL or provider
  interfaces. Wisej 4.2 is not targeted.
- WinForms-NT additionally offers its native QueryBuilder as an alternative
  editor. Its native field/operator repertoire is smaller: no BETWEEN, IN,
  EndsWith, LIKE, precise times or custom lookup catalogs. Switching is
  transactional: an incompatible tree remains in the full editor, and
  switching back retains the native tree. The full editor is the default
  on **both** platforms, ensuring functional parity without removing features.
  Native date input is day-only. Unsupported native operations are available
  in the full editor on both platforms.

Source reference: PasseroFramework.Dev commit
`a5c503dd691abfe39c8657aef15fb6ab5caee5e4`,
`Passero.Framework.Controls/QueryBuilder/`. The recursive editor,
column/operator binding, value and lookup handling, snapshot/restore, drag
transfer and JSON dialog are adapted to the shared NT UI. The legacy direct SQL
generator, SQL parser, Dapper dependencies, reflection-based ViewModel
discovery and Windows-only graphics measurement are deliberately not ported.
Portable JSON uses the Dev condition/rules/field/operator/value/value2 schema;
NT emits arrays for IN and imports Dev comma-separated IN literals. Operators
not defined by the NT Core are rejected rather than approximated. Presets
are bounded and validated against current field metadata before replacement.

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
culture-aware; builder literals are invariant. Provide lookup values using the optional
`lookupItems` argument of `QbeField<T>.Create` or its constructor. The QueryBuilder supports a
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
All 11 Linux CI jobs passed on code commit [73ee3dc](https://github.com/gdelgiovine/PasseroFramework-NT/commit/73ee3dc38de0b68c8582e2ee8da45e265374337f): solution build/regressions, Dapper and EF Core across SQLite and the four live DBMS, external NuGet consumers, deployment/AOT/WASM and benchmarks. Tests include shared preset serialization,
legacy IN import, all operator keys, exact literals, unknown field rejection
and same result set before/after round-trip. Runtime graphical tests, designer
support, drag-and-drop interaction and UI AOT are not certified.
