# PasseroFramework-NT — GitHub Copilot adapter

For Visual Studio or any Copilot client: explicitly open/read root `AGENTS.md`, `docs/AI-DEVELOPMENT-PROTOCOL.md`, `docs/DEVELOPMENT-CONTEXT.md` and `docs/HANDOFF.md` at the current revision. Do not assume linked files were loaded automatically. These rules apply regardless of the selected model.

<!-- BEGIN SHARED POLICY -->
- Before **every merge**, update the root README.md in the branch being merged. Document the current version, functional changes, architecture/API changes where relevant, actual CI/test results and known limitations. Keep examples and requirements consistent with the code. Never report unexecuted tests as passed.
- Do not merge until the README update is included and the relevant Linux CI checks pass.
- Use Linux, Windows and macOS GitHub Actions runners for the full .NET 10 solution build and both ORM regression suites. Keep Linux-specific container, deployment and benchmark workflows on Linux.
- Preserve Dapper and EF Core parity, standard .NET/EF model annotations, and the shared Wisej.NET/WinForms-NT architecture.

- Demo and tester forms must use partial classes, a paired `*.Designer.cs`, a parameterless constructor calling `InitializeComponent()`, and explicit form/designer project metadata. Keep static controls/layout in the designer; keep runtime data access, binding and event logic in code-behind. Only controls requiring live model/report instances are created at runtime.
- Designer-backed forms must be physical files in their owning UI project, with explicit platform imports and no platform preprocessor directives in either the form or its designer. Do not link Form/Designer.cs files across projects. Wisej visual projects must expose a Windows designer TFM in Visual Studio while preserving the portable deployment and package target.

- Before creating or changing any feature, audit the corresponding implementation in `gdelgiovine/PasseroFramework.Dev` (source, contracts, runtime behavior and tests). Reuse or port compatible code and document the DEV baseline, parity gaps and reasons for divergence. Do not duplicate existing functionality or modify DEV. Preserve NT-specific security, provider and platform requirements.

- GitHub and the checked-out source are authoritative, not chat memory. Read `docs/DEVELOPMENT-CONTEXT.md`, `docs/HANDOFF.md` and relevant roadmap/decision entries; verify actual branch, HEAD, worktree and PR/CI status before changes. Do not overwrite another contributor's work.
- Preserve the three NuGet distributions, Wisej.NET 4.1 and WinForms-NT platform boundaries and existing public contracts. Prefer existing ExecutionResult APIs in new application examples; verify signatures against source. If DEV cannot be inspected, report the limitation before feature implementation.
- Keep changes inside the authorized phase, preferably one coherent PR. No merge, release or next phase without explicit authorization. Update handoff on transfer; verify CI against the exact PR head. Never commit secrets, machine-specific paths or private prompts.
- Read only the files needed, reuse existing implementations and tests, batch related changes, and use the least costly capable model/tool. Never reduce test coverage to save credits.
<!-- END SHARED POLICY -->

Use applicable path instructions in `.github/instructions/`. Reusable workflows are in `.github/prompts/`; if the client does not support prompt files, open one as Markdown and use its text. Follow the context index rather than loading the entire generated manual.
