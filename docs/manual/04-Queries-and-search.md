# Query construction, paging, lookups and QBE

## Query design

A data-oriented UI normally needs a list query and an exact selection operation. Build the list query as a typed QuerySpec instead of concatenating SQL. Separation between query construction and execution means a query definition can be created, validated, stored or passed between application components without exposing a physical connection. The repository applies any mandatory authorization filters before paging. The filter field is the CLR member name (including case as required by the mapping), not a SQL expression or UI caption; values must be typed for the member.

Filter operators in the public enum and Criterion helpers express comparisons, membership, ranges, null checks and string searches. Refer to the source catalog for all overloads. Compound AND/OR groups allow a tree of criteria rather than forcing each filter into a single global Boolean match. Choose the operator carefully: literal Contains, StartsWith and EndsWith have a different contract from a deliberate LIKE pattern. Validate user input with registered QBE fields; never treat arbitrary field names or SQL fragments as accepted options.

The QueryBuilder<T> API supports typed query construction, explicit ordering, Page for offset/limit and Seek for continuation. Default query limits protect the interactive editor from uncontrolled reads. Application-defined ordering must be deterministic. The engine appends keys as needed to disambiguate equal sort values; this is important even when a user sorts by a non-unique name. A cursor includes the effective ordering, not only the displayed first sort value.

## Offset versus keyset paging

Use offset paging for an ordinary accessible finite result set when the user needs a positional page and the database cost is acceptable. A large offset can become expensive; concurrent changes may shift page boundaries. Use keyset paging for sequential traversal where the ordering/key tuple is stable. Obtain a continuation cursor from the last row of the previous result using its query and metadata, and preserve the same effective ordering and filters for follow-up pages. Mixing a different ordering with an existing cursor is invalid. The framework's cursor is not a guarantee of transaction snapshot consistency across pages.

The walkthrough contains executable code for keyset navigation, typed query and the metadata cursor. Construct a fresh cursor after a query change, model change or explicit reset. If a user changes criteria, reset the page and start a new search rather than applying stale position or cursor state. Index the typical scope and ordering fields on the physical database and measure query plans under realistic conditions. A query with multiple sort fields requires the complete order tuple to move the correct number of records.

## Exact lookup versus search

RecordLookup<T> is a separate service for typed exact equality lookups. A result distinguishes empty, not found, found and ambiguous; do not arbitrarily choose the first record when the business key is not unique. Compound filters allow multiple key components. An exact lookup never parses free-form SQL or silently applies a different filter. For interactive searching or multi-row selection use a QBE form. A successful lookup may display additional information or stage a mapped value into the current edit; it is not a Save.

When a lookup updates more than one field (e.g. sales line title and unit price), stage the mapping atomically against the expected current record via the documented edit/selection API. Check current context again on return from an asynchronous search or modal dialog. A response for the old current item must not mutate the item selected in the meantime. Respect the application restriction that price adoption is on a New sales line, not an implicit change of historical sales prices.

## Query-by-example: architecture

QbeQuery<T> defines the field allowlist, value types, permitted operators and any fixed criteria. A QbeSession<T> joins a definition and repository and optionally a compatible target ViewModel, plus flush/guard callbacks. The user's input is parsed into structured criteria; fixed criteria are ANDed with the user expression. This is independent of the trusted authorization policy which further restricts actual repository execution. A UI fixed criterion is a useful business filter, not an access rule.

A preview is read-only and separate from the loaded editor query. Selecting a result returns detached selected rows; Apply loads a compatible clean target with the query after the required guard. Do not confuse these operations, even when both are exposed in a modal form. Selection positions refer to the current authorized preview; a stale selection or changed query must be rejected. A selection made in a detail pane of a master/detail page should not reload the detail's scope directly, because the coordinator owns that relationship.

## User workflows

1. Open Find on the standard DataNavigator or a specific application command. Define the allowed fields and fixed scope.
2. Enter rules in the query grid or nested builder, choose operators and values, and run Search. Invalid conversion or invalid field/operator combinations must produce validation feedback, not raw database errors.
3. Examine the preview. Change criteria or ordering as needed. Limit the result to a reasonable size; report output is not an unlimited export API.
4. Either apply the verified query to the clean target, accept the chosen record(s) as a lookup, or close/cancel. Cancel is non-mutating.
5. On return, preserve the original editor's ownership rules. For master search, refresh the dependent scope via the coordinator. For lookup adoption, stage the permitted field mapping and ask the user to Save normally.

The QBE grid and expression builder provide different interaction modes with the same typed core. Grid presets may be persisted and reloaded as supported JSON rules; don't persist arbitrary SQL from a form. Presets must be validated against the current registered fields and operators each time. Treat saved criteria as untrusted input, not a saved authorization grant. Export only the currently authorized preview rows and handle reports/exports according to the host's data-handling policy.

## Detailed portable QBE field and rule contract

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

## Approving custom SQL

Some read requirements are projections on joins or aggregates rather than single entity queries. Build the base SQL at a trusted boundary with named typed parameters. Define a typed projection with an explicit unique ordering, then compose only registered structured filters into that projection. SQL dialect behavior, query aliasing and ordering still have to be tested on the intended provider. If authorization is enabled, register the final exact trusted instance for the projection and identity; approval of a base query is not approval of any composed derivative.

Never give untrusted clients a text box for arbitrary database SQL, even if the API is described as read-only. Read-only SQL validation is not a general sandbox, and read operations can still expose restricted data. Use the database's own restricted credentials, appropriate views/permissions and application authorization defense in depth. SQL-backed ViewModel load is read-only; Reload retains its query context. Explicitly exit the projection context using a normal entity load when editing is intended.

## Test cases for query features

Use a fixture with duplicate sort values, nulls, strings containing wildcard characters, physical column aliases and a composite key. Compare first/next pages with the expected qualified result set; verify literal string searches do not unexpectedly act like wildcards. Exercise AND across mandatory scope and user OR, nested groups, typed IN/range, empty and invalid values, and deterministic sorting. Change the scope after a preview and verify stale selections are rejected. Test the same projection definition and parameterization with both engine implementations as well as approved-query rejection in protected mode. Performance tests should use the actual target provider, data shape and indexes, not a synthetic empty database.
