---
description: "Core contracts, metadata and source generation"
applyTo: "src/Passero.Framework.NT.Core/**,src/Passero.Framework.NT.DependencyInjection/**,src/Passero.Framework.NT.SourceGenerators/**"
---

- Keep Core independent of UI and persistence implementations; derive signatures and ownership from actual source and tests.
- Preserve metadata caching, compiled accessors, source-generated paths, trimming/AOT fallbacks and async/CancellationToken contracts.
- Preserve ExecutionResult status, warnings, cancellation, concurrency and reconciliation; consult `docs/F21.3.4-Unified-Execution-Result.md`.
- Add focused regression cases for existing behavior and new edge cases.
