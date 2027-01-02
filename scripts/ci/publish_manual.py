"""Publish only the three validated manual exports and their provenance."""
import argparse
import hashlib
from pathlib import Path
import re
import shutil

ARTIFACT = re.compile(r"PasseroFramework-NT-([0-9]+\.[0-9]+\.[0-9]+(?:[-+][A-Za-z0-9.-]+)?)-Developer-Manual")
EXTENSIONS = {"md", "pdf", "chm"}
MAX_SIZE = 100 * 1024 * 1024


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def publish(download, root, source_sha, run_id, repository):
    if not re.fullmatch(r"[a-f0-9]{40}", source_sha):
        raise ValueError("Invalid source SHA")
    if not re.fullmatch(r"[1-9][0-9]*", str(run_id)):
        raise ValueError("Invalid workflow run ID")
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repository):
        raise ValueError("Invalid repository")

    # download-artifact uses one directory per matching artifact.
    entries = list(download.iterdir())
    if len(entries) != 1 or entries[0].is_symlink() or not entries[0].is_dir():
        raise ValueError("Expected exactly one developer manual artifact")
    artifact = entries[0]
    match = ARTIFACT.fullmatch(artifact.name)
    if not match:
        raise ValueError("Unexpected developer manual artifact name")
    version = match.group(1)
    stem = f"PasseroFramework-NT_{version}_Developer_Manual"
    expected = {f"{stem}.{ext}" for ext in EXTENSIONS}
    files = {path.name: path for path in artifact.iterdir()}
    if set(files) != expected:
        raise ValueError("Manual artifact must contain exactly MD, PDF and CHM")
    for path in files.values():
        if path.is_symlink() or not path.is_file() or not 0 < path.stat().st_size < MAX_SIZE:
            raise ValueError(f"Invalid export: {path.name}")
    md = files[f"{stem}.md"].read_text(encoding="utf-8")
    if "# Document overview" not in md or f"/blob/{source_sha}/" not in md:
        raise ValueError("Markdown is not the expected source-revision export")
    for ext, signature in (("pdf", b"%PDF-"), ("chm", b"ITSF")):
        with files[f"{stem}.{ext}"].open("rb") as stream:
            if stream.read(len(signature)) != signature:
                raise ValueError(f"Invalid {ext.upper()} signature")

    docs = root / "docs"
    if docs.is_symlink() or not docs.is_dir():
        raise ValueError("Expected a real docs directory")
    manifest = docs / "ManualSnapshot.md"
    if manifest.is_symlink() or (manifest.exists() and not manifest.is_file()):
        raise ValueError("Invalid snapshot index")
    hashes = {name: digest(path) for name, path in files.items()}
    for name in sorted(files):
        target = docs / name
        if target.is_symlink() or (target.exists() and not target.is_file()):
            raise ValueError(f"Invalid destination: {name}")

    # Identical exports need no commit (even if a run was retried).
    if manifest.is_file() and all((docs / name).is_file() and
                                  digest(docs / name) == hashes[name] for name in files):
        print("Manual exports already match the published snapshot.")
        return False

    for name, path in files.items():
        shutil.copyfile(path, docs / name)

    lines = [
        "# Published developer manual", "",
        f"**Version:** {version}",
        f"**Source revision:** [`{source_sha}`](https://github.com/{repository}/commit/{source_sha})",
        f"**Verified artifact:** [Actions run {run_id}](https://github.com/{repository}/actions/runs/{run_id})",
        "",
        "| Format | Download | Bytes | SHA-256 |",
        "| --- | --- | ---: | --- |",
    ]
    for ext in ("md", "pdf", "chm"):
        name = f"{stem}.{ext}"
        lines.append(f"| {ext.upper()} | [{name}]({name}) | {files[name].stat().st_size} | `{hashes[name]}` |")
    lines += ["", "Generated from the successful main-branch documentation artifact; "
              "the editable source chapters are indexed in [Documentation.md](Documentation.md).", ""]
    manifest.write_text("\n".join(lines), encoding="utf-8")
    print(f"Published {version} from {source_sha}.")
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--artifact", type=Path, required=True)
    parser.add_argument("--root", type=Path, default=Path("."))
    parser.add_argument("--source-sha", required=True)
    parser.add_argument("--run-id", required=True)
    parser.add_argument("--repository", required=True)
    args = parser.parse_args()
    publish(args.artifact, args.root, args.source_sha, args.run_id, args.repository)


if __name__ == "__main__":
    main()
