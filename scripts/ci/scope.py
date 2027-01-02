"""Classify complete Git diffs; uncertain or non-documentation changes are never skipped."""
import os
from pathlib import PurePosixPath
import re
import subprocess


def ai_context_path(path):
    if path in {"AGENTS.md", ".github/copilot-instructions.md"}:
        return True
    # Only flat, non-executable client instruction and prompt files.
    return bool(re.fullmatch(
        r"\.github/(?:instructions/[A-Za-z0-9_-]+\.instructions\.md|prompts/[A-Za-z0-9_-]+\.prompt\.md)",
        path,
    ))


def docs_only(paths):
    return bool(paths) and all(
        path == "README.md" or ai_context_path(path) or (
            path.startswith("docs/") and PurePosixPath(path).suffix == ".md"
        ) for path in paths
    )


def mode(event, paths):
    if event == "workflow_dispatch":
        return "full"
    if paths is None:
        return "full"
    if docs_only(paths):
        return "docs"
    return "main" if event == "push" else "full"


def changed_paths(base, head, *, pull_request):
    """Include both names on renames (disable rename detection) and arbitrary path bytes."""
    if not all(re.fullmatch(r"[a-fA-F0-9]{40}", x or "") and int(x, 16) for x in (base, head)):
        return None
    try:
        if pull_request:
            base = subprocess.check_output(["git", "merge-base", base, head], text=True).strip()
        paths = subprocess.check_output(["git", "diff", "--name-only", "-z", "--no-renames", base, head, "--"])
        return [os.fsdecode(p) for p in paths.split(b"\0") if p]
    except (OSError, subprocess.CalledProcessError):
        return None


def main():
    event = os.environ.get("EVENT", "")
    paths = changed_paths(os.environ.get("BASE"), os.environ.get("HEAD"), pull_request=event == "pull_request")
    result = mode(event, paths)
    print(f"CI mode: {result}; changed paths: {len(paths) if paths is not None else 'unknown'}")
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
        output.write(f"mode={result}\n")


if __name__ == "__main__":
    main()
