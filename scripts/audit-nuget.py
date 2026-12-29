#!/usr/bin/env python3
"""Inventory actual NuGet restore graphs and summarize CLI audit reports."""
import argparse
import json
from pathlib import Path
from xml.etree import ElementTree as ET


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2, sort_keys=True) + "\n", encoding="utf-8")


def license_metadata(assets, library):
    for folder in assets["packageFolders"]:
        directory = Path(folder) / library["path"]
        if not directory.is_dir():
            continue
        specs = list(directory.glob("*.nuspec"))
        if len(specs) != 1:
            raise ValueError(f"Expected one nuspec in {directory}, found {len(specs)}")
        meta = ET.parse(specs[0]).getroot().find("{*}metadata")
        if meta is None:
            raise ValueError(f"No nuspec metadata: {specs[0]}")
        license = meta.find("{*}license")
        if license is not None and license.text:
            return {"type": license.get("type", "unknown"), "value": license.text.strip()}
        url = meta.findtext("{*}licenseUrl")
        return {"type": "url", "value": url} if url else {"type": "missing", "value": ""}
    raise ValueError(f"Restored package not found: {library['path']}")


def inventory(projects, output):
    rows = []
    for project in projects:
        path = project.parent / "obj" / "project.assets.json"
        assets = json.loads(path.read_text(encoding="utf-8"))
        if not assets.get("targets"):
            raise ValueError(f"No resolved targets in {path}")
        frameworks = assets["project"]["frameworks"]
        for target, libraries in assets["targets"].items():
            tfm = target.split("/")[0]
            framework = frameworks.get(tfm)
            if framework is None and len(frameworks) == 1:
                framework = next(iter(frameworks.values()))
            if framework is None:
                raise ValueError(f"Unknown target framework {target} in {path}")
            direct = {name.lower() for name, dependency in framework.get("dependencies", {}).items()
                      if dependency.get("target") == "Package"}
            for key, entry in libraries.items():
                if entry["type"] != "package":
                    continue
                name, version = key.rsplit("/", 1)
                rows.append({"project": project.stem, "target": target, "id": name, "version": version,
                             "kind": "direct" if name.lower() in direct else "transitive",
                             "license": license_metadata(assets, assets["libraries"][key])})
    if not rows:
        raise ValueError("Empty restored package inventory")
    rows.sort(key=lambda r: (r["project"], r["target"], r["id"].lower(), r["version"]))
    write_json(output, rows)
    unique = {(r["id"].lower(), r["version"]) for r in rows}
    missing = sorted({f'{r["id"]}/{r["version"]}' for r in rows if r["license"]["type"] == "missing"})
    print(f"F211 INVENTORY projects={len(projects)} entries={len(rows)} unique={len(unique)} missing_license={len(missing)}")
    for item in missing:
        print(f"F211 LICENSE_METADATA_MISSING {item}")


def report(path, mode):
    data = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(data.get("projects"), list) or not data["projects"]:
        raise ValueError(f"No project results in {path}")
    findings = set()
    for project in data["projects"]:
        for framework in project.get("frameworks", []):
            for field, kind in (("topLevelPackages", "direct"), ("transitivePackages", "transitive")):
                for package in framework.get(field, []):
                    if mode == "vulnerable":
                        for vuln in package.get("vulnerabilities", []):
                            severity = str(vuln["severity"]).lower()
                            url = vuln.get("advisoryurl", vuln.get("advisoryUrl", ""))
                            findings.add((kind, package["id"], package["resolvedVersion"], severity, url))
                    elif package.get("latestVersion"):
                        findings.add((kind, package["id"], package["resolvedVersion"], package["latestVersion"]))
    for finding in sorted(findings):
        print(f"F211 {mode.upper()} " + " ".join(finding))
    print(f"F211 {mode.upper()} projects={len(data['projects'])} findings={len(findings)}")
    if mode == "vulnerable":
        # Unknown severities must not pass silently.
        allowed = {"low", "moderate", "0", "1"}
        if any(f[3] not in allowed for f in findings):
            raise SystemExit("F211 security gate: high, critical or unknown vulnerability severity")


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="command", required=True)
    inv = sub.add_parser("inventory")
    inv.add_argument("--solution", type=Path)
    inv.add_argument("--projects", nargs="+", type=Path)
    inv.add_argument("--output", required=True, type=Path)
    rep = sub.add_parser("report")
    rep.add_argument("mode", choices=["vulnerable", "outdated"])
    rep.add_argument("path", type=Path)
    args = parser.parse_args()
    if args.command == "inventory":
        if bool(args.solution) == bool(args.projects):
            parser.error("Choose exactly one of --solution or --projects")
        projects = args.projects or [
            args.solution.parent / node.attrib["Path"]
            for node in ET.parse(args.solution).getroot().iter("Project")
        ]
        if not projects:
            raise ValueError("No projects in inventory scope")
        inventory(projects, args.output)
    else:
        report(args.path, args.mode)


if __name__ == "__main__":
    main()
