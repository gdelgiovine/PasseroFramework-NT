# PasseroFramework-NT repository instructions

- Before **every merge**, update the root README.md in the branch being merged. Document the current version, functional changes, architecture/API changes where relevant, actual CI/test results and known limitations. Keep examples and requirements consistent with the code. Never report unexecuted tests as passed.
- Do not merge until the README update is included and the relevant Linux CI checks pass.
- Use Linux, Windows and macOS GitHub Actions runners for the full .NET 10 solution build and both ORM regression suites. Keep Linux-specific container, deployment and benchmark workflows on Linux.
- Preserve Dapper and EF Core parity, standard .NET/EF model annotations, and the shared Wisej.NET/WinForms-NT architecture.


- Demo and tester forms must use partial classes, a paired `*.Designer.cs`, a parameterless constructor calling `InitializeComponent()`, and explicit form/designer project metadata. Keep static controls/layout in the designer; keep runtime data access, binding and event logic in code-behind. Only controls requiring live model/report instances are created at runtime.
- Designer-backed forms must be physical files in their owning UI project, with explicit platform imports and no platform preprocessor directives in either the form or its designer. Do not link Form/Designer.cs files across projects. Wisej visual projects must expose a Windows designer TFM in Visual Studio while preserving the portable deployment and package target.

- Before creating or changing any feature, audit the corresponding implementation in `gdelgiovine/PasseroFramework.Dev` (source, contracts, runtime behavior and tests). Reuse or port compatible code and document the DEV baseline, parity gaps and reasons for divergence. Do not duplicate existing functionality or modify DEV. Preserve NT-specific security, provider and platform requirements.
