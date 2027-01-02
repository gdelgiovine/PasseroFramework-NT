---
description: "Verify CI for the current PR head"
---

Identify PR head SHA and expected CI mode. Inspect Actions runs for that exact SHA, all result pages and quality gate; distinguish executed successes, intended skips, failures, cancellations and pending jobs. Inspect failing logs, determine root cause, and propose or implement fixes only within authorized scope. Do not use prior runs as evidence for a newer commit. Update README/handoff with evidence as appropriate; no merge unless explicitly requested.
