# PasseroFramework-NT repository instructions

- Before **every merge**, update the root README.md in the branch being merged. Document the current version, functional changes, architecture/API changes where relevant, actual CI/test results and known limitations. Keep examples and requirements consistent with the code. Never report unexecuted tests as passed.
- Do not merge until the README update is included and the relevant Linux CI checks pass.
- Use Linux, Windows and macOS GitHub Actions runners for the full .NET 10 solution build and both ORM regression suites. Keep Linux-specific container, deployment and benchmark workflows on Linux.
- Preserve Dapper and EF Core parity, standard .NET/EF model annotations, and the shared Wisej.NET/WinForms-NT architecture.
