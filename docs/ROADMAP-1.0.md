# Roadmap to 1.0.0

Baseline 0.31.0: F18.1, F19 and F20.1 integrated with functional CI passing. Execute each phase on a separate branch with regression checks before merge; retain both ORM implementations and both UI adapters. ReportViewerCore-NT remains independent. No automatic video tests.

| Phase | Scope | Status |
| --- | --- | --- |
| F19.1 | Pubs demo reporting and integrated regression | Validated (9/9 workflows, 10/10 reporting jobs) |
| F18.2 | Functional and visual compatibility audit against PasseroFramework.Dev | Runtime validated (9/9 workflows); live visual comparison pending |
| F20.1 | Performance, allocations and large datasets | Validated (9/9 workflows, comparative allocation gates passed) |
| F21.1 | NuGet package and dependency validation | Validated (9/9 workflows, 7 packages, 5 consumers; license metadata review pending) |
| F21.2 | Native AOT, trimming and actual WebAssembly execution audit | Accepted with documented limitation (9/10 workflows, 5/6 deployment jobs; full WinForms-NT browser AOT not certified; interpreted browser and Core AOT/trimming validated; full browser AOT case deferred from CI until LLVM bitcode fix) |
| F21.3 | API documentation, examples and migration guidance | Validated (6/6 walkthrough executions, 12/13 workflows and 71/72 jobs; previously accepted F21.2 browser AOT failure only) |
| F21.3.1 | Hybrid ORM: model routing, shared transaction, demo and tests | Validated (13/13 workflows, 85/85 executed jobs; all five DBMS, 8 packages; full browser AOT deferred) |
| F21.3.2 | Consolidate eight modules into three complete NuGet distributions | Implementation and CI verification |
| F21.3.3 | Collection Editing and Shadow Tracking, editable grid binding | Implementation and CI verification |
| F21.3.4 | Unified Execution Result across repository, ViewModel, UnitOfWork and UI | Implementation and CI verification |
| F21.3.5 | QBEForm result modes, typed target mapping and asynchronous completion | Validated (14/14 workflows, 86/86 jobs; post-merge 7/7, 50/50) |
| F21.3.6 | CI/CD optimization and test deduplication | Validated (14/14 suites, 46/46 jobs; 37.17% measured runner-time reduction) |
| F21.4 | DEV functional/RAD parity, full regression, limitations and release candidate | In progress |
| F21.4.1 | [DEV-to-NT functional and RAD source audit](F21.4.1-Dev-NT-parity.md) | Source review and inventory; runtime parity not certified |
| F21.4.2 | [RAD Binding and Model/DTO Mapping](F21.4.2-RAD-Binding-Model-DTO.md) | Merged; 14 suites, 46/46 jobs passed in PR #50 |
| F21.4.3 | [DbLookUp controls](F21.4.3-DbLookup-Controls.md) | Merged; 14 suites, 46/46 jobs passed in PR #51 |
| F21.4.4 | [Navigator, QBE and UI utilities](F21.4.4-Navigator-QBE-UI.md) | Validated; 14 suites, 46/46 jobs passed in PR #52 |
| F21.4.5 | [Library functions and DB schema tools](F21.4.5-Library-Schema-Tools.md) | Validated; 14 suites, 46/46 jobs passed in PR #53 |
| F21.4.6 | [Form scaffolding and code generation](F21.4.6-Scaffolding.md) | Validated; 14 suites, 46/46 jobs passed in PR #54 |
| F21.4.7 | [Reporting, UI security and responsive controls](F21.4.7-Reporting-Field-Policy-Responsive.md) | Implemented; CI validation pending |
| F21.4.8 | Optional integration work | Main barcode/RAD/authentication ports validated; generic device/media protocols and real-device acceptance excluded or pending |
| F21.4.8.1 | [Barcode Reader and GS1](F21.4.8.1-Barcode-Reader.md) | Reader, GS1 and DEV-style serial integration; CI and hardware/browser acceptance pending |
| F21.4.8.2 | Barcode serial transport and device integration | Barcode transport implemented with F21.4.8.1; general device protocols and real hardware acceptance pending |
| F21.4.8.5 | [DEV authentication and authorization port](F21.4.8.5-Host-Authentication.md) | Validated at `1f5cc08` ([PR #57 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53123488317)); external provider/UI acceptance pending |
| F21.4.8.6 | [DEV TextBoxFramed port](F21.4.8.6-TextBoxFramed.md) | Validated at `80daae0` ([PR #58 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53135015882)); visual/designer acceptance pending |
| F21.4.8.7 | [Residual DEV utility, control and RAD parity](F21.4.8.7-Residual-DEV-Parity.md) | Validated at `0cfd080`: [PR #59 quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53185391618) completed successfully (30/30 jobs inspected), including Linux, Windows, macOS, Core/UI regression and packaging. Visual/designer acceptance pending |
| F21.4.8.8 | [SerialBarcodeReader Desktop RAD](F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md) | Component metadata, asynchronous event lifecycle, multi-instance port exclusivity; validated at PR #60 (46/46 jobs); physical/designer acceptance pending |
| F21.4.9 | [Final validation and RC admission](F21.4.9-Final-Validation.md) | Source audit and pinned full CI evidence complete; manual acceptance and RC authorization pending |
| F21.4.9.1 | DEV differential | Source audit complete, 35 capability decisions |
| F21.4.9.2 | API/MVVM/RAD | Automated pass |
| F21.4.9.3 | UI and controls | Automated pass; visual acceptance pending |
| F21.4.9.4 | Designer and Toolbox | Compile/metadata pass; interactive acceptance pending |
| F21.4.9.5 | Security and sessions | Automated pass; real IdPs/deployment pending |
| F21.4.9.6 | Performance and lifecycle | Automated comparative pass; workload/soak acceptance pending |
| F21.4.9.7 | Platform and DBMS | Automated pass within documented test scope; UI browser AOT excluded |
| F21.4.9.8 | NuGet and consumers | Automated pass; license metadata review pending |
| F21.4.9.9 | Release candidate | 0.31.0 candidate baseline; version/tag/publish not authorized |
| F22.1 | [Consolidated technical, API and practical MD/PDF/CHM manual](Documentation.md) | Validated at `9f6f754`: [PR #62 docs-only quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53281910626) passed all six executed jobs (12 intentional skips), including Linux, Windows, macOS, MD/PDF/CHM export, PDF content validation and artifact upload. |
| F22.1.1 | Architecture, ownership and extension points | Documented |
| F22.1.2 | Models, persistence and Hybrid | Documented |
| F22.1.3 | Editing and transactions | Documented |
| F22.1.4 | Queries and QBE | Documented |
| F22.1.5 | Dual-platform RAD, controls and designer | Documented |
| F22.1.6 | Authentication, authorization and sessions | Documented |
| F22.1.7 | Reporting and output authorization | Documented |
| F22.1.8 | Pubs and PasseroDemo laboratories | Documented |
| F22.1.9 | Barcode, migration, deployment and integrated API/practical reference | Documented |
| F22.1.10 | [ExecutionResult adoption and documentation consistency](F21.3.4-Unified-Execution-Result.md) | Result-first application samples and manual; PR #63 merged at `5604ed5`, [main gate passed](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53289458059), manual published at `aa9072d` |
| F22.1.11 | [Provider-independent AI development context](DEVELOPMENT-CONTEXT.md) | F22.1.11.1–.7: shared policy, Copilot adapter, context, decisions, handoff, scoped prompts and verification; [Full PR #64 gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53325898346) passed 46/46 jobs at `8737133`; [final gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53327314300) passed 46/46, merged `a4dcf7c`; [main gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53328079471) passed 19/19, manual synchronized; runtime unchanged |
| F22.1.12 | [Wisej.NET development and designer fix](F22.1.12-Wisej-Development-Designer.md) | Portable-first target order, local Development profiles, design-time configuration and regression tests; CI pending; interactive Visual Studio acceptance pending |
| 1.0.0 | Stable release after acceptance | Planned |


