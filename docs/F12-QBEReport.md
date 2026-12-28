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
preview/printing and export delivery for the host (browser or desktop). On Wisej.NET use the included WisejReportPresenter for PDF preview and browser download. For WinForms-NT, WinFormsNtReportPresenter adapts the WFNT WebContentHost PDF/HTML fallback and desktop SaveFileDialog; the form PreviewFormat can select HTML for FastReport. This is not the interactive FastReport Kestrel viewer.
For .NET hosts reference the optional `Passero.Framework.NT.Reports` project:
`FastReportRenderer` uses FastReport.OpenSource 2027.1.0 and
`SsrsReportRenderer` uses ReportViewerCore.NETCore 15.1.33. On WinForms-NT
reference `Passero.Framework.NT.Reports.WinFormsNT` and use its
`SsrsReportRenderer` and `SsrsReportPresenter` (ReportViewerCore.WinForms-NT
15.1.34, WinForms-NT preview.23). **The native adapter is opt-in and not in the default solution:** the first Linux CI restore returned NU1101 for ReportViewerCore.WinForms-NT. Use the source repository [ReportViewerCore-NT](https://github.com/gdelgiovine/ReportViewerCore-NT) pinned to commit 7cee5b59ac28c7fecd0bcca320a3e4d81eb29a0b (source ProjectReference; see the native project README). The dedicated Linux CI workflow checks out the external source outside the solution MSBuild hierarchy and builds against .NET 10 without packing or redistributing it. The latter shows a native RDL viewer from
the same loaded dataset snapshot and supports desktop export dialogs.
This follows the WinForms-NT port in
[gdelgiovine/PasseroFramework.WFNT](https://github.com/gdelgiovine/PasseroFramework.WFNT)
(master), specifically FRQBEReport, SSRSQBEReport, FRReports and SSRSReports.
FastReport schema injection sets both Table and Reference to preserve injected
rows and disables template connections. Use only trusted report files (FRX/RDL
may contain executable expressions and scripts). When a WinForms-NT host
consumes FastReport, isolate FastReport.Compat using the frcompat alias as in
the WFNT reference project to avoid duplicate System.Windows.Forms types.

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

## Verification

F12 entity and projection scenarios are called by the existing QueryBuilder
test matrix, including SQLite and the four LIVE DBMS with Dapper and EF Core.
Initial orchestration commit b63e655 passed Linux solution/regression and the four LIVE DBMS jobs. Engine integration commit e415135 initially failed restore (NU1101) for ReportViewerCore.WinForms-NT. Native adapter now references the external source repository with a dedicated Linux build workflow. FastReport data-format exports use the injected report schema (XLSX/CSV/XML/JSON); CSV neutralizes spreadsheet formulas in text. Source viewer build passed on aa58e4b. A dedicated smoke test renders the upstream RDLC sample to CSV and checks injected data. First CSV execution failed with PlatformNotSupportedException in upstream ProcessingContextForDataSets.WindowsIdentity.GetCurrent. The proposed fix is in [ReportViewerCore-NT PR #1](https://github.com/gdelgiovine/ReportViewerCore-NT/pull/1), now pinned in the workflow. CSV rendering passed at b0acb2b (run 52319506008). CSV and XLSX passed at 2f263fb (run 52319965676), but PDF failed on Linux due to usp10.dll in RichText.ScriptItemize. Track [ReportViewerCore-NT issue #2](https://github.com/gdelgiovine/ReportViewerCore-NT/issues/2). CSV/XLSX are mandatory; HTML/PDF layout diagnostics are separate and their failures are shown in the workflow summary, not treated as certification. Native viewer preview directly receives the prepared data and parameters, avoiding mandatory PDF rendering; graphical runtime still unverified. At d4e0a9f the solution, NuGet, four LIVE DBMS and native CSV/XLSX/HTML5 passed; native PDF remains failing on Linux.

## Optional PDF paths (not native RDL print equivalence)

- `Passero.Framework.NT.Reports.PdfViewer.WinFormsNT`: `PdfViewerReportPresenter`
  uses [IceTeaGroup WinForms-NT.PdfViewer](https://github.com/IceTeaGroup/WinForms-NT.PdfViewer)
  (PDFium), opens the generated PDF bytes in memory, disables editing and delegates
  non-PDF output and export to the original presenter. No PDF engine dependencies
  are introduced into the base WinForms-NT project. The preview.1 NuGet binary
  references a different System.Windows.Forms assembly identity from WinForms-NT
  preview.23 (CS0012). Build from the pinned MIT source
  e38bb1db5bcc0236986d7766f6d31c0f95304004 and recursive core submodule
  5be71980eda084c02dd730219aa366b4bd134e85 using
  `-p:PdfViewerRoot=/path/to/WinForms-NT.PdfViewer -p:WinFormsNTVersion=1.0.0-preview.23`.
  No baseline dependency upgrade is attempted.
- `Passero.Framework.NT.Reports.AsposePdf`: `HtmlPdfReportRenderer` decorates
  either SSRS engine. Select it explicitly when HTML layout is acceptable;
  it renders HTML5 through the same dataset snapshot and converts the bytes to
  PDF with [Aspose.PDF.FOSS](https://github.com/aspose-pdf-foss/Aspose.PDF-FOSS-for-.NET)
  26.12.0 (MIT). Other formats are delegated unchanged. Only trusted application
  templates are supported; external resources are disabled and images/other resources
  that are not embedded can be omitted. This is not a silent fallback and does
  not claim exact RDL pagination, headers, fonts, or graphic fidelity.
  Use the original SSRS renderer when native print fidelity is mandatory.
- The separate PDF workflow checks real RDLC data in generated searchable PDF and
  PDFium headless open. It does not certify multi-page layout or real graphical UI. The real RDLC HTML5-to-PDF probe passed on 1ac29bd (run 52322321161).
- `NicFT/RdlCore` describes a cross-platform port using SkiaSharp/HarfBuzz,
  with font fallback, image metadata and glyph advances normalized to PDF
  1000-units-per-em. Its README expressly identifies the fork as an internal
  tool, not a public open-source project; no code from it is imported.
  ReportViewerCore-NT Common already references IceTeaGroup.SystemDrawing-NT 4.2.1-beta.10. The native port should retain System.Drawing-NT
  and isolate shaping/measurement from Win32 Uniscribe. Port font resolution,
  complex-script shaping, cluster mappings, glyph advances, PDF font embedding,
  and hard-page layout together; do not substitute approximate MeasureString
  for glyph shaping. Test Latin, accents, RTL/Bidi, ligatures, CJK, embedded
  fonts/images, repeated page headers, page breaks and compare Windows/Linux
  geometry and extracted text before enabling native PDF by default.

**Verified code head 874f6fe4e4941062a0798a446e1e204c7aa3b235:** 14/14 required Linux jobs passed; solution 52322857453, LIVE 52322857381 (SQL Server, Oracle, MySQL, PostgreSQL, Dapper and EF Core), packages 52322857352, deployment/benchmarks 52322857261, native viewer 52322857259, optional PDF 52322857361. Native CSV/XLSX/HTML5 and both optional PDF smoke jobs passed. Native PDF layout diagnostic still failed with usp10.dll; not certified. Headless PDFium smoke checks opening one PDF page, not visual fidelity. The Aspose test checks data preservation via searchable text on a real RDLC fixture, not exact pagination.
