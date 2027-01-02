# QBEReport, report catalogs and output

## Report architecture and application responsibilities

A report is a read operation selected by a user, not a second editing path. A report definition describes a name/caption, trusted template or renderer identifier, primary named dataset, optional additional datasets, sorts, parameters and a renderer. The QBE criterion definition determines allowed fields and typed input operators; the report session queries the authorized repository. Renderers receive typed read snapshots and the desired format; presenters translate results to an appropriate viewer or download/file action. Each of these responsibilities can be tested independently.

```text
Report catalog -> selected report -> QBE query definition
                                          |
                           primary repository read
                         + additional named datasets
                                          |
                                 report renderer
                                          |
                       PDF / HTML / supported formats
                                          |
                               platform presenter
```

The catalog can register distinct report types and criteria. Use a fresh session for each independent interactive report when simultaneous openings are allowed. The primary dataset is filtered/sorted; secondary datasets execute their own trusted queries. They are read sequentially, not one transactional snapshot. If the business requires a consistent point-in-time reporting snapshot, implement and validate an explicit reporting strategy in the application and database rather than assuming ordinary sequential reads provide it.

The report view does not automatically save dirty UI data. Report scope can intentionally be derived from the loaded editor query, as in PasseroDemo, but is still subject to the same trusted repository authorization. When using screen-specific fixed criteria, do not treat them as a substitute for policy. Query presets and sorting should be reproducible; keep template data source names aligned with actual primary/additional names. Do not execute user-supplied untrusted RDL/FRX templates or allow users externally to choose an arbitrary file path.

## Choosing a renderer and presenter

Use the default portable HTML table renderer in PasseroDemo for an engine-independent example. It HTML-encodes values and supports HTML preview/export. For an RDLC/RDL report, integrate the separately maintained ReportViewerCore-NT based on the pinned version and build options in the reporting workflows. Wisej can present web HTML or PDF; WinForms-NT uses the native report viewer for the optional RDL path rather than an unrelated PDF converter. Do not assume every engine exports every format; consult the renderer's advertised formats. Keep the presenter concerned with delivering an output and interactions, not requerying an untrusted dataset.

## Detailed report construction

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
preview/printing and export delivery for the host (browser or desktop). On Wisej.NET use the included WisejReportPresenter for PDF or HTML preview and browser download. For SSRS WinForms-NT use the native ReportViewer presenter below. For non-SSRS FRX, the existing generic browser presenter supports HTML, and desktop file export.
## NT-only report engines and native presentation

Both RDL adapters use a single pinned checkout of [ReportViewerCore-NT](https://github.com/gdelgiovine/ReportViewerCore-NT)
(see the exact current checkout pin in the report CI workflow). No ReportViewerCore.NETCore
non-NT package, Aspose, separate PDFium viewer or FastReport PdfSimple package.

- Wisej: reference `Passero.Framework.NT.Reports.Wisej`, construct
  `Passero.Framework.NT.Reports.SsrsReportRenderer` and `WisejReportPresenter`.
  PDF uses Wisej PdfViewer; HTML uses Wisej HtmlPanel as in FRReports.
  Linux defaults to web HTML5 preview; PDF is explicitly selectable and uses
  native SSRS generation only. Windows defaults to PDF.
- WinForms-NT: reference `Passero.Framework.NT.Reports.WinFormsNT`, construct
  its `SsrsReportRenderer` and `SsrsReportPresenter`. Native ReportViewer
  consumes the loaded dataset directly and owns report navigation/printing.
  No PDF intermediary or separate PDF viewer.
- Optional FRX adapter `Passero.Framework.NT.Reports` has HTML/MHTML and
  data exports, not PDF. An interactive FastReport Kestrel viewer is not included.
  Trusted templates only. The HTML preview does not run a PDF converter.
- Clone upstream next to the framework or specify
  `-p:ReportViewerCoreRoot=/path/to/ReportViewerCore-NT -p:TargetFrameworks=net10.0 -p:GeneratePackageOnBuild=false`.
  External report source projects are excluded from the normal solution/package
  build. No copied upstream code or redistributed binaries.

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
Optional immutable report parameters are passed to SSRS and scalar values to FastReport. ReportRenderRequest can veto before rendering; ReportAfterRender reports
success/failure. Cancellation is forwarded through data fetching, rendering
and presentation; the host must cooperate. Reports are read sequentially and
are not a transactional snapshot across datasets. No renderer or presenter
is owned by the framework. The catalog creates a distinct form per opening;
the host should supply fresh sessions if simultaneous reports are allowed.

## Compatibility boundaries

The shared report orchestration and editors are platform-neutral, and the same
repository tests run against both ORMs. SSRS and FastReport actual engine adapters are supplied as optional separate
projects, not dependencies of the Core or shared UI. The WFNT reference uses
a Kestrel/HtmlPanel FastReport web viewer and PDF fallback; that integration,
legacy free-text/date-token grammar and row-tag JSON import
are not ported yet. Presenter injection remains available for these paths.
Rendering is synchronous inside the engines, so cancellation is cooperative
at boundaries. Engine packages, drawing/font availability and UI runtime
must be tested on each intended target; no AOT or WASM renderer certification.
This is not binary compatibility with
the old ReportManager. The F11 typed operators replace legacy text grammar.
Report templates and per-platform viewers require separate runtime validation.
The transport tests exercise datasets and lifecycle with test bytes, not
PDF/Office fidelity. Current PasseroDemo/Pubs runtime smokes cover documented scenarios; visual designer and general template/print fidelity remain unverified.

## Non-Windows report rendering and verification

The optional source pin includes managed RichText layout shared by both RDL implementations and native WinForms viewer. Enable the documented ReportViewerCore.NT.ManagedTextLayout AppContext switch before report creation off Windows, as the real demo hosts do. The managed path uses NT drawing/text layout and vector PDF generation, not an unrelated third-party PDF fallback. Earlier usp10.dll diagnostic failures were associated with older source pins; the supported managed subset passed on the updated upstream and current report integration tests.

Test horizontal Latin text and required font availability, accented data, page layout, totals and multiple pages with actual templates. The managed backend has documented boundaries for complex scripts, RTL, vertical text, search/navigation and full layout parity. Do not infer arbitrary font/print fidelity from a PDF signature or the fact that CSV/XLSX/HTML5 outputs passed. The supported runtime subset and expected output are exercised by the existing Pubs and PasseroDemo report integration tests. Physical printer output and general designer/template equivalence are not certified. Native AOT/WASM renderer support is not established by the ordinary Core deployment audit.

## A practical reporting workflow

Register a report under a stable name; configure its field list, primary dataset and default sorts. Open the dialog from the standard toolbar's host Print/Report action; specify default criteria and row limits consistent with business use. Preview the authorized rows, then explicitly render and present the chosen format. If the renderer rejects a format or data reading fails, show the error and keep the query definition rather than producing a misleading empty document. A ReportRenderRequest veto must stop rendering; ReportAfterRender represents actual result. Cancellation is cooperative at supported boundaries, especially inside synchronous native engines.

For a custom renderer implement IQbeReportRenderer with documented format advertisement and the typed dataset request. Do not change row contents or call arbitrary SQL from the renderer. Report output is a separate resource; host decides file names, storage, user consent, download and retention. Keep application-specific data handling restrictions in the composition/presenter layer. Test for special-character escaping and safe file handling, absence of disallowed fields, appropriate counts and template-specific visual fidelity.

## F22.1.7 — Reporting recipes

### R01 — Independent report scope and query

Use the report fixture's query definition and existing repository. The report is a separate operation rather than a write to the active editor.

[Original source at 0.31.0, lines 54–76](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/QbeReportTests.cs#L54-L76). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var definition = QbeQuery<Customer>.ForEntity(fixedQuery: new QuerySpec
{
    Criteria = Criterion.Between(nameof(Customer.Id), 911, 915)
});
var primary = new QbeSession<Customer>(definition, repository);
var secondary = new QbeSession<Customer>(definition, repository);
var secondaryQuery = definition.Build([new(nameof(Customer.Id), FilterOperator.Equal, "915")]);
var renderer = new Renderer();
var report = new QbeReport<Customer>("Sales", "Test report", "test.rdl", "Main", primary, renderer,
    [QbeReportDataSet.Create("Other", secondary, secondaryQuery)]);
using var cts = new CancellationTokenSource();
int before = 0, after = 0;
bool veto = false;
report.ReportRenderRequest += (_, e) => { before++; e.Cancel = veto; };
report.ReportAfterRender += (_, e) => { after++; Check(e.Success == (e.Error is null), "after event"); };
var query = definition.Build([new(nameof(Customer.Id), FilterOperator.Between, "911", "914")],
    sorts: [new(nameof(Customer.Name)), new(nameof(Customer.Id), true)]);
var result = await report.RenderAsync(query, QbeReportFormat.Pdf);
Check(result.Bytes.Length == 3 && result.Request.Template == "test.rdl" &&
    ((IReadOnlyList<Customer>)result.Request.DataSets["Main"].Rows).Select(c => c.Id)
        .SequenceEqual(new[] { 912, 911, 913, 914 }) &&
    ((IReadOnlyList<Customer>)result.Request.DataSets["Other"].Rows).Single().Id == 915,
    "primary filter, multi-column sort, independent secondary");
```

**Expected outcome:** The fixture checks the report query and independent data scope.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### R02 — Render lifecycle, veto and cancellation

This is a lifecycle unit fixture with a test renderer and presenter; its dummy byte payload is not a real PDF. For actual PDF output use the Pubs demo, platform reporting adapter and renderer in the repository.

[Original source at 0.31.0, lines 77–99](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/QbeReportTests.cs#L77-L99). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var export = await report.RenderAsync(query, QbeReportFormat.Excel);
Check(export.Request.Format == QbeReportFormat.Excel && before == 2 && after == 2, "export and lifecycle");
veto = true;
await Expect<OperationCanceledException>(() => report.RenderAsync(query, QbeReportFormat.Pdf));
Check(renderer.Calls == 2 && !report.IsBusy, "veto prevents render and releases state");
veto = false;
renderer.Fail = true;
await Expect<InvalidOperationException>(() => report.RenderAsync(query, QbeReportFormat.Pdf));
Check(!report.IsBusy, "render failure releases state");
cts.Cancel();
await Expect<OperationCanceledException>(() => report.RenderAsync(query, QbeReportFormat.Pdf, cts.Token));
Check(!report.IsBusy && before == 4 && after == 5, "cancellation and event counts");
renderer.Fail = false;
int nativeCalls = 0;
var native = await report.PresentNativeAsync(query, QbeReportFormat.Pdf, (request, token) =>
{
    token.ThrowIfCancellationRequested();
    nativeCalls++;
    Check(request.DataSets["Main"].Count == 4 && request.DataSets["Other"].Count == 1, "native snapshot");
    return Task.CompletedTask;
});
Check(native.Name == "Sales" && nativeCalls == 1 && renderer.Calls == 3 && before == 5 && after == 6,
    "native viewer does not render an intermediate PDF");
```

**Expected outcome:** The fixture exercises cancellation, veto and report presentation with its synthetic renderer.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### From report definition to production PDF

1. Restrict the query to the authorized rows and projection before rendering.
2. Select a real report definition and supported renderer for the host, with parameters validated at the application boundary.
3. Preview independently from a dirty editor. Handle cancellation and renderer failure without changing the editor.
4. Present on the target UI platform; keep the renderer and viewer as separate concerns.
5. Check a multi-page Pubs dataset against expected rows, page count, fonts and layout on the target OS; the mock lifecycle fixture does not establish visual fidelity. See the [reporting phase](../F21.4.7-Reporting-Field-Policy-Responsive.md) and [final validation](../F21.4.9-Final-Validation.md).
