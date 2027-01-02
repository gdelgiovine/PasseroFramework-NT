# Development handoff

Follow the [AI development protocol](AI-DEVELOPMENT-PROTOCOL.md). Update this file at a meaningful phase boundary or transfer between clients. GitHub's live branch/PR/head/checks supersede any historical status recorded here. Keep this document short; do not copy a chat transcript.

## F22.1.11 starting record

- Repository: `gdelgiovine/PasseroFramework-NT`; version 0.31.0.
- Base: main `aa9072db670d007d0d5f9c1fb1204727987a2cd5` (manual snapshot publication following PR #63 merge at `5604ed5ba78cd1dfab7e42c7eb230d9bae4e2e91`).
- Last verified preceding main [run 53289458059](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53289458059): successful. [PR #63 run](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53288210588): successful quality gate. This is evidence for the preceding phase, not this PR head.
- Phase branch: `f22.1.11-ai-development-context`. Find current PR by branch and verify exact head; the creating commit cannot contain its own SHA. Scope: repository instructions, portable context, scoped Copilot instructions, reusable prompts, handoff and conservative CI classifier tests. No runtime changes.
- DEV: historical parity audit [F21.4.9](F21.4.9-Final-Validation.md); no port or edit to DEV in this context-only phase.
- Local evidence: three focused Python tests passed (policy equality, client metadata, classification); all 55 relative link occurrences in the four context documents resolve against the proposed Git tree. Full-checkout tests remain pending.
- [PR #64](https://github.com/gdelgiovine/PasseroFramework-NT/pull/64): Full PR #64 [quality gate](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/53325898346) passed 46/46 jobs for `8737133`, including Linux, Windows, macOS, both ORM engines, live databases, package/deployment, UI, AOT and MD/PDF/CHM. This documentation-only evidence update requires validation of the new PR HEAD. Interactive Visual Studio Copilot testing remains unperformed.
- Next: verify current head and merge only after successful required checks and explicit user approval; verify main and manual publication. F22.2 is not authorized by this phase.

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
