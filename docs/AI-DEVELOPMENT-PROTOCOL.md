# AI Development Protocol — PasseroFramework-NT

**Purpose:** executable working agreement for any AI-assisted development client, regardless of provider, model, IDE or access method. The repository is `gdelgiovine/PasseroFramework-NT`. Do not assume knowledge of previous conversations. This file defines the workflow; [AGENTS.md](../AGENTS.md) defines mandatory repository rules, [DEVELOPMENT-CONTEXT.md](DEVELOPMENT-CONTEXT.md) gives the source map, [ARCHITECTURE-DECISIONS.md](ARCHITECTURE-DECISIONS.md) records invariants, [HANDOFF.md](HANDOFF.md) records the current transfer point, and [ROADMAP-1.0.md](ROADMAP-1.0.md) describes phases. Read these from the same Git revision. Follow the user's explicit authorized scope and higher-level client instructions. The roadmap is not authorization to start a phase.

## 1. Bootstrap and establish facts

- Identify repository, branch, exact HEAD, remote revision, dirty status, open PR, CI run status, user-requested phase, boundaries and prohibited actions. If local Git is available: `git status --short --branch`, `git rev-parse HEAD`, `git fetch origin`; compare PR head and remote. In a GitHub-only client, read refs, the PR and commit checks instead; do not claim a local checkout or tests.
- Resume existing work on its branch; do not create duplicate PRs. If branch diverges or uncommitted changes exist, preserve work and coordinate ownership. Never discard changes, force push, or guess a baseline.
- Treat handoff and documentation as snapshots; current source and live Git/CI evidence establish the actual state. If required information or access is unavailable, state the blocker and ask only for what is missing.
- Return a compact working state: phase, branch, HEAD, latest validated SHA, authorization, immediate next step. Do not start implementation on ambiguous scope.

## 2. Differential audit and bounded design

For feature changes, inspect corresponding source, contracts, runtime behavior and tests in read-only `gdelgiovine/PasseroFramework.Dev` first, then NT. Record both revisions, existing implementation paths, what can be reused, parity gaps and necessary differences. Do not invent replacements when working DEV code exists, modify DEV, or conceal missing access. For documentation-only changes, check actual NT contracts and avoid describing unimplemented behavior.

Preserve three NuGet distributions, .NET target/dependencies as defined in source, Wisej.NET 4.1, WinForms-NT, Dapper/EF Core/Hybrid, supported DBMS, design-time behavior and async/result contracts. Use existing abstractions. Review relevant architecture decisions and scoped instructions. Prefer a small cohesive change with focused tests; ask before changing public APIs, accepted architecture or phase scope.

### Wisej.NET development boundary

For Wisej visual projects, preserve `net10.0;net10.0-windows` (portable first), single portable CLI builds and the Windows designer evaluation/explicit build configuration. Keep the Windows Forms framework dependency restricted to the Windows TFM and use physical designer files. Every local Visual Studio web-host Project profile must set both ASPNETCORE_ENVIRONMENT and DOTNET_ENVIRONMENT to Development on loopback; never force Development in program startup, published configuration or server deployments, and never bypass licensing. Validate MSBuild properties, Windows designer builds, portable CI and actual interactive designer opening separately. See [F22.1.12](F22.1.12-Wisej-Development-Designer.md).

## 3. Implement and validate

1. Reuse existing code and tests. Add regression cases for the defect or feature, including affected provider/platform variants, cancellation/concurrency/security as applicable. Preserve designer conventions in AGENTS.md. Do not weaken assertions, timeouts, supported configurations or tests to achieve green CI.
2. Run focused local tests if available; run broader relevant checks before pushing where practical. Record command, outcome and any unexecuted tests. For CI tooling: `python3 -m unittest discover -s scripts/ci -p 'test_*.py'`.
3. Update README, relevant technical/manual source, examples, roadmap and handoff. Prefer existing ExecutionResult / ExecutionResult<T> examples where supported; verify real signatures. Do not hand-edit generated PDF/CHM to bypass the publication pipeline.
4. Review full diff. Separate unrelated changes, never include credentials or machine-specific files. Commit to the phase branch and open/update its PR when authorized. Never push speculative changes to main.
5. Check the current head in GitHub Actions, classify changed paths using existing CI policy, and inspect gate results and required jobs (all pages). Pending/queued, failed, cancelled, unexpected skipped and success are distinct states. A green run for an older SHA is not proof for the current one. Diagnose failures from logs; fix cause and rerun as needed within scope. Use supported CI modes rather than manually skipping tests.

## 4. Approval, merge and publication

Only merge when the user explicitly authorizes merge **and** repository conditions are satisfied: exact current PR head validated by required CI, relevant Linux checks passed, README updated with actual evidence, scope intact, no known blocking regression. If README evidence needs an additional commit, revalidate the new head; preserve precise distinction between previous proof and current gate. Verify head again immediately before merge, use expected head when supported, report resulting merge SHA. If checks are pending or inaccessible, stop and report; do not override the gate.

After merge verify main Actions and, when documentation changed, [ManualSnapshot.md](ManualSnapshot.md) and generated MD/PDF/CHM synchronization. Publication may create a new bot commit; distinguish its source SHA from the merge SHA and live main HEAD. Do not publish NuGet packages, create releases, or enter the next phase without explicit authorization.

## 5. Handoff and resume

At transfer, update HANDOFF.md with current repository/branch, local and remote HEAD, last validated SHA, open PR and CI URL/state, scope, verified DEV audit references, changed files, commands/results, untested checks, blockers, next authorized action and explicit exclusions. If the exact commit cannot be embedded in itself, record its parent/branch and have the receiving client resolve the live HEAD. Preserve dirty changes and disclose whether they were transferred; do not imply that uncommitted data is available remotely. Use Git history for historical records rather than expanding the handoff indefinitely. Never move secrets, connection strings or private logs.

## 6. State machine and response contract

| User request | Required action | Stop condition |
| --- | --- | --- |
| Resume / status | Bootstrap, read context, check live PR/CI | Report state and next authorized action |
| Implement phase X | Audit, implement X, test, docs, PR | Stop at PR validation; no automatic merge/next phase |
| Verify Actions | Inspect exact head and gate, identify failure cause | Report success/pending/failure and evidence; fix only if authorized |
| Merge | Apply approval and gate checks | Merge only eligible PR, verify main and documentation; no phase advance |
| Handoff | Record current verified state | Receiving client can resume from repository, not chat |
| Access or conflicting scope | Preserve work, identify missing access/decision | Ask concise question; no speculative implementation |

Every completion report includes: phase/PR, commit or branch, actual tests/CI, material changes, limitations/untested items, and next authorized action. Distinguish planned, implemented, validated and merged. Do not report estimates as verified facts.

## 7. Cost discipline

Use the least costly capable model and reasoning for each task; escalate only for genuinely complex design/debugging. Read the compact entry files first and just relevant code, tests and docs. Batch related changes, reuse existing tests and CI, avoid repeated identical requests or redundant workflows, prefer one PR per approved phase. Avoid expensive full-repository output when a targeted file or diff suffices. Never trade correctness, required test coverage, security or reproducibility for lower cost.

## Portable bootstrap prompt

Copy this into any LLM or IDE chat; attach the named Git files if the client cannot access them. Automatic client-specific context loading is optional.

> Work on gdelgiovine/PasseroFramework-NT. Read docs/AI-DEVELOPMENT-PROTOCOL.md and follow its workflow, AGENTS.md, docs/DEVELOPMENT-CONTEXT.md, docs/ARCHITECTURE-DECISIONS.md and docs/HANDOFF.md at the current Git revision. Verify actual branch, HEAD, PR and CI before working. Check DEV before feature implementation, reuse NT/DEV code, preserve runtime compatibility and existing tests. Perform only the explicitly requested phase or operation; no merge, release or next phase without authorization. Report actual evidence and update the handoff. If repository access is unavailable, request the relevant files or access rather than inventing facts.
