---
description: "Regression, CI and application examples"
applyTo: "tests/**,samples/**,scripts/ci/**,.github/workflows/**"
---

- Preserve all existing tests, timeouts, supported OS and ORM cases; add focused regressions rather than weakening checks.
- Check the complete diff using `scripts/ci/scope.py`; never classify runtime, dependencies or executable CI changes as documentation-only.
- Verify CI for exact current HEAD and inspect failed/cancelled/skipped jobs against gate policy. Record actual commands and results, including untested manual acceptance.
- Prefer source-backed ExecutionResult examples covering warnings, cancellation, concurrency and reconciliation where supported.
