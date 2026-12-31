#!/usr/bin/env python3
"""Compare completed GitHub Actions runner durations; excludes queue time and billing multipliers."""
import argparse
from datetime import datetime
import json
import os
from pathlib import Path
from urllib.request import Request, urlopen


def get(url):
    headers = {"Accept": "application/vnd.github+json", "User-Agent": "PasseroFramework-CI"}
    token = os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN")
    if token:
        headers["Authorization"] = f"Bearer {token}"
    with urlopen(Request(url, headers=headers), timeout=30) as response:
        return json.load(response)


def jobs(repo, run):
    page = 1
    result = []
    while True:
        batch = get(f"https://api.github.com/repos/{repo}/actions/runs/{run}/jobs?per_page=100&page={page}")
        result.extend(batch["jobs"])
        if len(result) >= batch["total_count"]:
            return result
        if not batch["jobs"]:
            raise ValueError("Incomplete job listing")
        page += 1


def seconds(job):
    return (datetime.fromisoformat(job["completed_at"].replace("Z", "+00:00")) -
            datetime.fromisoformat(job["started_at"].replace("Z", "+00:00"))).total_seconds()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=int, help="Optimized full-regression run ID (not docs-only or main subset)")
    parser.add_argument("--repo", default="gdelgiovine/PasseroFramework-NT")
    args = parser.parse_args()
    baseline = json.loads(Path(__file__).with_name("f21.3.5-baseline.json").read_text())
    current = jobs(args.repo, args.run)
    if len(current) != 46 or any(j["conclusion"] != "success" for j in current):
        raise SystemExit("Require the complete successful 46-job full regression (latest attempt).")
    old_count = sum(b["jobs"] for b in baseline)
    old_seconds = sum(b["runner_seconds"] for b in baseline)
    new_seconds = sum(seconds(j) for j in current)
    print(json.dumps({"baseline_jobs": old_count, "candidate_jobs": len(current),
                      "baseline_runner_seconds": old_seconds, "candidate_runner_seconds": new_seconds,
                      "job_reduction_pct": round(100 * (1 - len(current) / old_count), 2),
                      "runner_time_reduction_pct": round(100 * (1 - new_seconds / old_seconds), 2)}, indent=2))


if __name__ == "__main__":
    main()
