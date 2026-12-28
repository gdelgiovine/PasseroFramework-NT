# F12 — QBEReport (0.25.0)

The legacy sources inspected at PasseroFramework.Dev commit
`a5c503dd691abfe39c8657aef15fb6ab5caee5e4` are
`Passero.Framework.FRReports/FRQBEReport.cs`, `FRReports.cs`,
`Passero.Framework.SSRSReports/SSRSQBEReport.cs` and `SSRSReports.cs`,
plus the Authors demo. They use a report catalog, default report, explicit
per-report filter columns, primary dataset (filtered and sorted), independently
loaded additional datasets, ordered ASC/DESC columns, rendering events/veto,
PDF preview and export in engine-specific formats, and saved grid criteria.

## Architecture and use

Both UI adapters compile the same QBEReport and QBEReportManager source.
QBEReport extends the F11 form rather than reimplementing its typed grid,
nested QueryBuilder, validation, parameterization, and custom SELECT composition.
There is no target ViewModel, write path, implicit save, or direct SQL creation.
A report is selected by name; each registration can use a different model type.

```csharp
var definition = QbeQuery<Customer>.ForEntity(
    fields: [QbeField<Customer>.Create(nameof(Customer.Id), c => c.Id),
             QbeField<Customer>.Create(nameof(Customer.Name), c => c.Name)]);
var primary = new QbeSession<Customer>(definition, customerRepository);
var report = new QbeReport<Customer>("Customers", "Customer listing",
    "Customers.rdl", "Customers", primary, renderer);
using var form = new QBEReport<Customer>(report, presenter);
form.SetSorts([new(nameof(Customer.Name)), new(nameof(Customer.Id))]);
form.SetFilter(nameof(Customer.Name), FilterOperator.StartsWith, "A");
form.ShowDialog();
```

`renderer` implements `IQbeReportRenderer`: it advertises available formats
and receives the template identifier, requested format and named typed row
snapshots. `presenter` implements `IQbeReportPresenter`: it handles PDF
preview/printing and export delivery for the host (browser or desktop).
Supply optional secondary datasets via `QbeReportDataSet.Create` using their
own F11 sessions and trusted queries; each can use a different row type/ORM.
For a custom SELECT, configure the primary session as in F11 with a projection
definition and trusted SqlQuerySpec, including its parameters and unique sort.
Use only trusted QuerySpecs from the associated definition; the report
repository's authorization policy remains authoritative.

The report form defaults to 500 primary rows (F11 range 1–1000), supports
multiple ordered sort fields, and exposes grid Save/Load events using the
portable F11 JSON rule format. Grid values are culture-specific; QueryBuilder
values are invariant. The default report can be opened via QBEReportManager.
ReportRenderRequest can veto before rendering; ReportAfterRender reports
success/failure. Cancellation is forwarded through data fetching, rendering
and presentation; the host must cooperate. Reports are read sequentially and
are not a transactional snapshot across datasets. No renderer or presenter
is owned by the framework. The catalog creates a distinct form per opening;
the host should supply fresh sessions if simultaneous reports are allowed.

## Compatibility boundaries

The shared report orchestration and editors are platform-neutral, and the same
repository tests run against both ORMs. Built-in SSRS LocalReport and FastReport
implementations, native PDF viewer/print integration, direct-format grid
export, legacy free-text/date-token filter grammar and legacy row-tag JSON
import are NOT included in this increment. Renderer/presenter integration is
explicitly host-provided; the legacy output formats are available only when
the supplied renderer implements them. This is not binary compatibility with
the old ReportManager. The F11 typed operators replace legacy text grammar.
Report templates and per-platform viewers require separate runtime validation.
The transport tests exercise datasets and lifecycle with test bytes, not
PDF/Office fidelity. Designer and graphical interaction remain unverified.

## Verification

F12 entity and projection scenarios are called by the existing QueryBuilder
test matrix, including SQLite and the four LIVE DBMS with Dapper and EF Core.
CI results are pending at the initial commit.
