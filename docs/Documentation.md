# PasseroFramework-NT developer manual

**Baseline:** 0.31.0 (F22.1 consolidated edition, runtime freeze at `be945716`), including F21.4.8.8 SerialBarcodeReader Desktop RAD, F21.4.8.7 residual DEV parity, F21.4.8.6 TextBoxFramed, F21.4.8.5 Host authentication and authorization, F21.4.8.1 Barcode Reader and GS1, F21.4.7 Reporting, UI security and responsive controls, F21.4.6 Form scaffolding and code generation, F21.4.5 Library functions and DB schema tools, F21.4.4 Navigator, QBE and UI utilities, F21.4.3 DbLookUp controls, F21.4.2 RAD Binding and Model/DTO Mapping, F21.3.1 Hybrid ORM, F21.3.2 NuGet consolidation, F21.3.3 collection editing, F21.3.4 Unified Execution Result, F21.3.5 QBEForm Result Modes and F21.3.6 CI/CD optimization. The manual is an architecture and application development guide combined with a contract reference and source-generated API catalog. Its Markdown chapters are the source of truth; the same material is exported to a consolidated Markdown, printable bookmarked PDF and compiled HTML Help.

## Download the complete manual

[**Current Markdown, PDF and CHM downloads**](ManualSnapshot.md) — files stored directly in `docs/`, with their source revision, originating Actions run, byte counts and SHA-256 checksums. The versioned filenames are permanent repository files; use the snapshot index for the current export. GitHub may require downloading a large Markdown file, PDF or CHM instead of previewing it.

The [Publish developer manual workflow](../.github/workflows/publish-documentation.yml) automatically synchronizes all three files after a successful quality gate on `main` or a successful standalone documentation dispatch on `main`. PR artifacts remain previews until their changes are accepted. Failed runs, stale source revisions and untrusted branches do not publish. Identical artifacts produce no commit.

## Development context (maintainers and AI-assisted development)

- [AI development protocol](AI-DEVELOPMENT-PROTOCOL.md) — normative workflow and portable bootstrap prompt for any LLM.
- [Provider-independent development context](DEVELOPMENT-CONTEXT.md) — common entry for ChatGPT/Codex, Visual Studio Copilot and other clients.
- [Repository instructions](../AGENTS.md), [architecture decisions](ARCHITECTURE-DECISIONS.md), [handoff](HANDOFF.md) — versioned operational context; consult live PR/CI before proceeding.

## Contents and reading paths

- [Wisej.NET Visual Studio development and designer configuration](F22.1.12-Wisej-Development-Designer.md) — local profiles, portable-first targets, production/licensing boundaries, manual IDE verification.

- [Practical MVVM guide from Model to View](manual/10-Practical-MVVM-Guide.md) — ten hands-on lessons for beginners, from a console customer editor to the real PasseroDemo forms.
- [Architecture and design principles](manual/01-Architecture.md)
- [Quickstart and examples](F21.3-Quickstart.md)
- [NuGet distribution and migration](F21.3.2-NuGet-consolidation.md)
- [Model definition and persistence](manual/02-Models-and-persistence.md)
- [Unified Execution Result](F21.3.4-Unified-Execution-Result.md)
- [Application development and transactions](manual/03-Editing-and-transactions.md)
- [Query construction, paging and QBE](manual/04-Queries-and-search.md)
- [QBEForm Result Modes and Target Mapping](F21.3.5-QBE-Result-Modes.md)
- [Sessions, dependency injection and authorization](manual/06-Sessions-and-security.md)
- [Hybrid ORM](F21.3.1-Hybrid-ORM.md)
- [Final validation and release-candidate admission](F21.4.9-Final-Validation.md) — supplemental acceptance record; historical automated evidence and outstanding acceptance boundaries.
- [SerialBarcodeReader Desktop RAD](F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md)
- [Residual DEV utility, control and RAD parity](F21.4.8.7-Residual-DEV-Parity.md)
- [TextBoxFramed](F21.4.8.6-TextBoxFramed.md)
- [Host authentication and authorization](F21.4.8.5-Host-Authentication.md)
- [Barcode Reader and GS1](F21.4.8.1-Barcode-Reader.md)
- [Reporting, UI security and responsive controls](F21.4.7-Reporting-Field-Policy-Responsive.md)
- [Form scaffolding and code generation](F21.4.6-Scaffolding.md)
- [Library functions and DB schema tools](F21.4.5-Library-Schema-Tools.md)
- [Navigator, QBE and UI utilities](F21.4.4-Navigator-QBE-UI.md)
- [DbLookUp controls](F21.4.3-DbLookup-Controls.md)
- [RAD Binding and Model/DTO Mapping](F21.4.2-RAD-Binding-Model-DTO.md)
- [Presentation development with Wisej.NET and WinForms-NT](manual/05-UI-and-binding.md)
- [QBEReport, report catalogs and output](manual/07-Reporting.md)
- [PasseroDemo application manual](manual/08-PasseroDemo.md)
- [Performance, observability and troubleshooting](manual/09-Operations.md)
- [Migration from PasseroFramework.Dev](F21.3-Migration.md)
- [Deployment and compatibility](F21.2-Deployment.md)
- [API contract reference](F21.3-API-reference.md)
- [CI/CD Optimization and Test Deduplication](F21.3.6-CI-Optimization.md)
- [DEV-to-NT functional and RAD parity assessment](F21.4.1-Dev-NT-parity.md) — source audit and gap register (separate from the compiled developer manual).
- [Roadmap to 1.0](ROADMAP-1.0.md)

The generated **Source API catalog** is appended to the exports, covering Core, both ORM engines, Hybrid, DI, source generator, Wisej and WinForms-NT (including shared controls), and the optional report adapters. It lists actual source-declared public/protected types and members, overload signatures, XML summaries where available, and line links to the exact source SHA. It intentionally excludes inherited/synthesized members, external framework/binary APIs, internal implementation and consumer-specific generated code. The semantic reference and usage chapters describe the behavioral contracts.

Start with the practical MVVM guide for a step-by-step introduction, or Architecture and Quickstart for the reference; use the application development and PasseroDemo chapters to build/edit actual applications; use the API contract reference and generated catalog to locate concrete interfaces, methods, property names and overloads. Use the deployment and operations chapters to evaluate actual supported targets and limitations.

## Reproducible export

The [Developer documentation workflow](../.github/workflows/documentation.yml) builds from the checked-out revision. Download its artifact from the [CI quality gate runs](https://github.com/gdelgiovine/PasseroFramework-NT/actions/workflows/full-regression.yml), or from the [standalone documentation workflow](https://github.com/gdelgiovine/PasseroFramework-NT/actions/workflows/documentation.yml) when dispatched individually:

The three exports are also available directly under [Download the complete manual](#download-the-complete-manual).

Local generation (Ubuntu 24.04, .NET 10 SDK and Google Chrome or Chromium required):

```sh
sudo apt-get update
sudo apt-get install -y pandoc fp-utils libchm-bin
python3 scripts/build-manual.py
```

The catalog tool parses the checked-out C# source with SDK Roslyn, without restoring application/UI/ORM projects. Shared source is parsed separately for Wisej, WinForms-NT and the optional RDL modules using their corresponding compilation symbols. The exporter requires nontrivial API coverage and at least 20,000 words before the generated catalog; actual counts are recorded in the job log. A source link points to the immutable revision, while links between included chapters navigate locally. Section-specific links to historical documents and external source remain repository links.

The HTML Help compiler creates a real ITSF archive, independently extracted and compared against the input topics/stylesheet. CI verifies the PDF contains the reference and the known deployment limitation. Windows may require unblocking a downloaded CHM in file properties before opening it. `--skip-chm` is available only for local PDF/Markdown preview; CI requires all three exports. The published artifact is a documentation snapshot, not a new framework package version.

## F22.1 — Source-backed example index

The nine consolidated work areas are mapped to the existing export chapters; every chapter is published through the same MD/PDF/CHM pipeline.

| Subphase | Content | Recipes |
| --- | --- | --- |
| F22.1.1 | [Architecture and composition](manual/01-Architecture.md) | Ownership and platform selection |
| F22.1.2 | [Model, Dapper, EF and Hybrid](manual/02-Models-and-persistence.md) | P01–P02; L01–L02 |
| F22.1.3 | [Editing, validation and transactions](manual/03-Editing-and-transactions.md) | E01–E03 |
| F22.1.4 | [Query, QBE and typed targets](manual/04-Queries-and-search.md) | Q01–Q04 |
| F22.1.5 | [RAD, controls, scaffolding and dual-host UI](manual/05-UI-and-binding.md) | U01–U08 |
| F22.1.6 | [Sessions, host identity and authorization](manual/06-Sessions-and-security.md) | S01–S03 |
| F22.1.7 | [Reporting and output policy](manual/07-Reporting.md) | R01–R02 |
| F22.1.8 | [Pubs and PasseroDemo](manual/08-PasseroDemo.md) | D01–D04 |
| F22.1.9 | [Barcode, migration and deployment](manual/09-Operations.md), [API reference](F21.3-API-reference.md), [practical workbook](manual/10-Practical-MVVM-Guide.md) | O01–O05, L01–L02 |

The full runnable project files and test excerpts link to the immutable merged runtime baseline. Expected outcomes are verified against actual assertions; snippets explicitly marked contextual require the surrounding models/session/host. The docs-only CI exports and validates all three formats and does not repeat the expensive runtime suites for unchanged code. Historical runtime evidence is in [F21.4.9](F21.4.9-Final-Validation.md); manual designer/device/IdP/visual/soak acceptance and full browser AOT remain outside the automated evidence. The workflow continues to attach generated artifacts. A separate main-only publisher verifies the matching artifact and synchronizes the three repository files and current snapshot index as a single commit. It uses the repository GitHub Actions token (no PAT), never force-pushes, and rejects stale revisions. Branch protection and repository token policy must permit this narrowly scoped publication. If the push is rejected without a newer main revision, the publication job fails visibly.

## F22.1.10 — ExecutionResult adoption

Use the [result-first recipes and compatibility audit](F21.3.4-Unified-Execution-Result.md#f22110--result-first-application-recipes) for new application code. The executable walkthrough, minimal sample, shared Pubs and PasseroDemo paths use the existing result APIs. Pinned source excerpts from earlier test/feature phases remain historical regression evidence and show legacy throwing contracts intentionally; they are not the preferred new-app pattern. MD/PDF/CHM share the same source chapters.
