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
preview/printing and export delivery for the host (browser or desktop). On Wisej.NET use the included WisejReportPresenter for PDF or HTML preview and browser download. For SSRS WinForms-NT use the native ReportViewer presenter below. For non-SSRS FRX, the existing generic browser presenter supports HTML, and desktop file export.
## NT-only report engines and native presentation

Both RDL adapters use a single pinned checkout of [ReportViewerCore-NT](https://github.com/gdelgiovine/ReportViewerCore-NT)
(commit 0f23b029c8c5d284308767403a2c821a2e52b014, upstream PR #3,
including PR #1 cross-platform identity correction). No ReportViewerCore.NETCore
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
  data exports, not PDF. The interactive FastReport Kestrel viewer remains open.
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
PDF/Office fidelity. Designer and graphical interaction remain unverified.

## Verification and remaining native PDF work

F12 entity and projection scenarios run through existing SQLite and four LIVE DBMS
(Dapper and EF Core). The previous F12 code head passed all required jobs, but
the native PDF diagnostic failed on Linux with usp10.dll. The new source-build
workflow runs both RDL implementations on Linux, with mandatory CSV/XLSX/HTML5
and separate PDF diagnostic. Actual graphical UI/Designer and report image,
pagination, print and layout equivalence remain unverified.

Native PDF work belongs to ReportViewerCore-NT: replacing System.Drawing.Common
with SystemDrawing-NT is necessary but does not replace RichText Uniscribe/GDI
ScriptItemize/ScriptShape/ScriptPlace, font metrics and PDF embedding. Use
[upstream issue #2](https://github.com/gdelgiovine/ReportViewerCore-NT/issues/2).
RdlCore is an architectural reference only, no code imported. No external
PDF generation fallback. The PDF diagnostic remains a known failure until the
native port is implemented.

### NT-only verification (code commit 9c42c5c6)

- CI 52325893772, LIVE 52325891483 (4/4 DBMS), NuGet 52325891392, deployment/benchmarks 52325891362, RDL matrix 52325891311: **14/14 required jobs passed**.
- Linux NETCore and WinFormsNT: actual CSV/XLSX/HTML5 with injected rows passed; both project.assets.json dependency audits passed (no Aspose, PDFium, PdfSimple, iText, PdfSharp or non-NT ReportViewerCore package).
- Windows NETCore: native RDL PDF generated successfully (PDF signature checked; no visual comparison).
- Linux native PDF both adapters and actual headless native WinForms ReportViewer RenderComplete failed due to usp10.dll. No fallback or fake PDF. These explicit probes are non-blocking; the native renderer/viewer is not yet a certified Linux runtime.
- System.Drawing.Managed (IceTeaGroup/System.Drawing.Managed, MIT) contains managed OpenType text shaping and the public PdfPrintController with VectorPages. The shaping types are internal; a supported public adapter or upstream contribution is needed rather than reflection. The native PDF and viewer paths share the RichText layout bottleneck. ReportViewerCore-NT PR #3 adds a separate SystemDrawing-NT PDF primitive capability probe, not an RDL renderer: upstream commit 488754d1e61b90173f7fd3499d187ae7c46d9699, run 52326297282, 2/2 Windows and Linux PASS (two pages, VectorPages=true, PDF signature and EOF). The native port should use supported NT drawing/shaping and avoid unrelated PDF engines.

### Managed RichText update (ReportViewerCore-NT PR3)

The new source pin includes the opt-in managed RichText layout shared by both
RDL adapters and the native WinForms viewer. Enable before report creation with
`AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true)`.
The existing RDL paginator feeds the SystemDrawing-NT vector PDF controller;
there is no non-NT PDF engine or alternate format conversion. The Linux smoke
now requires this supported subset, including native viewer and PDF. Windows
legacy is unchanged by default and Wisej still defaults to HTML on Linux.
The previous usp10.dll results above refer to the earlier source pin.

Upstream real RDLC PDF and headless viewer passed on Windows/Linux in run
52328818923. Downloaded PDFs confirmed searchable data, accented text and
visually similar Windows managed/legacy layouts. The remaining limitations
are horizontal Latin LTR only, RTL/complex script/vertical text, search
highlight/caret, navigation metadata and full layout parity still open.
