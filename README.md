# PasseroFramework-NT

C# / .NET 10 **Model–View–ViewModel (MVVM) framework** for data-driven business applications, inspired by PasseroFramework and PasseroFramework.Dev. PasseroFramework-NT is a new, modular architecture rather than a binary-compatible port of the original framework.

**License:** [MIT](LICENSE).

## F22.1.12 — Wisej.NET development and designer fix (0.31.0)

[Development and designer guide](docs/F22.1.12-Wisej-Development-Designer.md): six visual projects use portable-first `net10.0;net10.0-windows` for Visual Studio/design-time and single portable `net10.0` for normal CLI. Three loopback Project profiles set both hosting environment variables to Development only for local launch; no production or licensing change. Windows designer builds copy local dependencies and retain physical form metadata. Three local Python regression tests passed on a partial checkout; real MSBuild evaluation and full CI pending. Interactive Visual Studio designer and developer-license acceptance still require validation. No package or runtime API changes.

## F22.1.11 — Provider-independent AI development context (0.31.0)

Start with the [provider-independent AI development protocol](docs/AI-DEVELOPMENT-PROTOCOL.md) and [repository instructions](AGENTS.md), [development context](docs/DEVELOPMENT-CONTEXT.md), [architecture decisions](docs/ARCHITECTURE-DECISIONS.md) and [handoff](docs/HANDOFF.md). ChatGPT/Codex and Visual Studio Copilot can resume the same phase from GitHub without carrying chat history; scoped Copilot instructions and reusable prompts are under `.github/`. The shared policy is equality-tested; future instruction-only edits use the existing docs CI mode, while changes to CI tooling retain full PR validation. Runtime, APIs and package versions remain unchanged. Three focused Python tests passed locally (shared policy, prompt metadata, CI path classification); all 55 relative link occurrences in the new context documents resolve in the proposed Git tree. Full PR #64 [quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53325898346) passed 46/46 jobs for `8737133`, including Linux, Windows, macOS, both ORM engines, live databases, package/deployment, UI, AOT and MD/PDF/CHM. This documentation-only evidence update requires validation of the new PR HEAD. Interactive Visual Studio Copilot testing remains unperformed. Merge requires explicit approval and successful current-head checks; F22.2 remains outside scope.

F22.1.10: [PR #63 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53288210588) and [post-merge main](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53289458059) succeeded; [manual snapshot](docs/ManualSnapshot.md) published in `aa9072d`.

## F22.1 — Consolidated developer manual (0.31.0)

For new applications, prefer the existing `ExecutionResult` / `ExecutionResult<T>` APIs. See [result-first recipes](docs/F21.3.4-Unified-Execution-Result.md#f22110--result-first-application-recipes) for warning, cancellation, optimistic concurrency and reconciliation; existing throwing APIs remain supported.

The [developer manual](docs/Documentation.md) includes expanded architecture, API contracts and source-backed recipes across Dapper, EF Core, Hybrid, Pubs/PasseroDemo, Wisej.NET 4.1, WinForms-NT, RAD, security, reporting, barcode, migration and deployment. Start with the [complete practical MVVM workbook](docs/manual/10-Practical-MVVM-Guide.md), consult the [API reference](docs/F21.3-API-reference.md), and follow the [example index](docs/Documentation.md#f221--source-backed-example-index). The existing documentation workflow exports Markdown, PDF and CHM. Runtime, package version, dependencies and the [F21.4.9 acceptance boundaries](docs/F21.4.9-Final-Validation.md) remain unchanged.

Validated at `9f6f754`: [PR #62 docs-only quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53281910626) passed all six executed jobs (12 intentional skips), including Linux, Windows, macOS, MD/PDF/CHM export, PDF content validation and artifact upload.

## F21.4.9 — Final validation (0.31.0)

The post-PR #60 runtime tree is identical to the validated PR head. The [full CI quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53189249334)
passed 46/46 jobs (all pages inspected); [post-merge main](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53194423342) passed 19/19
executed jobs, with seven intentional suite skips. Both ORM engines, five DBMS,
three OS builds, UI/runtime, benchmark/allocation, Core AOT and the three NuGet
distributions were checked. NuGet audit reported zero vulnerability findings
over 34 projects; two missing license metadata entries require review.
See [final validation and RC admission](docs/F21.4.9-Final-Validation.md) for all 35 DEV
capability decisions, the nine phase assessments and manual acceptance checklist.
Interactive designers, physical scanners, actual external IdPs, report fidelity,
full WinForms-NT UI browser AOT and release-scope/license acceptance are not
certified by CI. This baseline remains 0.31.0; no RC version/tag or package publication.

## F21.4.8.8 — SerialBarcodeReader Desktop RAD (0.31.0)

The optional WinForms-NT serial barcode component supports design-time port and line settings,
asynchronous connection/event lifecycle and process-wide exclusive port reservations. The Wisej/browser
transport retains Web Serial security and adds same-page port-object reservations.
[Desktop RAD guide](docs/F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md). Full PR #60 CI: 46/46 jobs successful; physical/designer acceptance pending.

## F21.4.8.7 — Residual DEV parity (0.31.0)

Differential audit against the unchanged DEV source inventory and post-PR #58 NT.
Adds DEV string-list/code-sequence utilities, descriptive business hierarchy,
typed native tree/choice/centering utilities, GDGTextBox using existing restrictive
RAD binding, and session-local QBE operator captions. No new package, global ACL
or repository behavior. See [F21.4.8.7](docs/F21.4.8.7-Residual-DEV-Parity.md) for the capability register,
intentional alternatives and remaining optional integrations. Validated at `0cfd080`: [PR #59 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53185391618) completed successfully (30/30 jobs inspected), including Linux, Windows, macOS, Core/UI regression and packaging. Interactive
visual/designer acceptance separate.

## F21.4.8.6 — TextBoxFramed (0.31.0)

DEV-compatible native text editor with configurable character separators,
grouping, automatic width, RAD binding and designer metadata for Wisej.NET 4.1
and WinForms-NT. See [TextBoxFramed](docs/F21.4.8.6-TextBoxFramed.md).
Both platform binding suites cover native editor properties, designer metadata,
layout geometry and binding/policy regression. The initial [PR #58 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53127205467)
failed at Wisej namespace resolution (CS0234); corrected with `global::Wisej.Base`.
The subsequent [run 53128761943](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53128761943) passed the TextBoxFramed and F09 markers but hung in the WinForms-NT binding smoke; the console fixture now uses the F18 headless owner-thread pump, explicit progress markers and bounded execution (5-minute fixture / 10-minute CI step timeout on all three platforms). Validated at `80daae0`: [PR #58 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53135015882) completed successfully; 30/30 jobs inspected, including full builds and Wisej/WinForms-NT binding/navigator smoke on Linux, Windows and macOS. Linux logs confirm F10 cancellation completes, F10.1 follow-up passes and the owner-thread message pump passes. Visual/theme/DPI and interactive designer acceptance remain pending.

## F21.4.8.5 — Host authentication and authorization (0.31.0)

DEV-first port of local authentication, JSON identities and ACLs with deny precedence,
user/role/group administration, PBKDF2 credential storage, revocable sessions,
ASP.NET Core cookies, JWT and OIDC, separate REST and Wisej JWT URL flows,
optional Wisej.NET / WinForms-NT login and administration forms. F16 still
enforces explicit row/field grants. Optional modules only, with no change to
the three default distributions or DEV.
[Integration guide](docs/F21.4.8.5-Host-Authentication.md). Validated at `1f5cc08`: [PR #57 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53123488317) passed (30/30 jobs inspected), including Linux, macOS and Windows builds, Dapper and EF Core local regression (DEV ACL/authentication and signed JWT), optional UI builds, Native AOT/WASM checks, NuGet advisory audit and external package consumers. Fixed transitive Microsoft.Bcl.Cryptography to 10.0.16. External Microsoft/Google login, interactive authentication/admin UI and distributed identity storage are not certified.

## F21.4.8.1 — Barcode Reader and GS1 (0.31.0)

Optional reader modules: native Wisej.NET 4.1 BarcodeReader bridge and
WinForms-NT managed image/frame decoder, keyboard-wedge input and GS1/AIM
interpretation. DEV-style client Web Serial scanner, desktop System.IO.Ports
and a shared WebAssembly JS interop transport. No changes to the three
default distributions or Core.
WinForms-NT camera acquisition providers remain host-owned; no hardware
or browser certification. [Reader guide](docs/F21.4.8.1-Barcode-Reader.md).
CI validation pending.

## F21.4.7 — Reporting, UI security and responsive controls (0.31.0)

Session-scoped report output and catalog policies, opt-in RAD field presentation
restrictions, and native responsive field layout for WinForms-NT and Wisej.NET 4.1.
Database authorization remains authoritative; no new dependencies. See
[F21.4.7](docs/F21.4.7-Reporting-Field-Policy-Responsive.md) for APIs, security
boundaries and limitations. Authentication/administration and the optional
TextBoxFramed port are not included.

## F21.4.6 — Form scaffolding and code generation (0.31.0)

Metadata-driven previewable source generation for WinForms-NT and Wisej.NET
4.1: Form, Designer, ViewModel, repository factory and project metadata.
Session-owned runtime editors reuse RAD binding, navigator, validation and
committed-row selection. Existing files are never overwritten. Both demo
projects compile the generated Store editor; runtime smoke covers CRUD and
read-only permission. No new dependencies or package changes. See
[F21.4.6](docs/F21.4.6-Scaffolding.md) for generation examples and limits.
No VSIX integration or interactive designer certification.
Local SDK 10.0.405: Release Core/test and both UI host builds succeeded;
default and forced-reflection Core/ORM suites each reported 86 PASS messages,
WinForms-NT demo smoke passed all six Dapper/EF/Hybrid editor/reader combinations,
CI classifier/gate 7/7. Wisej browser test could not run locally (Chromium
unavailable and Playwright download blocked). [PR #54 validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53010519809): all 14 suites and 46/46 jobs passed at `d599dff`, including Linux, macOS, Windows, Dapper, EF Core, Hybrid, live server databases, packages and documentation. Generated Store browser smoke passed on Windows and Linux (Dapper editor, EF reader and Hybrid editor); the Wisej Windows designer target compiled. Interactive visual designer opening/editing remains unverified.

## F21.4.5 — Library functions and DB schema tools (0.31.0)

Portable scalar conversion, typed lookup choices, metadata-driven DataTable and
streaming CSV export, bounded file reads and atomic unique file creation.
Create-only schema/table planning for SQL Server, Oracle, MySQL, PostgreSQL and
SQLite; explicit independently authorized administration with cancellation,
connection probes and conservative DDL outcome handling. No automatic migration,
destructive DDL or new dependencies. See
[F21.4.5](docs/F21.4.5-Library-Schema-Tools.md) for examples and provider limits.
Local .NET SDK 10.0.405: Release build succeeded (no errors, existing
PASSERO001 fallback warning); Core/ORM SQLite regressions passed in both default
and forced reflection modes (85 PASS messages each), CI classifier/gate 7/7.
[PR #53 validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53005824180): all 14 suites and 46/46 jobs passed at `2fe75b7`, including Linux, macOS, Windows, Dapper, EF Core, Hybrid, live server databases, packages and documentation.
Interactive designer certification and full browser WASM AOT remain excluded.

## F21.4.4 — DataNavigator, QBE and UI utilities (0.31.0)

Shared configurable navigator button layout, captions, compact mode, explicit
F-key routing, guarded custom host actions and scoped awaited command hooks.
Bound grid/repeater selection checks actual row identity and revision; editable
cell traversal skips unavailable cells. QBE supports opt-in work-date tokens,
uppercase code fields and culture-aware typed parsing without raw SQL.
See [F21.4.4](docs/F21.4.4-Navigator-QBE-UI.md).
No package or dependency changes. Local .NET SDK 10.0.405: Core, both UI binding
projects and default Core/ORM SQLite regressions passed; CI classifier/gate
7/7. Initial parallel local solution build returned exit 1 without compiler
diagnostics; targeted serial builds succeeded. [PR #52 validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52998531949): all 14 suites and 46/46 jobs passed at `0146c50`, including Linux, macOS, Windows, Dapper, EF Core, Hybrid and documentation.
Interactive designer certification and full browser WASM AOT remain excluded.

## F21.4.3 — DbLookUp controls (0.31.0)

Shared designable DbLookUpTextBox and DbLookUpTextBoxN for Wisej.NET 4.1
and WinForms-NT, with typed value/display lookup, optional dynamic repository,
search and clear tools, QBE picker revalidation, structured fixed criteria,
cancellation and explicit Model/DTO target mapping. See [F21.4.3](docs/F21.4.3-DbLookup-Controls.md).
No raw SQL, implicit writes or dependency changes. Local CI classifier/gate
tests passed 7/7; .NET SDK not available locally. [PR #51 validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52942882357): all 14 suites and 46/46 jobs passed at `e187f95`, including Linux, macOS, Windows, Dapper, EF Core, Hybrid and documentation.
Interactive designer certification and full browser WASM AOT remain excluded.

## F21.4.2 — RAD Binding and Model/DTO Mapping (0.31.0)

Metadata-driven staged editor binding, ModelComponent, explicit Model/DTO
projection and reverse mapping, and advisory field authorization for Dapper,
EF Core and Hybrid. Shared WinForms-NT/Wisej bindings support existing
designer Text/Checked bindings and opt-in tagged controls; Publisher/Author
demo editors use the new component. See [F21.4.2](docs/F21.4.2-RAD-Binding-Model-DTO.md).
No implicit persistence or dependency changes. Local CI classifier/gate tests
7/7; local SDK installation blocked by network access. [PR #50 validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52938748557): all 14 suites and 46/46 jobs passed at `35e5dcd`, including Linux, macOS, Windows, both ORMs and documentation. Interactive designer certification and full browser WASM AOT remain excluded.

## F21.4.1 — DEV-to-NT functional and RAD parity assessment (0.31.0)

The [source audit and prioritized gap register](docs/F21.4.1-Dev-NT-parity.md)
compares the fixed DEV master and NT main revisions after PR #48. All 320 DEV
and 156 NT C# files were hash-verified and indexed. The register identifies
35 capability areas, with the largest outstanding gaps in RAD binding,
specialized controls, reusable utilities, form scaffolding and remaining
PasseroDemo forms. These are source findings, not certified per-member runtime
equivalence; no production code or packages changed. Local CI classifier/gate
unit tests: 7/7 passed; [PR #49 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52936398884) passed.
Baseline and the full browser WASM AOT exclusion are unchanged.

## F21.3.6 — CI/CD Optimization and Test Deduplication (0.31.0)

One always-run [CI quality gate](.github/workflows/full-regression.yml) orchestrates
14 reusable suites. Full validation executes 46 jobs rather than 86,
retaining every test variant; platform-compatible UI builds and LIVE test
artifacts are reused. Markdown-only changes run Core and documentation; a
manual quality-gate dispatch always executes the full regression.
Baseline measured runner time: 8,265 seconds. Local .NET 10 tests: 82 PASS
in each of the normal and reflection-accessor runs; CI scope/gate tests 7/7,
workflow lint and shell syntax passed. [PR #48 validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52929767417):
46/46 jobs passed across all 14 suites (commit `12e7171`); runner time 5,193
seconds versus 8,265 seconds, a measured 37.17% reduction. See [CI optimization and coverage inventory](docs/F21.3.6-CI-Optimization.md).
Full browser WASM AOT remains excluded.

## F21.3.5 — QBEForm Result Modes and Target Mapping (0.31.0)

Seven Dev-compatible result modes, typed cross-model mapping, guarded query loads
and bound edits, asynchronous callbacks, and ExecutionResult completion shared
by both UI adapters. SQL modes use structured parameterized QuerySpec. Existing
QBE APIs and QBEReport remain compatible. See [QBE result modes](docs/F21.3.5-QBE-Result-Modes.md).
Local .NET 10 regression run: 82 PASS checks, including SQLite Dapper/EF and
both Hybrid routes; both UI runtime smoke projects compile. PR #47 implementation
commit [`8612d20`](https://github.com/gdelgiovine/PasseroFramework-NT/commit/8612d20f876122999552991965d1812793387ad2):
14/14 workflows and 86/86 jobs passed, including live databases, UI runtime,
NuGet consumers, deployment, and English MD/PDF/CHM generation. Mapped all-row
modes operate on the bounded preview; QuerySpec complexity limits apply.
Full browser WASM AOT remains excluded.

## F21.3.4 — Unified Execution Result (0.31.0)

Opt-in typed and untyped execution outcomes across repositories, ViewModels,
UnitOfWork and both UI adapters, preserving existing throwing APIs and
transaction semantics. See [Unified Execution Result](docs/F21.3.4-Unified-Execution-Result.md).

## F21.3.3 — Collection Editing and Shadow Tracking (0.31.0)

Opt-in collection editing distinguishes live working rows from committed originals,
supports staged insert/update/delete, row and whole-collection undo, and one atomic
mixed transaction with changed-column updates. The default single-record editor
is unchanged. Both UI adapters expose CollectionRowsBinding for editable grids.
See [collection editing guide](docs/F21.3.3-Collection-Editing.md). CI verification pending.

## F21.3.2 — NuGet Package Consolidation (0.31.0)

Three complete NuGet distributions: `Passero.Framework.NT` (headless), `Passero.Framework.NT.Wisej`, and `Passero.Framework.NT.WinFormsNT`. Each contains unchanged Core/Dapper/EF/Hybrid/DI assemblies and the metadata analyzer; the UI editions additionally contain their respective adapter. External providers and UI frameworks remain ordinary dependencies. Generate with `python3 scripts/pack-distributions.py artifacts/packages` and choose one direct reference per host. Avoid stale adapter-only 0.31.0 caches. See [distribution, source migration and verification](docs/F21.3.2-NuGet-consolidation.md).

## F21.3.1 — Hybrid ORM (0.31.0)

The opt-in [Hybrid ORM](docs/F21.3.1-Hybrid-ORM.md) module routes models to Dapper or EF Core inside one PasseroSession and supports an ordered, single-connection/transaction Unit of Work across both engines. Existing ORM assemblies and UI contracts are preserved; PasseroDemo exposes a Hybrid mode. The F21.3.1 baseline validated eight former module packages and mixed-engine tests on SQLite and four server databases. Validated at [`25fd3ed`](https://github.com/gdelgiovine/PasseroFramework-NT/commit/25fd3ed949f6c848db43585f8ad38b7253bd30ac): **13/13 workflows and 85/85 jobs passed**. The previously failing full browser AOT case was excluded from execution by the maintainer, not counted as passed. All five DBMS passed both transaction routing directions; all 30 PasseroDemo UI jobs and 12 LIVE demo jobs passed across standalone and Hybrid modes. See the [validation matrix](docs/F21.3.1-Hybrid-ORM.md#demonstration-and-verification).

**Developer manual and API reference (MD / PDF / CHM):** see [Architecture, application development, PasseroDemo, API catalog and reproducible exports](docs/Documentation.md).

Download the complete manual directly from the repository: [current Markdown, PDF and CHM files](docs/ManualSnapshot.md). Updated automatically after successful main-branch documentation validation.

## F21.3 — API documentation, examples and migration (0.31.0)

Start here:

- [Practical MVVM guide](docs/manual/10-Practical-MVVM-Guide.md) — ten hands-on lessons on Model, ViewModel, View, DataNavigator, binding, CRUD, master/detail, QBE and reporting.
- [Quickstart and runnable examples](docs/F21.3-Quickstart.md) — packages, two-ORM SQLite walkthrough, Wisej.NET and WinForms-NT PasseroDemo, optional reporting and deployment requirements.
- [API reference](docs/F21.3-API-reference.md) — model/repository, edit lifecycle, QBE, transactions, sessions, authorization and presentation contracts, with links to current source.
- [Migration from PasseroFramework.Dev](docs/F21.3-Migration.md) — phased conversion, single navigator/master-detail and functional acceptance checklist.

The new [executable walkthrough](samples/Passero.Framework.NT.Walkthrough/Program.cs) exercises generated metadata, CRUD, validation, shadow/undo, Unit of Work, atomic batch, keyset paging and scoped QBE. It is included in solution CI with Dapper and EF Core on Linux, Windows and macOS. [CI at `fb14251`](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52791283880): all six walkthrough executions passed with the expected PASS markers; 12/13 workflows and 71/72 jobs passed, including all Linux checks, both ORM live database matrices and all demo/reporting workflows. The only failure is the previously accepted full-browser AOT LLVM error in System.Drawing.Managed ([F21.2 deployment audit](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52791283896)); no regression or new waiver. No public API or package version changes.

## F21.2 — Native AOT, trimming and browser WebAssembly (0.31.0)

Deployment audit (0.31.0) extends generated-metadata tests with scoped QBE preview, selection, dirty-state rejection, apply and cancellation. The [deployment workflow](.github/workflows/f21-2-deployment.yml) validates isolated NuGet Core consumers with trimming and Native AOT on Linux, Windows and macOS, and a separately packaged WinForms-NT browser client in Chromium on Windows.

**Validated at `c40f724`** ([F21.2 Actions](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52747686615)): all nine pre-existing workflows passed; five of six F21.2 jobs passed (packaged Core trimming and Native AOT on all three platforms, analyzer audit, and interpreted browser). The interpreted Chromium test exercises actual WinForms-NT direct typed binding, DataNavigator CRUD and QBE session with an in-memory repository. The earlier [Windows browser run](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52743032198) recorded 59 successful WASM responses. The Linux Node Core WASM AOT regression also passed.

**Known limitation — browser AOT:** full WinForms-NT WebAssembly AOT publishing fails when Clang/LLVM 19.1.0 reads `System.Drawing.Managed.dll.bc` with .NET 10.0.16. Reproduced on Linux and Windows; disabling DWARF did not resolve it. The maintainer explicitly accepted this single failing job for F21.2 integration on 2026-12-30; beginning with F21.3.1 the owner requested removing only the full browser AOT case from the execution matrix until a later fix. The historical failures and diagnostic recipe remain documented. Full browser AOT is not certified, and the cause remains an open follow-up. No broader ORM, reporting or reflection-path AOT compatibility is implied. See [scope, diagnostics and acceptance criteria](docs/F21.2-Deployment.md).

## F19 — Pubs demonstration (0.29.0)

The shared [Pubs demonstration](docs/F19-Pubs-demo.md) provides real Wisej.NET and WinForms-NT hosts, with Dapper/EF Core, a three-level SQLite catalogue, CRUD, QBE, validation, and an optional report. Verified at `ceac73b`: all eight CI workflows passed, including [F19 Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52481308187) on Windows and Ubuntu 24.04 with both Dapper and EF Core, and F18 headless runtime. The original F19 report was not tested at that commit.

F19.1 (0.29.2) adds a separate report-enabled Pubs runtime matrix for both ORMs: scope and QBE criteria, typed values, HTML/PDF rendering and native preview. Existing report-free CI is retained. Integrated CI: nine workflows passed, including all ten report-enabled runtime jobs. See [F19 Pubs demo](docs/F19-Pubs-demo.md) and [roadmap to 1.0](docs/ROADMAP-1.0.md).

## F19.2.6 — PasseroDemo QBE, reporting and LIVE CRUD (0.31.0 development baseline)

Find and Print actions use the existing QBEForm/QBEReport on both designer-backed clients. Master searches apply to the existing VM; detail search selects a committed row within the coordinator's parent scope without replacing detail scope. Related Publisher, Author, Store and Title lookup buttons open single-selection QBE pickers; authorized edits use the current buffer, with sale-line title/price mapping restricted to New. Scoped, HTML-encoded tabular reports support preview/export; optional `EnableRdl=true` adds the titles RDLC report and native WinForms-NT / Wisej report presenters. Added automatic QBE selection/apply and report checks to demo smoke, RDL PDF rendering to the reporting matrix, and fresh live database jobs for both ORMs across all four non-SQLite providers. LIVE tests exercise the portable PasseroDemo application (not desktop/browser controls); the standalone UI hosts still create SQLite fixtures. Initial PR #38 commit `24bf2a9`: 57/66 jobs passed, eight failed and one was still running when inspected. Both default demo UI matrices passed (20/20). Report-enabled PasseroDemo failed on non-Windows (6 jobs) because the new host entry points omitted `ReportViewerCore.NT.ManagedTextLayout`; the existing Pubs report tests using the same pinned upstream revision passed. Enable the managed backend at PasseroDemo startup off Windows, as in Pubs. LIVE application jobs passed on 6/8 configurations; MySQL EF rejected `SslMode=None` (use existing LIVE suite's `Disabled` value) and PostgreSQL EF rejected an unspecified-kind atomic order date for `timestamp with time zone` (use UTC for atomic/rollback test inputs). Fix commit `f028945` passed 11/12 workflows and 65/66 jobs, including all 10 RDL jobs and both default demo matrices (20/20). Only MySQL EF failed (7/8 LIVE jobs passed): `GetByte` cannot read the `SMALLINT` column `titleauthor.au_ord`. Correct all four MySQL fixture columns mapped to C# byte/byte? (`au_ord`, `min_lvl`, `max_lvl`, `job_lvl`) to `TINYINT UNSIGNED`, preserving nullable constraints, seed values and the other signed short columns. Final validation on code commit `56873f8`: all 12 workflows and 66/66 jobs passed, including [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52731995475) (3/3 operating systems), [PasseroDemo LIVE schema and CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52731995478) (8/8 DBMS/ORM combinations), [Wisej CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52731995605) (8/8), [WinForms-NT CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52731995457) (12/12) and [Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52731995646) (10/10). No upstream revision or package version change. No SDK or visual designer available locally. See [F19.2.6 implementation](docs/F19.2.6-PasseroDemo-QBE-Reporting.md). No version or package dependency changes; F21.2 not started.

## F19.2.5 — PasseroDemo Master/Detail (0.31.0 development baseline)

Independent designer-backed Titles/Authors, Titles/Royalties and Sales Orders forms on Wisej.NET and WinForms-NT. One DataNavigator per form, master initially active, focus/selector activation, separate native edit and committed-row BindingSources, awaited scoped detail refresh, stale-detail hiding, dirty/conversion guards, inherited foreign keys, composite keys and exact Publisher/Author/Store/Title lookups (sale-line title/price mapping). Sales includes explicit atomic duplication of the selected order and line via session UnitOfWork. Shared multi-VM navigator adds an optional awaited follow-up without changing persistence outcomes. Expanded both existing demo runtime CI matrices and portable rollback tests. PR #37 code commit `5c51947`: 10/12 workflows and 42/62 jobs passed; all 20 new demo matrix jobs failed on `TitleAuthorsForm` closure after reaching the close step. Fixed teardown order so native controls are detached before the navigator resets the typed BindingSource; existing end-to-end close assertions retained. CI validation on fix commit `dce0542`: all 12 workflows and 62/62 jobs passed, including [Wisej CRUD and Master/Detail](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52722294092) (8/8), [WinForms-NT CRUD and Master/Detail](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52722294135) (12/12), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52722294217) (3/3), and [PasseroDemo LIVE schema validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52722294169) (4/4). See [F19.2.5 implementation](docs/F19.2.5-PasseroDemo-MasterDetail.md). Interactive visual designers and non-SQLite demo CRUD remain unverified. No version or package dependency changes; F19.2.6/F21.2 not started.

## F19.2.4 — PasseroDemo simple CRUD (0.31.0 development baseline)

Independent Wisej.NET and WinForms-NT Publisher and Author designer-backed forms with all persisted fields, native BindingSource editing, the existing DataNavigatorBar, validation and committed-grid separation. Both launchers use disposable SQLite fixtures and Dapper or EF Core. Added Wisej browser and WinForms-NT headless runtime matrices for both ORMs and reader/editor roles, plus Wisej Windows design-target compilation. See [F19.2.4 implementation and current limitations](docs/F19.2.4-PasseroDemo-CRUD.md). Initial PR #36 commit `2c9fb45`: ten existing workflows passed; [Wisej CRUD run](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52582180752) failed at Publisher editor closure after passing Publisher smoke in all eight jobs. Corrected editor closure; PR #36 code commit `32fe643` passed all 12 workflows and 62/62 jobs, including [Wisej CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52592540963) (8/8 browser jobs), [WinForms-NT CRUD](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52592541068) (12/12 headless jobs), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52592540943) (3/3 operating systems), and [PasseroDemo LIVE schema validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52592540962) (4/4 DBMS). Both new CRUD matrices exercised Publishers and Authors, Dapper and EF Core, editor/reader policies, and closure. Layouts authored directly with user approval for WinForms-NT; interactive designer verification unavailable. Existing Pubs regression hosts unchanged; no version change and no F19.2.5/F21.2 work.

## F19.2.3 — Shared PasseroDemo application (0.31.0 development baseline)

Portable annotated models for twelve Dev-inspired Pubs tables, session-owned CRUD and specialized sales VM, explicit master/detail coordination, exact lookups and staged sale-line mapping. Separate disposable SQLite fixtures for both ORMs and fresh-schema scripts for four additional database providers. Existing Pubs regression hosts remain untouched. See [F19.2.3 scope, schema differences and tests](docs/F19.2.3-PasseroDemo-application.md). SQLite script and foreign-key check passed locally. PR #35 commit `0d84ca4` passed all ten CI workflows (42 jobs), including [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52577752959) and [PasseroDemo LIVE schema validation](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52577753119) on SQL Server 2022, Oracle Free 23, MySQL 8.4 and PostgreSQL 16: execution of each original script, all twelve seed table row counts and cleanup passed. The new non-SQLite schemas have not yet been validated through PasseroDemo CRUD with both ORMs; F19.2.4 adds and validates SQLite CRUD UI integration; interactive designer verification remains pending. F21.2 not started.

## F19.2.2 — MVVM contract consolidation (0.31.0 development baseline)

Additive portable contracts for exact record lookup, explicit single/multiple QBE row selection, staged multi-member edit mapping, committed-key master/detail coordination with stale/dirty guards and staged New foreign-key initialization, and session-owned specialized ViewModels. Existing QBE apply, standard CRUD, both ORMs, Pubs fixtures and multi-ViewModel DataNavigator are retained. The non-generic toolbar's runtime-only properties are hidden from designer serialization. See [F19.2.2 contracts, tests and remaining integration](docs/F19.2.2-MVVM-contracts.md). PR #34 passed all nine workflows (38 jobs); four push workflows reported on merge commit 54d6f07 also passed. Actual designer/runtime integration of new contracts remains pending. No version or package dependency changes, no Dev changes.

## F19.2.1 — MVVM and PasseroDemo audit (0.31.0)

The [source audit and functional gap register](docs/F19.2.1-MVVM-PasseroDemo-Audit.md) establishes PasseroFramework.Dev's PasseroDemo as the functional/RAD reference for the future official NT demonstration on Wisej.NET 4.1 and WinForms-NT. Preserve the portable Core, edit isolation, existing Pubs regression hosts and both ORMs. Priorities include designer-friendly binding, shared multi-ViewModel navigation, portable master/detail coordination, lookup and QBE selected-result mapping. Documentation-only; no runtime, package or version changes. Documentation-only audit; actual interactive designer validation remains pending.

## Purpose

PasseroFramework-NT is designed to let developers build and modernize business applications while keeping the Model and ViewModel independent of the presentation technology, ORM and database provider.

Its main objectives are to:

- Reuse the same application logic, models, validation and data-access contracts across different user interfaces.
- Support **Wisej.NET** and **IceTeaGroup WinForms-NT** through separate UI adapters, sharing their common Windows Forms-style object model where appropriate.
- Make Dapper and Entity Framework Core interchangeable at the repository boundary, without changing application ViewModels.
- Reduce repetitive code for data-bound CRUD applications: navigation, edit buffers, undo, validation, querying, transactions and master/detail operations.
- Provide a foundation for modernization from existing PasseroFramework applications while retaining a familiar programming model and standard .NET annotations.
- Keep the framework testable outside the UI and progressively improve trimming, Native AOT, WebAssembly and performance readiness.

## Architectural overview

```mermaid
flowchart TD
    W[Wisej.NET UI]
    N[WinForms-NT UI]
    H[Headless applications and tests]
    W --> A[Platform-specific UI adapter]
    N --> B[Platform-specific UI adapter]
    A --> V[Core: Model and ViewModel]
    B --> V
    H --> V
    V --> R[Typed repository and Unit of Work contracts]
    R --> D[Dapper]
    R --> E[Entity Framework Core]
    D --> DB[(Relational databases)]
    E --> DB
    S[Composition root: optional DI / session / authorization] -. configures .-> V
    S -. configures .-> R
```

The diagram represents runtime collaboration and configuration, not assembly-reference direction. The Core defines the contracts; neither UI framework nor ORM implementation is a dependency of the Core.

| Layer | Responsibility |
|---|---|
| Model and metadata | Standard POCOs and DataAnnotations; shared entity metadata, validation, keys, generated values and concurrency tokens. Optional source-generated metadata reduces reflective access. |
| ViewModel / Core | Generic data navigation, detached edit buffers and original snapshots (Shadow), validation, commands, lifecycle notifications, QBE and committed-result publication. |
| Persistence | Typed repository and Unit of Work abstractions, with separate Dapper and EF Core implementations supporting atomic transactions, generated values, optimistic concurrency and master/detail persistence. |
| Session and security | Explicit edit-session lifetime, optional Microsoft DI integration and opt-in identity-bound authorization enforced in the built-in repositories and transactions. |
| Presentation | Separate Wisej.NET and WinForms-NT adapters, with shared adapter source where applicable. UI binding, controls, dialogs and runtime-specific behavior remain outside the Core. |

The supported relational database matrix is **Microsoft SQL Server, Oracle, MySQL, PostgreSQL and SQLite**, with both Dapper and EF Core. Compatibility with the tested provider versions is verified using Linux CI and real disposable database instances.

### Development status

PasseroFramework-NT is being developed incrementally. The headless Core and persistence contracts are established first; visual components such as enhanced data binding, DataNavigator, QBEForm/QBEReport, UI validation and platform-specific integration are developed and verified separately. Existing adapters are not yet a certification of full graphical runtime parity. The current AOT/trimmed and WASM smoke tests cover the Core; full ORM and graphical deployment support must be verified independently.

### Licensing

PasseroFramework-NT's own source code is released under the **MIT License**. See the [LICENSE](LICENSE) file. Third-party dependencies and runtimes, including Wisej.NET, WinForms-NT, ORMs and database providers, retain their respective licenses and distribution requirements.

## UI runtime diagnostics

The automatic F17 Wisej integration workflow uses two isolated Chromium browser sessions per ORM and PNG screenshots, without video recording. The six headless F18 WinForms-NT runtime jobs remain automatic across Linux, Windows and macOS. Optional real desktop screenshot/MP4 acquisition is available only through manual dispatch of the separate X11 workflow; it is not part of PR or push CI. No mockups or changes to the Core. See [UI diagnostic instructions](docs/UI-Diagnostics.md).

## Version history

### 0.31.0 — Wisej drawing namespace hotfix

- Explicit `using System.Drawing;` in the local Wisej Pubs and F17 designer files so `Point` and `Size` emitted by Visual Studio resolve for the portable target as well as the Windows designer target. No framework, layout or dependency changes.
- Windows CI explicitly builds both `net10.0` and `net10.0-windows` with `PasseroWisejDesigner=true` for Pubs and F17. Verified on hotfix commit [7225a8f](https://github.com/gdelgiovine/PasseroFramework-NT/commit/7225a8f38417ed6040b80d13d753abcd3cc3d7b7): all 9 workflows and 38 jobs passed, including all four explicit Wisej target builds in [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52563047233). Interactive Visual Studio designer validation remains pending.

### 0.31.0 — Visual Studio designer compatibility follow-up

- Pubs now has physical platform-specific form and designer files in each host, with explicit platform imports and no conditional compilation in either file. Only the non-form EntityPage binding helper and report definition remain linked; optional reporting lives in separately included local partial classes.
- Wisej Pubs, F17 runtime and the Wisej visual adapter expose `net10.0;net10.0-windows` inside Visual Studio or with `-p:PasseroWisejDesigner=true`, retaining the Windows designer target described in the [Wisej .NET Core designer requirements](https://docs.wisej.com/docs/welcome/releases/whats-new-in-4.0/net-core-designer/). Normal CLI builds, NuGet packaging and deployment keep the portable `net10.0` target. Windows CI additionally builds both Wisej hosts with the designer TFM; it does not automate the Visual Studio design surface.
- Both Wisej hosts reference Wisej-4 directly and include Project launch profiles for their existing localhost ports. Reopen the solution, rebuild the Windows target and open the form (not the Designer.cs file) with View Designer.
- Initial CI: eight of nine workflows passed. Windows designer compilation in [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52555683591) detected seven WFO1000 serialization diagnostics in QBEForm/QBEReport. Configure explicit defaults for stable scalar settings and hide runtime-only culture, page limit and preview format from serialization; cover metadata in shared binding tests. Revalidation and interactive Visual Studio designer validation pending.

### 0.31.0 — Demo and tester designer convention (UI-only follow-up)

- Pubs (Wisej.NET and WinForms-NT), F17/F18 runtime testers and the native ReportViewer smoke/preview shells use partial forms, parameterless constructors and paired `*.Designer.cs` files with `InitializeComponent()`. The initial conversion used linked files. The design-time follow-up below supersedes that layout. Static controls, columns and layout are declared in the designer; ORM/session initialization, binding, validation, event logic and runtime-only generic navigator/report viewer creation remain in code-behind.
- Visual Studio project metadata explicitly associates each designer file with its form. No package version change or F21.2 work.
- Validation at [a1a8aa8](https://github.com/gdelgiovine/PasseroFramework-NT/commit/a1a8aa823ffe5159b3c50e645f0dbeb1646772bc): source structure and project XML checked locally; all 9 workflows and 38 jobs passed ([F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123275), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123111), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123151), [F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123264), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123203), [F19.1 Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123254), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123280), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123359), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52510123261)). Interactive Visual Studio designer validation remains pending.

### 0.31.0 — F21.1 NuGet and dependency audit

- Audit the resolved solution and isolated package consumers for direct/transitive vulnerabilities; fail on missing advisory data, high or critical findings. Inventory resolved versions and third-party license metadata.
- Report same-major/minor patch candidates, preserve compatibility and central version governance. Verify all seven distributable archives, exact dependency boundaries and version floors; retain all external consumer tests.
- Six verified patch upgrades: SqlClient 7.1.2, Npgsql and Npgsql EF 10.0.4, Oracle driver 23.26.401 and EF 10.23.26400, Wisej 4.1.10. WinForms-NT preview.27 unchanged.
- Verified at [7a5c47e](https://github.com/gdelgiovine/PasseroFramework-NT/commit/7a5c47ea1abdcd50148cdaef572b7e0f502724f1): nine of nine workflows passed ([.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300285), [F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300150), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300254), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300247), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300272), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300107), [F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300383), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300120), [F19.1 Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52502300072)). Solution: 20 projects, 644 graph entries, 170 distinct package/version pairs, zero known vulnerabilities reported; seven packages and five isolated consumers passed. One missing third-party license metadata entry (Managed.System.Drawing 4.1.9.1) requires review; no blanket redistribution or vulnerability-free certification. See [F21.1 dependency audit](docs/F21.1-NuGet-audit.md). No public NuGet push or F21.2 work.

### 0.30.0 — F20.1 allocation optimization

- Share private committed shadow storage, retain detached public and editable clones; atomically stage a single list on load/SQL load.
- New `GetModelItem(position)` avoids singleton snapshot arrays; shared UI binding avoids redundant reset/replace buffers. Reduce observer invocation and empty error query allocations without changing notifications.
- Same-run comparison against 0.29.3, deterministic clone-count and isolation tests, binding snapshots through 100,000 rows. Verified on [d5ebd4e](https://github.com/gdelgiovine/PasseroFramework-NT/commit/d5ebd4e27e853c25b58857b617f488bc7acd3fb2): all nine workflows passed ([F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387419), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387385), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387370), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387389), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387331), [F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387397), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387398), [F19.1 Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387376), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387538)). [Benchmark job](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52495387538/job/162403635953) passed allocation reduction gates and unchanged property, command and row-delta notification counts. At 10,000 rows, Move 3016→2352 B, AddNew/Undo 5792→4584 B, Save 5168→4192 B and Batch10 13568→12672 B. The 100,000-row binding reset path saves 800077 B per operation. Full snapshots remain unchanged. No claim of database/UI latency improvement or process-level peak memory validation. See [F20.1 performance](docs/F20.1-Allocations.md).

### 0.29.3 — F18.2 Dev compatibility audit

- DataNavigator layout follows Dev command order and position indicator, with native Wisej icons and optional host-owned Find/Print/Close actions guarded against pending edits. NT recovery commands remain. The Pubs Find action is integrated into the toolbar.
- QBEReport separates Sort and report Export tabs from the criteria and the native Preview/Print action. Core, ORM and report engine unchanged.
- See [compatibility audit and deliberate differences](docs/F18.2-Dev-compatibility.md). Verified on [7d5f7b3](https://github.com/gdelgiovine/PasseroFramework-NT/commit/7d5f7b3ff9ba932b036071a9878fa4f511a8cd6d): all nine workflows passed ([F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488482260), [F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488481134), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480670), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480923), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480823), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480684), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480730), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480662), [F19.1 Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52488480822)); F17 2/2, F18 6/6 and F19.1 10/10 jobs passed. No claim of pixel parity, keyboard shortcut compatibility or embedded viewer equivalence.

### 0.29.2 — F19.1 Pubs reporting

- Compile and exercise the optional title RDLC in the existing hosts against the pinned report engine.
- Dedicated runtime regression matrix: WinForms-NT Linux/Windows/macOS and Wisej Linux/Windows, Dapper and EF Core. Report-free smoke still runs. No change to Core or report engine, no video capture.
- Verified on [2c75c5b](https://github.com/gdelgiovine/PasseroFramework-NT/commit/2c75c5bb4dcf99fc3ff52a8cc3ec5df15e0ec4a3): all nine workflows passed ([F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572224), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572057), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572004), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572039), [F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572053), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572064), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572213), [F19.1 Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572117), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572168)); F19.1 reporting 10/10 jobs passed (six WinForms-NT, four Wisej). Physical printing and visual parity are outside the automated checks.

### 0.29.1 — F18.1 QBEForm legacy UI alignment

- Shared QBEForm layout follows PasseroFramework.Dev: results above a horizontal splitter, Query Manager below, two-column Column / Value/Condition grid, Query Builder and Export tabs, and bottom navigation/refresh/reset/select toolbar.
- Textual criteria are translated into validated typed QBE inputs; no legacy SQL or Core changes. Existing SetFilter, QueryBuilder, authorization, page limit, and apply-to-ViewModel contracts are preserved.
- Export uses only the authorized preview; CSV/XML/JSON/XLSX display values, with literal spreadsheet strings. Filter preset hooks remain host-controlled. Report preview/print remains in QBEReport.
- F19 Pubs demonstration and its Windows/Linux Wisej and three-platform WinForms-NT functional tests are retained.
- PR23 code commit [88d999b](https://github.com/gdelgiovine/PasseroFramework-NT/commit/88d999b0f65ba2c804e5152c3687fb630bf90240): seven functional workflows passed (including F17 Wisej and F18 WinForms-NT). The separate X11 recording workflow failed during dependency installation; it is now manual-only, and automatic Wisej recording is removed. Integrated F18.1/F19 code commit [985dab9](https://github.com/gdelgiovine/PasseroFramework-NT/commit/985dab92419c8a4306b0cb25c6e340c6df749714): all eight functional workflows passed ([F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295147), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295078), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295069), [F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295127), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295076), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295182), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295168), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52484295167)). F19 Wisej passed on Windows and Ubuntu, both ORMs; F18 WinForms-NT and .NET 10 CI passed on Linux, Windows and macOS. No automatic video workflow ran. The optional F19 report remains untested. Renderer-specific styling and full legacy expression semantics are not claimed. See [F18.1 UI alignment](docs/F18.1-QBEForm.md).

### 0.28.0 — F18 WinForms-NT desktop integration (2026-12-28)

- Shared explicit edit-window lifecycle with F17: `WinFormsNtEditSession.OpenAuthenticated` binds a trusted principal, policy and repository factory, serializes actions and cancels/awaits tracked work before disposal. The Core is unchanged.
- WinForms-NT updated to 1.0.0-preview.27 and both optional RDL adapters aligned to ReportViewerCore-NT commit `391bf9a74f7ccfa4f1d5c9fd1add16461cf49de4`.
- Actual WinForms-NT headless controls, DataNavigator, committed grid binding, direct editor validation, scoped QBE, native RDL preview and HTML/PDF rendering are exercised by a new Dapper/EF Core runtime matrix on Linux, Windows and macOS.
- Verified on code commit [2e818fd](https://github.com/gdelgiovine/PasseroFramework-NT/commit/2e818fd56e1ac70e09463b72c67767612f621de7): all seven workflows passed ([LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638098), [F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638583), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638185), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638205), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638075), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638069), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638257)). Full solution CI passed on Linux, Windows and macOS; all six F18 runtime jobs passed (Dapper and EF Core on each OS), both F17 browser jobs passed, and both F12 adapters plus the Windows native PDF probe passed. Desktop display, keyboard/focus, designer, printing and graphical AOT/WASM are outside this headless smoke. See [F18 WinForms-NT integration](docs/F18-WinFormsNT.md).

### 0.27.0 — F17 Wisej.NET server integration (2026-12-28)

- Wisej-specific `WisejEditSession` opens an explicit authorized server scope from a trusted authenticated principal, requires a factory bound to the exact context, serializes tracked work and cancels/awaits it before detaching owned UI resources and closing Core. No global session or browser-side database credentials.
- `WisejReportPresenter.CreatePreview` creates a native HtmlPanel/PdfViewer form whose PDF stream is released on close or disposal. ReportViewerCore-NT Wisej Linux source pin updated to 391bf9a74f7ccfa4f1d5c9fd1add16461cf49de4; WinForms-NT remains on its previously tested pin until F18.
- Added real loopback Wisej ASP.NET Core smoke host to the solution and a Chromium CI matrix (Dapper and EF Core, two isolated browser contexts each). It exercises protected SQLite, committed grid binding, direct editor validation, DataNavigator, QBE and native RDL HTML/PDF preview construction; not a production authentication host or F19 demo.
- Verified on code commit [e98676c](https://github.com/gdelgiovine/PasseroFramework-NT/commit/e98676c747aedf3c30e1cc3e555226fd8a5dae3d): all six workflows passed: [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928247), [F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928290), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928243), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928321), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928357), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928340). The full solution CI passed on Linux, Windows and macOS; both Dapper and EF Core passed the two independent Wisej Chromium browser sessions (four total), including scoped HTML5/PDF rendering and preview creation. Non-Windows PDF requires the upstream managed text layout switch at host startup; Windows retains its legacy default. Visual parity, designer, keyboard/focus, printing, and full UI AOT/WASM still need separate verification. See [F17 Wisej integration](docs/F17-Wisej.md).

### 0.26.0 — F15 UI validation (2026-12-28)

- Shared Wisej and WinForms-NT validation adapter presents CLR member errors, object-only errors and aggregate summaries from the existing Core metadata/validation pipeline.
- Editor conversion errors are independent of model errors; typed direct reads retain staged assignment. DataNavigator guards persistence and context changes until errors are corrected or explicitly discarded, including multi-ViewModel registrations.
- Host registers error presentation and reports native binding conversion failures explicitly; no reflection or implicit platform control discovery. See [F15 UI validation](docs/F15-Validation.md).
- Shared headless tests added to both platform smoke programs; [CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52373150928) and [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52373150970) passed before the F15 merge. Actual graphical ErrorProvider/designer interaction and UI AOT remain unverified.

### 0.25.0 — F12 QBEReport (2026-12-28)

- Shared QBEReport extends F11 with report catalog, configurable filters,
  independent named datasets, multi-sort, parameters, veto/cancellation and
  lifecycle events. F11 security and parameterized queries remain authoritative.
- SSRS uses a single source repository, [ReportViewerCore-NT](https://github.com/gdelgiovine/ReportViewerCore-NT),
  for both Wisej (NETCore) and WinForms-NT (native ReportViewer). Both adapters
  use the same local report preparation and source pin. No Aspose, PDFium viewer
  or FastReport PdfSimple dependency. The optional FastReport adapter retains
  FRX HTML/MHTML and XLSX/CSV/XML/JSON data exports; PDF is SSRS only.
- Wisej provides PdfViewer and HtmlPanel (HTML5/HTML40), selectable in QBEReport.
  Linux defaults to HTML when available; Windows defaults to PDF. WinForms-NT
  opens the native RDL ReportViewer directly rather than an intermediate PDF.
- ReportViewerCore-NT PR #3 adds an opt-in shared managed RichText backend
  using SystemDrawing-NT for PDF vector generation and the native WinForms viewer.
  Enable before creating reports with
  `AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true)`.
  The upstream real RDLC smoke passed PDF and viewer on Linux and Windows
  (run 52328818923); produced PDFs were independently confirmed to contain
  searchable text. The new F12 smoke requires the supported Linux subset.
  Windows defaults and Wisej Linux HTML default remain unchanged. The managed
  path is experimental: horizontal Latin LTR only, no RTL/complex scripts,
  rotated text, search highlighting or PDF navigation features, and no full
  visual parity certification. See [F12 QBEReport](docs/F12-QBEReport.md).

### 0.24.0 — F11 QBEForm (2026-12-28)

- Shared QBEForm with separate QueryGrid and nested QueryBuilder tabs, read-only
  result preview and explicit application to a target ViewModel.
- Both platforms use the same full QueryBuilder, ported from the Dev group/rule
  editors, with all Core operators, nested groups, typed fields, lookup values,
  and portable JSON presets. WinForms-NT also offers its native subset editor;
  switching rejects nonrepresentable rules instead of dropping criteria.
  Wisej.NET 4.1 remains the target (4.2 is excluded).
- Explicit field allowlist, culture-aware grid input, fixed criteria, limit/sort
  and composed trusted SELECT support. Existing repository security and VM
  lifecycle remain authoritative; no raw SQL from UI criteria.
- F11 entity and projection scenarios included in the live integration matrix.
  Verified on code commit [73ee3dc](https://github.com/gdelgiovine/PasseroFramework-NT/commit/73ee3dc38de0b68c8582e2ee8da45e265374337f): 11/11 Linux jobs passed ([solution CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52263310689), [LIVE DBMS](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52263310736), [NuGet](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52263310839), [deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52263310740)). Dapper and EF Core passed on SQLite, SQL Server, PostgreSQL, MySQL and Oracle. Regression tests, Native AOT, WASM and external NuGet consumers passed. Graphical runtime/designer/UI AOT and drag-and-drop interaction remain unverified. See [F11 QBEForm](docs/F11-QBEForm.md).

### 0.23.1 — F10.1 Multi-ViewModel DataNavigator (2026-12-28)

- Non-generic `DataNavigator` and `DataNavigatorBar` support heterogeneous ViewModels
  on either UI platform via a read-only registry and explicit active ViewModel.
  Existing single-model generic APIs remain available.
- Typed command dispatch through existing F10 controllers; `IViewModel` provides
  non-generic identity/state without new dynamic dispatch or reflection.
- Separate editor bindings per registration; switching blocks unresolved edits,
  pending input, reconciliation and running operations. No implicit save/undo or
  cascading persistence; inactive VM events do not update the toolbar.
- Shared smoke tests cover heterogeneous registration, activation, isolation,
  stale grid identity, cancellation, guards and ownership. See [F10.1](docs/F10-DataNavigator.md#f101-multi-viewmodel-0231).
- Verified on code head [6fd048d](https://github.com/gdelgiovine/PasseroFramework-NT/commit/6fd048da1876d785349c98a0debadc5bc95d022e):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304917),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304965),
  [packages](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304905),
  [deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52256304972)
  all passed (11/11 jobs), including both platform binding/navigator smoke suites.
  Graphical runtime and UI AOT remain unverified.

### 0.23.0 — F10 DataNavigator (2026-12-28)

- Shared Wisej and WinForms-NT command controller and runtime toolbar; existing
  constructor, Connect and ExecuteAsync API retained. Button capabilities reflect
  VM state, repository permissions, validation, boundaries and cancellation.
- F09 editor flush and typed direct-control integration, deferred input and Undo,
  revision-safe grid selection, query-preserving Reload and explicit Reconcile.
- Actual lifecycle outcome with cancellation request distinct from cancellation,
  observer isolation, deterministic detach and no automatic write retries.
- No Core/ORM changes. See [F10 DataNavigator](docs/F10-DataNavigator.md).
- Verified at code head [0f23f09](https://github.com/gdelgiovine/PasseroFramework-NT/commit/0f23f092e0fa54de717ec18ec738462920fb4962):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52253432230),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52253432262),
  [packaging](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52253432264)
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52253432247)
  all passed (11/11 jobs). Both shared F09/F10 BindingSource and navigator
  smoke programs passed, with full solution build, Core generated/reflection,
  both ORM samples, all ten DBMS/ORM combinations and package/deployment checks.
  Graphical toolbar/designer runtime and actual UI AOT remain independent
  future verification.

### 0.22.0 — F09 UI binding (2026-12-28)

- Shared Wisej and WinForms-NT current-buffer BindingSource adapter with
  adapter-owned list structure, explicit flush and safe detachment.
- Independent committed-row BindingSource for grids, using F20 revisioned
  deltas, preserving unaffected rows and rejecting stale positional selection.
- Typed explicit control read/write adapter with staged reads, no reflective
  property discovery and automatic current-buffer replacement notifications.
- Existing DataNavigator API preserved; its command/capability upgrade is F10.
  No Core or persistence changes. See [F09 binding](docs/F09-Binding.md).
- Verified at code head [bcc665b](https://github.com/gdelgiovine/PasseroFramework-NT/commit/bcc665beeda554bf4ac714733b7455fb294daf37):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52251206352),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52251206225),
  [packaging](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52251206240)
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52251206331)
  all passed (11/11 jobs). Both real platform BindingSource smoke programs
  succeeded; Core generated/reflection, ten DBMS/ORM combinations, packaged
  consumers and existing native/trim/WASM Node and benchmark checks passed.
  No claim of graphical runtime, designer, WASM UI or UI AOT certification.

### 0.21.0 — F21 (2026-12-27)

- Seven independent NuGet packages with MIT metadata and README; the source
  generator is an opt-in compiler analyzer only, not a runtime dependency.
- External package-only consumer checks, including Core generated JIT/trimmed/native,
  packaged Node WASM AOT, SQLite Dapper/EF samples and DI/UI compile-only consumers.
- Explicit metadata overloads for entity QBE and keyset cursor extraction avoid
  reflective discovery on the portable path while retaining existing APIs.
- Remaining reflection/ORM trim-AOT limitations documented and analyzer logs archived.
  No UI implementation, runtime UI certification, public NuGet publication or
  claim of end-to-end ORM AOT compatibility.
- Verified at code head [696a6ad](https://github.com/gdelgiovine/PasseroFramework-NT/commit/696a6ad429327462d2dc3c94c5689bf0c044028f):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52141955885),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52141955970),
  [packaging](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52141956014)
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52141955913)
  all succeeded (11/11 jobs). Seven package layouts and external consumer tests passed;
  all ten DBMS/ORM combinations, generated/reflection QBE parity, packaged trimmed/native
  and Node WASM AOT, fixed Dapper probe and historical benchmarks passed.
  Retained IL2090/IL2026, IL3050, IL2091, IL2060 and IL2087 diagnostics are not suppressed;
  generated MaxLengthAttribute also emits IL2026, despite the passing bounded smoke.
  See [F21 packaging and audit](docs/F21-Packaging.md).

### 0.20.0 — F20 (2026-12-27)

- Bounded defensive ViewModel snapshots and opt-in committed row deltas,
  compatible with existing full snapshot and lifecycle contracts; coalesced
  duplicate NotifyEdited command notification and reduced hot-path allocations.
- Optional standard ActivitySource/Meter for ViewModel, repository and
  transaction operations with trace correlation, durations, outcome and count;
  isolated listeners and no sensitive payload. No automatic retries or UI changes.
- Headless measurements at 100/1,000/10,000 rows, deterministic clone-count and
  notification tests, provider telemetry tests across both ORMs.
- Verified at code head [dad83a9](https://github.com/gdelgiovine/PasseroFramework-NT/commit/dad83a93f915e848c0333b5d6d43e4a35ffba868):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140022077),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140021978),
  [deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52140022164)
  succeeded (10/10 jobs). F20 tests passed on all 10 database/ORM combinations;
  SQLite generated/reflection, Core trimmed/native/WASM smoke and existing benchmarks passed.
  Solution build 13 warnings / 0 errors; ORM analyzer 35 warnings / 0 errors.
- Synthetic 10-row snapshot at 10,000 loaded rows: 1,280,231 B to 1,304 B
  per operation compared with full snapshot then slice (99.90% lower allocation);
  measured 2.462 ms to 2.207 µs on that runner. This is a bounded-window optimization,
  not a claim about database or UI speed. See the measurement table in F20 docs.
  See [F20 performance and observability](docs/F20-Performance.md).

### 0.16.0 — F16 (2026-12-27)

- Opt-in trusted identity/policy enforcement in both ORM repositories and UoW:
  deny-by-default grants, mandatory integral row scopes, member restrictions,
  scoped DML and generated-value refresh, and policy recheck before commit.
- Custom SQL uses trusted identity/type-specific approved query instances only;
  command availability is advisory, never the enforcement boundary. Legacy
  null authorization remains unprotected for compatibility. No UI or authentication provider.
- Regression tests cover isolation, scoped paging, forged snapshots, composite key,
  batch/dependent rollback, policy revocation and approved SQL.
- Verified on code head [87338b8](https://github.com/gdelgiovine/PasseroFramework-NT/commit/87338b8ff1faec6fbb9b6cd252588e5d7a17afa5):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52137183359),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52137183346),
  [deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52137183349)
  all succeeded (10/10 jobs). F16 PASS confirmed with both ORM engines on
  SQLite (generated/reflection), SQL Server, Oracle, PostgreSQL and MySQL
  (10/10 DBMS/ORM). Solution build 13 warnings / 0 errors; ORM analyzers
  35 warnings / 0 errors (one additional EF trimming warning on protected
  refresh). Existing Core trimmed/native and Node WASM AOT smoke, Dapper probe
  and metadata benchmark passed; no F16-specific AOT or performance certification.
  See [F16 security](docs/F16-Security.md).

### 0.14.0 — F14 (2026-12-27)

- Explicit, immutable session correlation context and owned edit scope; independent
  ViewModels, typed repository/SQL capabilities and single-use UoW. Async shutdown
  cancels pending work, waits for publication and commit cleanup, and releases owned resources.
- Optional Microsoft DI module: scoped context/factory/session, typed transient ViewModels,
  no container dependency in Core, no ambient session or UI. Existing F13 persistence
  hooks remain configurable per scope; no authorization until F16.
- New isolation, ownership, cancellation and commit-boundary tests; SQLite/LIVE
  Dapper and EF parity and Core AOT smoke extended.
- Verified on code head [b6bf225](https://github.com/gdelgiovine/PasseroFramework-NT/commit/b6bf2252de9a223e25a7f8c4f161a0c0eb73a486):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52134901809),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52134901810),
  [deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52134901830)
  all succeeded (10/10 jobs). F14 PASS in SQLite generated/reflection modes,
  SQL Server, PostgreSQL, MySQL and Oracle, both ORMs (10/10 DBMS/ORM);
  Core trimmed/native and Node WASM AOT smoke passed. Solution build 13 warnings,
  0 errors; ORM analyzer 34 warnings, 0 errors. Existing metadata benchmark and
  Dapper fixed-query probe passed. No F14 performance benchmark, UI runtime,
  DI/ORM end-to-end AOT or tenant authorization certification.
  See [F14 sessions](docs/F14-Sessions.md).

### 0.13.0 — F13 (2026-12-27)

- Non-visual ViewModel lifecycle with monotonic veto, typed transition outcomes,
  validation notifications, observer failure isolation and explicit reconciliation
  after uncertain commit or committed-but-unpublished result.
- Optional per-factory persistence interceptor: before write (detached snapshots),
  after validation, before commit and terminal completion. Identical Dapper/EF
  standalone and UoW semantics; F08 dependent keys bound before hooks/validation.
  Known commit is not reverted by observer/cleanup errors, no implicit retry.
- Existing APIs and UI untouched. F14 DI, F16 security, F20 performance and F21
  deployment audit remain separate. See [F13 implementation](docs/F13-Lifecycle.md).
- Verified on code head [d2c9c06](https://github.com/gdelgiovine/PasseroFramework-NT/commit/d2c9c068514756a21d01048949e758cb71745399):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52133419109),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52133419107),
  [deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52133419098)
  all succeeded (10/10 jobs). F13 PASS explicitly confirmed in logs: SQLite both metadata modes,
  SQL Server, Oracle, PostgreSQL and MySQL, both ORMs (10/10 combinations);
  ViewModel and standalone deterministic boundary tests; trimmed/native and Node WASM
  Core smoke. Existing metadata benchmark, Dapper fixed-query AOT probe and ORM analyzer job passed.
  No F13-specific performance benchmark, UI runtime certification or end-to-end ORM AOT certification.
  Final documentation-only commit must pass CI before merge.

### 0.8.0 — F08 (2026-12-27)

- Explicit multi-level Master/Detail in the F07 transaction:
  `EnqueueDependent<TParent,TChild>(parent, parentIndex, changes, bindings)`.
  Complete single/composite primary keys from an earlier persisted parent
  propagate into mapped child snapshots before validation/write; supports
  generated identity, fan-out and dependent inserts/partial updates.
- The same-unit, earlier-row contract prevents cycles and rejects deleted
  parents, incomplete/duplicate mappings, incompatible types and generated
  child targets. Originals and caller objects remain unchanged, and results
  stay hidden until the entire transaction commits. No ORM-specific changes.
- One parent row per dependent batch; explicit child-first deletes. No inferred
  navigation, alternate keys, automatic cascade, ViewModel sync, or UI.
- Four-level physical-FK fixture for both ORMs/SQLite/LIVE, including identity,
  composite key, partial update, invalid dependencies, rollback and deletes;
  Core AOT smoke uses a test provider. Verified at code head
  [e7d103a](https://github.com/gdelgiovine/PasseroFramework-NT/commit/e7d103aaaf7ca5ea8984e72b8034a5782baf242f):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52095242270),
  [LIVE integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52095242345),
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52095242318)
  all passed (10/10 jobs; 10/10 DBMS/ORM combinations including SQLite).
  F08 PASS confirmed in both SQLite metadata configurations and all four LIVE
  databases with both ORMs. Trimmed/native Core and Node WASM AOT smoke including
  F08 dependencies passed. Solution build: 13 warnings, no errors; ORM analyzer:
  34 warnings, no errors. Existing ORM AOT limitations and unverified graphical
  UI remain; no F08-specific performance benchmark.
  See [F08 implementation](docs/F08-MasterDetail.md).

### 0.7.0 — F07 (2026-12-27)

- `IUnitOfWorkFactory.CreateUnitOfWork()`, ordered typed
  `Enqueue<T>(changes)` and one `CommitAsync()` for multiple models using the
  same ORM, database options, physical connection and transaction. Dapper shares
  its connection/transaction; EF creates typed contexts enlisted in one
  relational transaction without owning its connection. Existing CRUD APIs and
  F06 changed-column behavior are retained.
- Inputs are snapshotted when queued. Typed `UnitOfWorkResult<T>.Values` and
  generated keys/tokens are inaccessible before successful commit and return
  detached copies. A failure rolls back the entire unit without publishing.
- Single-use state machine, explicit pre-execution Rollback/disposal, cooperative
  cancellation before commit, no retry after an attempted commit. A failed
  commit response reports `CommitOutcomeUnknown`; reconcile database state
  before any retry. Cleanup errors do not hide the primary failure.
- Scope: writes to one database, one ORM, ordered homogeneous batches of multiple
  model types; no distributed/cross-ORM transactions, transactional query API,
  dependency on provisional generated keys, automatic ViewModel integration,
  or UI changes. Generated-key master/detail propagation is F08.
- SQLite and LIVE tests for multi-model writes, stale rollback, generated
  results, partial updates, mutable keys, cancellation and single-use behavior;
  deterministic ambiguous-commit tests and Core AOT smoke. Verified at code head
  [83cf538](https://github.com/gdelgiovine/PasseroFramework-NT/commit/83cf5386e1f74313d43205e9c00f74f441f57ba2):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52093746803),
  [LIVE integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52093746876),
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52093746718)
  all passed (10/10 jobs; 10/10 DBMS/ORM combinations including SQLite).
  Full solution, both metadata configurations, both samples, trimmed/native Core
  and Node WASM AOT smoke including F07, and Dapper fixed-query probe passed.
  Solution build: 13 warnings, no errors. ORM audit: 34 warnings, no errors,
  including IL2026/IL3050 in EF UnitOfWork context creation. Core AOT smoke uses
  a test provider; end-to-end ORM AOT, graphical UI and UoW-specific performance
  are not certified.
  See [F07 implementation](docs/F07-UnitOfWork.md).


### 0.6.0 — F06 (2026-12-27)

- Atomic, changed-column updates of detached ViewModel rows: capture edits with
  `CreateBatchEdit(position)`, modify each `Item`, then call
  `SaveBatchAsync(edits, cancellationToken)`. Unchanged rows are skipped; duplicate
  positions, stale local shadows, dirty current buffers and custom SQL results are rejected.
- Both Dapper and EF Core implement `IPartialUpdateRepository<T>`. Partial updates
  write only changed application columns (including mutable keys), plus a required
  managed version; original keys/tokens remain the predicates. Full persisted rows
  are refreshed inside the transaction and published only after successful commit.
  Existing single-row SaveAsync and default full-column Change<T> writes are unchanged.
- Batch edits cover loaded rows only, not insert/delete or cross-repository transactions.
  Detached edit objects remain caller-owned; discard them to undo before saving.
  No automatic retry after uncertain commit, no multi-Model UoW or UI changes.
  Without a concurrency token, concurrent writes to the same changed column remain
  last-writer-wins. Read-back adds one query per changed row; this is atomic batch
  persistence, not provider-specific bulk SQL.
- F06 regressions added to SQLite and LIVE suites (partial SET, external column
  preservation, stale shadow/duplicate position, rollback, generated values, key changes,
  and cancellation/publication boundary). Verified at code head
  [1298bba](https://github.com/gdelgiovine/PasseroFramework-NT/commit/1298bba59344ce468ff844c1ac9b31a6b904abe5):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52092115007),
  [LIVE integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52092115015),
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52092115003)
  all passed (10/10 jobs; 10/10 DBMS/ORM combinations including SQLite).
  Whole solution build, both metadata configurations, both sample executions,
  trimmed/native Core and WASM AOT smoke including F06, and Dapper fixed-query probe passed.
  Existing ORM AOT limitations and unverified graphical UI remain.
  See [F06 implementation](docs/F06-BatchUpdate.md).


### 0.5.0 — F05 (2026-12-27)

- Portable ViewModel state and operation enums, explicit BeginEdit/CancelEdit,
  command availability and task-based dispatch, with no UI dependency.
- INotifyDataErrorInfo and property notifications; call NotifyEdited after
  mutating a detached POCO. ValidateCurrent publishes a validation snapshot;
  transitions clear it. Existing direct SaveAsync and repository validation
  remain authoritative. ChangedMembers uses the registered entity runtime.
- Cooperative operation cancellation, external CancellationToken support,
  observable last operation failure and cancellation state. Cancellation is not
  a rollback guarantee after a database commit; do not mutate the detached
  edit buffer during an in-flight operation. ViewModel remains single-context.
- Regression tests cover state transitions, validation, shadow recovery,
  reentrancy guards, failed-save retry and cancellation. Verified at code head
  [d23f7aa](https://github.com/gdelgiovine/PasseroFramework-NT/commit/d23f7aaaa323c584665437fd586cbb0b4ce1ea8e):
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52090123418),
  [LIVE integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52090123419),
  and [deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52090123459)
  all passed (10/10 jobs; 10/10 DBMS/ORM combinations including SQLite).
  Whole solution build, both metadata configurations, both sample executions,
  trimmed/native Core smoke, WASM AOT under Node and Dapper fixed-query probe passed.
  Existing ORM AOT limitations and unverified graphical UI remain; batch,
  multi-model UoW and UI changes are deferred.


### 0.4.2 — F04.1.3–F04.1.9 (2026-12-27)

- Opt-in incremental Roslyn metadata generator: add the source generator project as an
  analyzer and mark supported POCOs with `[GenerateEntityMetadata]`. It registers typed
  metadata at module initialization without runtime scanning. Unsupported shapes/annotations
  issue PASSERO001 and retain the existing reflection path.
- Generated typed copy/equality/change tracking (including independent byte arrays and
  NotMapped clone semantics), column/key metadata and supported validation rules.
  Existing ViewModel constructor selects registered metadata; a new explicit-runtime
  constructor supports isolated AOT-friendly clients. Persisted model/ORM rules remain
  unchanged. Disable generated selection before use with the AppContext switch
  `Passero.Framework.NT.DisableGeneratedMetadata` for fallback regression.
- Generator currently supports public/internal top-level non-generic scalar classes with
  public get/set accessors, no inherited model members, Required/StringLength/MaxLength and Int32 Range,
  standard mapping facets and EF precision/Unicode/primary key. Custom DataAnnotations,
  IValidatableObject, init-only/read-only members and other unsupported constructs fall back
  with a diagnostic; existing validation remains available.
- Initial generator build & full regression PASS at [2342cb5](https://github.com/gdelgiovine/PasseroFramework-NT/commit/2342cb5cecea51988972815fab0930686d4aadf4):
  [Linux](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52086051320),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52086051260).
- F04.1.6–8: isolated Dapper.AOT fixed typed SQL probe; EF and ORM analyzer audit,
  generated Core/ViewModel trim/native/WASM AOT smoke, and BenchmarkDotNet
  reflection-equivalent vs cached vs generated paths. See [evaluation](docs/F04.1-AOT.md).
  Expanded generated-model regressions PASS at [e278217](https://github.com/gdelgiovine/PasseroFramework-NT/commit/e27821745f75de17564ea8ed69b5cf990f48ac28):
  [Linux](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52087017909),
  [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52087017884), 10/10 DBMS/ORM.
  Exact 0.4.0 benchmark recorded in the evaluation. On code head
  [3a38f30](https://github.com/gdelgiovine/PasseroFramework-NT/commit/3a38f30cdb0570cd63fdaf2fa694a4ed50da6052),
  [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52087598054)
  and [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52087597987)
  both passed (10/10 DBMS/ORM). The [deployment run](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52087598010)
  verified trimmed and native binaries, Dapper fixed SQL and WASM AOT under Node
  (19 assemblies AOT-compiled, managed smoke executed). ORM audit confirms
  remaining IL2xxx/IL3xxx warnings and Dapper.AOT generic interceptor incompatibility.
  No end-to-end ORM or UI AOT certification.

### 0.4.1 — F04.1.1 + F04.1.2 (2026-12-27)

- Per-model cached mapping attributes and a PropertyInfo-independent metadata contract
  (`IEntityMetadata<T>`, `IEntityMember<T>`) implemented by the existing `EntityMap<T>`.
  Ordered composite keys, column alias and data facets remain accessible through the original API.
- Shared cached getter/setter delegates for scalar model access in clone, equality, Shadow/change
  preparation, generated values, keyset cursors and Dapper/EF persistence parameters.
- Reflection fallback when runtime dynamic code is unavailable, or when
  `AppContext.SetSwitch("Passero.Framework.NT.DisableCompiledAccessors", true)` is set
  before the first use of a model map. The original reflection binder is retained for incompatible
  setter values. NotMapped scalar clone semantics and independent binary copies are preserved.
- Dedicated metadata/accessor parity tests and a second SQLite regression pass with reflection
  accessors forced. Both passes and both sample runs succeeded in [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52084639604).
- [LIVE matrix](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52084639647) PASS on SQL Server, Oracle, MySQL and PostgreSQL for Dapper and EF Core; together with SQLite, 10/10 DBMS/ORM combinations. Verified F04.1 accessor parity and legacy regression logs at code commit [96092db](https://github.com/gdelgiovine/PasseroFramework-NT/commit/96092db2d2984bca5487c825017ef0f19beaa7ed).
- No Source Generator, Native AOT/trimming guarantee, EF query-expression changes or benchmark
  results yet; DataAnnotations, ORM materialization and runtime binding continue to use their existing paths.

### 0.4.0 — F04 (2026-12-26)

- Non-UI fluent QueryBuilder, nested AND/OR QBE groups, LIKE, literal text searches, IN, BETWEEN and explicit NULL checks.
- Shared validation and lexicographic keyset pagination for Dapper and EF Core, with primary-key tie-breakers for mapped models.
- Compose filters, ordering and pages over an existing custom SELECT without rewriting its joins, unions or aggregates.
- F04 verified at code commit [3471fb4](https://github.com/gdelgiovine/PasseroFramework-NT/commit/3471fb45c4b81494a1405e2d61385c270509e968): [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52014426193) and [LIVE matrix](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52014426190) PASS (10/10 DBMS/ORM combinations including legacy regression and F04 tests).

### 0.3.0 — F03 (2026-12-26)

- Custom SQL SELECT/CTE repositories for mapped models and keyless DTO projections, using Dapper or EF Core 10.
- Shared named input parameters with optional DbType, size, precision and scale; cancellation and command timeout.
- Custom SQL ViewModel loading/reloading with explicit read-only mode; the existing mapped table query/CRUD path is unchanged.
- F03 verified at code commit [aab2597](https://github.com/gdelgiovine/PasseroFramework-NT/commit/aab2597cb82457885a68e69700d1460f8d021ab2): [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52012903872) and [LIVE matrix](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52012903832) PASS (10/10 DBMS/ORM combinations including legacy regression tests).

### 0.2.0 — 2026-12-26

- Shared EF Core and DataAnnotations model definitions for both ORM engines.
- Composite and database-generated identity keys; optimistic concurrency using an Int64 version or database-generated binary timestamp.
- Store-generated computed columns and timestamp refresh within the write transaction.
- Parameterized comparisons, multi-column ordering, ALL/ANY criteria and deterministic paging.
- Dapper and EF Core cross-engine persistence and validation regression tests pass on Linux.
- Editable application-assigned primary keys using original Shadow snapshots, including composite key changes and transactional cross-ORM updates.
- Separate LIVE integration workflow for SQL Server, Oracle, MySQL and PostgreSQL: both ORM engines passed all four jobs. UI runtime tests remain pending.

### 0.1.0 — 2026-12-26

- Initial .NET 10 MVVM core, Dapper and EF Core repositories for five database providers.
- Wisej.NET and WinForms-NT adapters, sample application and SQLite regression coverage.
- Cross-platform CI for the complete solution on Linux, Windows and macOS; all three passed on [e98676c](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928243).

## Maintenance

Before every merge, update this README with the version and relevant changes, verified test outcomes and remaining limitations. See [AGENTS.md](AGENTS.md).

## F04 — Advanced QBE and keyset pagination

```csharp
var query = new QueryBuilder<Customer>()
    .Where(Criterion.Any(
        Criterion.All(Criterion.Where(nameof(Customer.Name), "A%", FilterOperator.Like),
                      Criterion.IsNotNull(nameof(Customer.City))),
        Criterion.In(nameof(Customer.Id), 10, 20)))
    .OrderBy(nameof(Customer.Id), descending: true)
    .Seek(50)
    .Build();

var rows = await repository.QueryAsync(query, cancellationToken);
if (rows.Count != 0)
{
    var next = query with { Keyset = QueryBuilder<Customer>.Cursor(rows[^1], query) };
    rows = await repository.QueryAsync(next, cancellationToken);
}
```

- `Page(offset, limit)` uses offset paging; `Seek(limit, ...cursorValues)` uses a lexicographic seek and page size without a growing offset. The initial seek has no cursor.
- Existing `QuerySpec.Filters` and `Match` stay compatible; they are ANDed with the new `Criteria` tree. Use CLR property names; physical column aliases are resolved by the entity map.
- LIKE uses database wildcard/collation rules (% and _; additional dialect-specific behavior may apply). Use `Criterion.Contains`, `StartsWith` and `EndsWith` for literal search with provider-aware wildcard escaping (case sensitivity follows database collation). IN expands to equality/OR with explicit null matching; BETWEEN is inclusive. Empty groups and empty IN are rejected. Criteria have bounded depth and size; limit is 1–1000.
- The seek order is deterministic for mapped entities: missing PK components are appended ascending. The cursor must contain every effective sort value, with exact CLR types. Non-nullable integral/decimal/date-time sort properties are accepted subject to provider type mapping and comparison semantics (LIVE tests cover integral keys); nullable, string, floating-point, binary and other sort types are intentionally rejected for keyset. Offset pagination remains available for those types. Concurrent data changes are not a snapshot.
- For a custom F03 SELECT, call `QueryCompiler<Projection>.Compose(baseSql, query, provider)` or `builder.Compose(baseSql, provider)`, then pass the returned `SqlQuerySpec` to `QuerySqlAsync`. The base parameters and timeout are retained. The outer query uses CLR result aliases with a derived table. Explicit sort is required; the caller must ensure a unique ordering and supply all cursor values. Base SQL must be trusted, unordered and unpaged; top-level CTE, ORDER BY, LIMIT/OFFSET/FETCH, TOP and locking/hints are not composable portably. Standalone F03 CTE queries continue to work. Reserved generated parameter prefix: `qbe_`.
- EF mapped queries use translated LINQ expressions; composed projections use EF Core keyless FromSqlRaw. Both engines execute the filters server-side and bind values separately. No UI, writes, Shadow semantics or primary-key editing changes in F04.

## F03 — Custom SQL query repositories

For joins, views, computed projections and reporting queries, use a separate
read-only query repository. The DTO needs no primary key or table annotation.
The SQL statement is authored by trusted application code and its result columns
must be explicitly aliased to the **CLR property names** (not the physical
attribute names of the editable Model). Use the dialect's normal identifier
quoting and named parameter marker (`@name`, or `:name` for Oracle).

```csharp
public sealed class CustomerResult
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
}

ISqlQueryRepositoryFactory queryFactory = new DapperRepositoryFactory(options);
// Alternatively: new EfRepositoryFactory(options)
var queries = queryFactory.CreateSqlQuery<CustomerResult>();
// SQL Server example: use the appropriate quoting/marker on other providers
var request = new SqlQuerySpec(
    "SELECT [ID] AS [CustomerId], [DISPLAY_NAME] AS [CustomerName] " +
    "FROM [PASSERO_CUSTOMERS] WHERE [CITY] = @city",
    [new("city", "Rome", System.Data.DbType.String, Size: 100)],
    commandTimeout: 30);
var results = await queries.QuerySqlAsync(request, cancellationToken);
```

- Dapper materializes the result through its reader parser, checking missing or
  duplicate aliases; EF uses an isolated keyless projection context and FromSqlRaw.
  There is no global Dapper mapping mutation and no change to EF's editable model.
- Both factory-created editable repositories additionally implement
  `ISqlQueryRepository<T>`. With a full Model projection whose output aliases
  match CLR property names, `ViewModel.LoadSqlAsync(request)` and
  `ReloadAsync()` display/reload those results. `IsReadOnlyQuery` blocks
  AddNew, Save and Delete until a standard `LoadAsync(QuerySpec)` succeeds.
  Use an explicit table repository for edits: F03 never derives a write target
  from an arbitrary JOIN, view or projection.
- The existing one-argument custom EF context constructor remains supported;
  supply an explicit `ISqlQueryRepository<T>` if that custom repository should
  support SQL projections as well.
- Use typed parameters for nulls. Values are not interpolated, binary parameter
  buffers are copied, and request diagnostics redact SQL and values. The SQL guard
  is conservative (one SELECT/SELECT CTE, no DML/DDL keywords or dialect-specific
  dollar quoting) and is **not a SQL security sandbox**. Never accept arbitrary
  end-user SQL; database permissions remain the security boundary, especially for
  functions with side effects. Results are buffered; callers must bound expensive
  queries and use cancellation/timeout. F04 supports explicit QueryBuilder composition
  and keyset paging; retry policy and telemetry remain separate later phases.

## Build and verification

```sh
dotnet build PasseroFramework-NT.slnx -c Release
dotnet run --project tests/Passero.Framework.NT.Tests -c Release
dotnet run --project samples/Passero.Framework.NT.Sample -c Release
dotnet run --project samples/Passero.Framework.NT.Sample -c Release -- --ef
```

The solution targets net10.0, including WinForms-NT (not classic Microsoft Windows Forms).
UI development requires the respective IceTeaGroup runtime/designer. WinForms-NT
is a prerelease dependency, pinned centrally. GitHub Actions builds the entire solution, including both UI adapters, and
runs the tests and samples on Linux (`ubuntu-latest`), Windows (`windows-latest`) and macOS (`macos-latest`). No database server or license is required for SQLite tests.

## Project structure and database providers

| Project | Role |
|---|---|
| Core | Generic POCO metadata, IPasseroRepository, QuerySpec, ViewModel, detached edit buffer, validation |
| Dapper | Dapper CRUD, connection factories, parameterized SQL, five SQL dialects, atomic batches |
| EntityFramework | EF Core CRUD, DbContext factory, LINQ criteria and sorting, atomic batches |
| Wisej | Wisej.Web BindingSource and DataNavigator components |
| WinFormsNT | System.Windows.Forms API via IceTeaGroup.WinForms-NT; shared adapter source |
| Sample | CLI demonstrating the same ViewModel with either ORM and SQLite |
| Tests | SQL dialect generation, SQLite CRUD, identity/composite keys, concurrency and cross-ORM parity |

| Database | Dapper driver | EF Core 10 provider |
|---|---|---|
| SQL Server | Microsoft.Data.SqlClient | Microsoft.EntityFrameworkCore.SqlServer |
| Oracle | Oracle.ManagedDataAccess.Core | Oracle.EntityFrameworkCore |
| MySQL | MySqlConnector | MySql.EntityFrameworkCore (Oracle Connector/NET) |
| PostgreSQL | Npgsql | Npgsql.EntityFrameworkCore.PostgreSQL |
| SQLite | Microsoft.Data.Sqlite | Microsoft.EntityFrameworkCore.Sqlite |

MySQL uses Oracle's EF10 provider rather than an EF9-only Pomelo version.
Review the respective package licenses before redistribution.

## Use

```csharp
var options = new DatabaseOptions(DatabaseProvider.SqlServer, connectionString);
IRepositoryFactory factory = new DapperRepositoryFactory(options);
// Alternatively: IRepositoryFactory factory = new EfRepositoryFactory(options);
var vm = new ViewModel<Customer>(factory.Create<Customer>());
await vm.LoadAsync(new QuerySpec(Limit: 50, Filters: [new(nameof(Customer.City), "Teramo")]));
vm.AddNew();
vm.ModelItem!.Id = 123;
vm.ModelItem.Name = "New customer";
await vm.SaveAsync();
```

Models use DataAnnotations [Table], [Column], [Key], [NotMapped], validation.

### Column aliases

Use the standard `System.ComponentModel.DataAnnotations.Schema.ColumnAttribute`
when a database column name is different from, or is not a valid C# property name:

```csharp
[Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
[Column("Customer ID")]
public int CustomerId { get; set; }

[Column("Order")]
public string OrderName { get; set; } = "";

[Column("Unit-Price"), Precision(12, 2)]
public decimal UnitPrice { get; set; }
```

The attribute value is the exact physical database column name (do not include SQL
identifier delimiters). The property name is the logical alias used by C#, ViewModel
binding, filters and sorts. Dapper quotes the physical name for its dialect and
selects it as the property name; EF Core maps it with HasColumnName. Both use the
same mapping for INSERT, UPDATE, DELETE, keys and concurrency tokens, including
original Shadow keys. No proprietary alias attribute is required. Names must match
the actual schema's casing and identifier rules.

The shared mutable-key and LIVE generated-value fixtures cover physical column
names containing spaces, a hyphen and the reserved word Order, including aliased
computed values, identity and concurrency columns. The first run exposed an Oracle
EF Core provider limitation: its generated PL/SQL uses physical names as local
identifiers. The EF repository now uses the existing parameterized relational
write approach for Oracle non-simple column aliases, retaining EF type mappings,
the transaction, generated-key RETURNING and post-write refresh. Ordinary EF
tracked writes remain unchanged. Verified on 2026-12-26 at code commit [0793db8](https://github.com/gdelgiovine/PasseroFramework-NT/commit/0793db8070c4bcb4d90989d966d35acff7419aba): [Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52011032351) and [LIVE database matrix](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52011032347) PASS (all ten DBMS/ORM combinations).
The shared contract supports scalar POCOs with a public parameterless constructor,
application-assigned single or composite keys (`[Key]`, EF `[PrimaryKey]`, or EF Id conventions),
and one explicitly annotated Int32/Int64 identity primary key (`[DatabaseGenerated(DatabaseGeneratedOption.Identity)]`).
For optimistic concurrency annotate a non-key `long` with `[ConcurrencyCheck]`.
The framework initializes its version to 1, increments it on updates and compares the original version on updates/deletes.
Alternatively use `[Timestamp]` on a `byte[]` property backed by a database-generated token.
Generated keys, versions and computed column values propagate to the ViewModel only after commit. Annotations and column casing must
match the actual database schema (especially quoted Oracle identifiers).
Use the EF factory's typed context, or supply a fresh application DbContext per operation
with matching scalar entity mapping and compatible key generation. The framework never creates
production schemas automatically. The sample/tests create disposable SQLite databases.

A batch passed to ApplyAsync is one transaction; exceptions abort it. Missing rows
and stale original keys fail. Application-assigned primary keys (single or composite)
can be edited: all original key values from the explicit Shadow/Original snapshot
identify the row in WHERE, and changed key columns are included in SET. Database-
generated identity keys remain immutable. Duplicate key or foreign key violations
roll back the batch; no delete/reinsert is performed. Entities without a concurrency token retain last-write-wins semantics. Versioned writes require the
original snapshot; external writers must increment the same version column. Both engines throw `DBConcurrencyException`
for stale writes. `ApplyAndReturnAsync` returns committed values in input order without mutating caller inputs.
`QuerySpec` supports typed equality, inequality, range comparisons, IS NULL/IS NOT NULL, ALL/ANY matching,
multiple sorts with primary key tie-breakers, and bounded offset paging. It does not parse arbitrary SQL.
Database collation and native type limits remain provider-specific. Tables without insertable columns are not supported.

### Wisej / WinForms-NT

In the appropriate UI project reference the platform adapter (not both):

```csharp
// bindingSource and buttons are created by the respective designer.
var navigator = new DataNavigator<Customer>(vm, bindingSource);
navigator.Error += (_, e) => ShowError(e.Exception);
navigator.Connect(btnNew, NavigationAction.New);
navigator.Connect(btnSave, NavigationAction.Save);
navigator.Connect(btnUndo, NavigationAction.Undo);
navigator.Connect(btnNext, NavigationAction.Next);
textName.DataBindings.Add("Text", bindingSource, nameof(Customer.Name));
await vm.LoadAsync();
```

The ViewModel exposes detached read-only snapshots via `ModelItemShadow` and
`ModelItemsShadow` (returned objects are independent copies). New items have no
original shadow. Undo restores committed values including keys; successful Save
advances the shadow only after commit; a failed write preserves the edit and shadow.
Repository batches take an explicit `Change<T>.Original` per update, so reordered
detached items never inherit the selected row's key. EF Core uses a parameterized
relational UPDATE for key changes because tracked primary keys cannot be modified;
the command uses EF mappings and the batch transaction. Other EF writes retain the
tracked SaveChanges path.

Dispose the navigator with the form. It binds a fresh single-item list whenever the
edit buffer changes; the ViewModel owns currency, not the BindingSource.
For independent committed grid binding or typed explicit ReadControls/WriteControls,
see [F09 binding](docs/F09-Binding.md).
Call EndEdit (via the navigator) before saving or moving. Keep ViewModels scoped to
one UI session/thread. Disable editable controls during asynchronous saves and handle
errors in the UI. For browser/WASM deployments, host database access on a server
behind an authenticated API, rather than distributing credentials/drivers to browsers.

## Shared model annotations

The Core references only Microsoft.EntityFrameworkCore.Abstractions, not the EF runtime,
so the same POCO declarations work with Dapper and EF Core.

```csharp
[Table("PRODUCTS"), Index(nameof(Code), IsUnique = true)]
public sealed class Product
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Required, StringLength(32, MinimumLength = 2), Unicode(false)]
    public string Code { get; set; } = "";
    [Required, MaxLength(120)]
    public string Description { get; set; } = "";
    [Precision(12, 2), Range(typeof(decimal), "0", "9999999999.99")]
    public decimal UnitPrice { get; set; }
    [ConcurrencyCheck]
    public long Version { get; set; }
    public string? Notes { get; set; }
}
```

- DataAnnotations validation, including object-level IValidatableObject, runs before SQL
  in both repositories. ViewModel.ValidateCurrent() returns member-level validation errors.
- Nullable reference annotations are treated as required/optional mappings; lengths,
  precision and Unicode facets are shared. Dapper sets parameter size, precision,
  scale and ANSI/Unicode hints where supported. Decimal precision is validated without rounding.
- EF [PrimaryKey] preserves declared compound-key order; conventional Id keys are supported.
  Identity generation is explicit so both engines agree. [Column(TypeName)] and [Index] apply
  to EF schema generation; Dapper uses the existing database schema and its constraints.
- [NotMapped] scalar UI validation fields are copied with the edit buffer but never persisted.
  Navigation/owned entities and keyless writable entities are outside the current common contract.

## Database-generated columns and timestamps

```csharp
[DatabaseGenerated(DatabaseGeneratedOption.Computed)]
public decimal Total { get; set; }

[Timestamp]
public byte[] RowVersion { get; set; } = [];
```

- A computed column is selected but excluded from inserts and updates; its value is
  retrieved inside the write transaction. Store-generated properties are read-only
  in model metadata and cannot be changed during an update.
- A timestamp is a binary **concurrency token**, not a date/time. Both engines match
  the original token in UPDATE/DELETE. The database must generate a new, nonempty
  token atomically on insert and every update. An unchanged token aborts the transaction.
  Use either one timestamp or one framework-managed Int64 concurrency version.
- SQL Server uses native rowversion. PostgreSQL, MySQL, Oracle, and SQLite require an
  appropriate binary column and database-side generation (for example default and
  trigger). Oracle should use a comparable RAW column, not BLOB; configure the matching
  column type/length in the model and database. These provider-specific configurations
  are exercised by the LIVE suite; do not assume a SQL timestamp type is interchangeable.
- Attributes describe generation, not the database expression or trigger. Provision
  the actual schema via migrations, DDL, or an external DbContext with the corresponding
  EF mappings (ValueGeneratedOnAddOrUpdate, write-ignore and concurrency token).
  The typed EF context disables RETURNING/OUTPUT for SQLite/SQL Server tables with
  generated fields to accommodate triggers, and both repositories refresh after DML.
  DataAnnotations on store-generated fields do not prevent an insert before values exist.
- SQLite regression tests use a generated column, binary default and AFTER UPDATE
  trigger; verify cross-engine stale updates/deletes, generated values, rollback, undo,
  and fail-closed behavior when the trigger is missing.

## Initial scope and validation

This is a new API, not a binary-compatible port. The design follows the source
framework's generic ViewModel, repository abstraction, shadow state, DataNavigator,
and QBE idea, but decouples UI and database technologies. No source project is modified.
F11 introduces a graphical QBEForm over the typed QBE criteria engine.
The original roadmap included multi-level master/detail and authorization, now implemented in F08 and F16 respectively. F12 introduces shared QBEReport orchestration; optional reporting engines are included; additional viewer integration, visual demos and full graphical runtime tests remain planned.

Verified on 2026-12-26 at code commit [92ce03c](https://github.com/gdelgiovine/PasseroFramework-NT/commit/92ce03c5945fc86f1dd1d9f31757c6f88e6d47e3): the [full Linux CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52009748318) and the [LIVE matrix](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52009748391) both passed. The first run exposed MySQL binary logging restrictions on triggers and Oracle virtual-column length; both fixture corrections passed the rerun.

| Real database / version | Dapper | EF Core 10 |
|---|---|---|
| SQLite | PASS | PASS |
| SQL Server 16.00.4335 | PASS | PASS |
| Oracle 23.26.4.0.0 | PASS | PASS |
| MySQL 8.4.13 | PASS | PASS |
| PostgreSQL 17.12 | PASS | PASS |

All ten DBMS/ORM combinations passed, including original-shadow primary-key changes, generated-value refresh, optimistic concurrency and transactional rollback. These results cover the specified fixture versions; graphical UI runtime and other DBMS versions are not certified.
Wisej and WinForms-NT still require runtime binding smoke tests.

## LIVE integration tests

The separate [LIVE database workflow](.github/workflows/live-databases.yml) runs
on pull requests and manual dispatch, using four independent Linux runner jobs.
Each job runs **Dapper and EF Core 10** against one actual disposable Docker database.
The existing SQLite CI is unchanged.

| Provider | Container | Binary timestamp |
|---|---|---|
| SQL Server | `mcr.microsoft.com/mssql/server:2022-latest` (Developer) | Native rowversion |
| Oracle | `gvenzl/oracle-free:23-slim` | RAW(16), SYS_GUID default and update trigger |
| MySQL | `mysql:8.4` | BINARY(16), UUID default and update trigger |
| PostgreSQL | `postgres:17` | BYTEA, UUID trigger |

The fixtures in `tests/Passero.Framework.NT.Tests/Live/` create the same logical
schema with provider-specific DDL. Each engine runs CRUD, ViewModel AddNew/Save/Undo,
parameterized QBE, nested criteria, literal searches, custom SQL composition, offset/keyset paging, composite and generated keys, decimal
precision, validation, cross-ORM optimistic concurrency (Int64 and binary token),
computed values, mutable primary keys using original shadows, and atomic rollback. Both ORM directions are exercised. SQLite
retains its missing-trigger fail-closed regression test. The LIVE jobs fail rather
than skip on unavailable connections, SQL errors or failed assertions.

To run locally on Linux with Docker and the .NET 10 SDK (example PostgreSQL):

```sh
export GITHUB_ENV=$(mktemp)
bash tests/Passero.Framework.NT.Tests/Live/start-db.sh PostgreSql
# Import the generated connection string without evaluating its shell characters.
export PASSERO_LIVE_CONNECTION="$(sed -n 's/^PASSERO_LIVE_CONNECTION=//p' "$GITHUB_ENV")"
rm -f "$GITHUB_ENV"
PASSERO_LIVE_DISPOSABLE=1 dotnet run --project tests/Passero.Framework.NT.Tests -c Release -- --live PostgreSql
docker rm -f -v passero-live
unset PASSERO_LIVE_CONNECTION
```

Use a new empty disposable database only. The suite creates tables and clears its
own rows between engines; it is not intended for any production or shared database.
No production credentials or external database services are required. The CI
removes containers and volumes even after a failure.





