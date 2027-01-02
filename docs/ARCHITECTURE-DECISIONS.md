# Architecture decisions and guardrails

Compact index of existing accepted constraints (not a new architecture or API specification). Linked source-backed documents and current source provide detail. Changes to accepted decisions require explicit review and regression evidence.

| ID | Decision and consequence | Reference |
| --- | --- | --- |
| AD-01 | .NET 10 Core without UI dependency; metadata caching and generated mapping/validation where supported; preserve trim/AOT boundaries. | [Architecture](manual/01-Architecture.md) |
| AD-02 | Three NuGet distributions, internal projects remain modular. Keep package targets and dependencies compatible. | [NuGet](F21.3.2-NuGet-consolidation.md) |
| AD-03 | Dapper and EF Core parity; Hybrid reuses engines and respects transaction ownership. Standard model annotations and provider-aware queries. | [Hybrid](F21.3.1-Hybrid-ORM.md), [transactions](manual/03-Editing-and-transactions.md) |
| AD-04 | Existing async contracts and cancellation; result-first examples use ExecutionResult and typed results, preserving throwing APIs and warning/concurrency/reconciliation semantics. | [Unified result](F21.3.4-Unified-Execution-Result.md) |
| AD-05 | Shared RAD behavior with platform-specific designer files; one navigator with active master/detail ViewModel; preserve QBE contracts and both UI targets. | [UI and binding](manual/05-UI-and-binding.md), [QBE modes](F21.3.5-QBE-Result-Modes.md) |
| AD-06 | Wisej.NET 4.1 browser permissions/session isolation; WinForms-NT desktop port lifecycle and process-wide reservations, without assuming devices exist across targets. | [Serial RAD](F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md), [Security](manual/06-Sessions-and-security.md) |
| AD-07 | Reporting and authorization retain separate platform boundaries; ReportViewerCore-NT remains independent. | [Reporting](manual/07-Reporting.md), [Final validation](F21.4.9-Final-Validation.md) |
| AD-08 | DEV is a read-only reference, not a modification target. Preserve runtime capabilities and record parity gaps; manual/device acceptance is separate from automated CI. | [Final validation](F21.4.9-Final-Validation.md) |
| AD-09 | Use conservative CI classification, one quality gate and source-revision-specific evidence; synchronized generated manual remains on main. | [CI](F21.3.6-CI-Optimization.md), [Manual snapshot](ManualSnapshot.md) |
| AD-10 | F22.1.11: GitHub is canonical model-independent context. Shared policy mirrors are equality-tested; scoped instructions are additive, handoff references exact commits and live results. No model-specific service dependency. | [Context](DEVELOPMENT-CONTEXT.md), [Handoff](HANDOFF.md), [AGENTS](../AGENTS.md) |

When changing a decision, record reason, alternatives, compatibility impact, DEV evidence where relevant, test/CI proof and approving PR. Do not silently override existing decisions in an AI-specific file.
