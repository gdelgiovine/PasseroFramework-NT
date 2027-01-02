# Development handoff

Follow the [AI development protocol](AI-DEVELOPMENT-PROTOCOL.md). Update this file at a meaningful phase boundary or transfer between clients. GitHub's live branch/PR/head/checks supersede any historical status recorded here. Keep this document short; do not copy a chat transcript.

## F22.1.12 starting record

- Repository: `gdelgiovine/PasseroFramework-NT`; version 0.31.0; base main `57a78351e8ed7021fb5838ae9d35cabc22b8a43c` (manual publication after PR #64 merge `a4dcf7c`). Prior main [quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53328079471) passed 19/19 executed jobs, seven intentional skips.
- Phase branch: `f22.1.12-wisej-development-designer`. Resolve live PR and HEAD before using this record.
- DEV read-only audit: `8216578db6e71c28e4afcda629a01074dd710c99`, [comparison and guide](F22.1.12-Wisej-Development-Designer.md).
- Scope: six visual project configurations, three local launch profiles, focused regression tests and CI Windows design-time evaluation; no runtime, licensing, dependency or distribution changes.
- Local evidence: three focused static tests passed against materialized source files; Windows MSBuild test intentionally skipped (no SDK/IDE). Full CI and interactive Visual Studio/developer-license checks pending.
- Next: verify current PR CI; do not merge without specific approval. F22.2 not authorized.

## Transfer checklist / template

Replace the starting record with the next verified snapshot (retain history in Git, not here).

- Date, repository, version, phase and requested scope:
- Working branch, actual HEAD, remote HEAD; clean/dirty worktree and outstanding changes:
- PR URL/state, latest validated SHA, Actions run URL and result:
- DEV audit commit/path, reusable implementations or justified differences (if applicable):
- Completed work, relevant files and outstanding tasks:
- Commands actually executed and outcomes; intentional skips:
- Untested areas, known limitations, blockers and missing access:
- Next authorized action; actions not authorized:
- Documentation/publisher state (if relevant):

The receiving client must verify the record against Git and CI before continuing. Never transfer tokens, secrets, private logs, or personal data. Do not merge on a historical green run; verify the current head and the README requirement in [AGENTS.md](../AGENTS.md).
