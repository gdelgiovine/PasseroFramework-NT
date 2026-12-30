#!/usr/bin/env python3
"""Gate the exact three distributions, dependency boundaries and byte identity."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
from xml.etree import ElementTree as ET
import sys

feed, version = Path(sys.argv[1]), sys.argv[2]
prefix = "Passero.Framework.NT"
central = {p.attrib["Include"]: p.attrib["Version"] for p in
           ET.parse(Path(__file__).resolve().parents[1] / "Directory.Packages.props").findall(".//PackageVersion")}
common = {
    "Microsoft.EntityFrameworkCore.Abstractions", "Microsoft.Extensions.DependencyInjection.Abstractions",
    "Dapper", "System.Security.Cryptography.Pkcs", "Microsoft.Data.SqlClient",
    "Microsoft.Data.Sqlite", "MySqlConnector", "Npgsql", "Oracle.ManagedDataAccess.Core",
    "Microsoft.EntityFrameworkCore", "Microsoft.EntityFrameworkCore.SqlServer",
    "Microsoft.EntityFrameworkCore.Sqlite", "Npgsql.EntityFrameworkCore.PostgreSQL",
    "Oracle.EntityFrameworkCore", "MySql.EntityFrameworkCore",
}
modules = {"Core", "Dapper", "EntityFramework", "Hybrid", "DependencyInjection"}
expected = {
    prefix: (common, modules, set()),
    prefix + ".Wisej": (common | {"Wisej-4"}, modules | {"Wisej"}, {"Microsoft.AspNetCore.App"}),
    prefix + ".WinFormsNT": (common | {"IceTeaGroup.WinForms-NT"}, modules | {"WinFormsNT"}, set()),
}
assert {p.name for p in feed.glob("*.nupkg")} == {
    f"{package_id}.{version}.nupkg" for package_id in expected
}, "Unexpected or missing nupkg"
shared_hashes = {}
for package_id, (dependencies, included, frameworks) in expected.items():
    with ZipFile(feed / f"{package_id}.{version}.nupkg") as package:
        names = package.namelist()
        root = ET.fromstring(package.read(next(n for n in names if n.endswith(".nuspec"))))
        meta = root.find("{*}metadata")
        assert meta.findtext("{*}id") == package_id
        assert meta.findtext("{*}version") == version
        assert meta.findtext("{*}license") == "MIT"
        assert meta.find("{*}license").attrib["type"] == "expression"
        assert meta.findtext("{*}readme") == "README.md" and "README.md" in names
        deps = {d.attrib["id"]: d.attrib["version"] for d in meta.findall(".//{*}dependency")}
        assert deps.keys() == dependencies, (package_id, deps)
        for name, dependency_version in deps.items():
            assert dependency_version == central[name], (name, dependency_version, central[name])
        found_frameworks = {f.get("name") for f in meta.findall(".//{*}frameworkReference")}
        assert found_frameworks == frameworks, (package_id, found_frameworks)
        dlls = {n for n in names if n.lower().endswith(".dll")}
        target = {f"lib/net10.0/{prefix}.{suffix}.dll" for suffix in included}
        target.add(f"analyzers/dotnet/cs/{prefix}.SourceGenerators.dll")
        assert dlls == target, (package_id, dlls, target)
        assert not any(n.startswith(("runtimes/", "native/")) for n in names), names
        targets = f"buildTransitive/{package_id}.targets"
        assert targets in names, (package_id, names)
        parsed = ET.fromstring(package.read(targets))
        assert parsed.find("Target[@Name='_PasseroDeduplicateBundledAnalyzer']") is not None
        assert parsed.find("Target[@Name='_PasseroValidateBundleVersions']") is not None
        # Same DLL = same assembly identity AND identical file bytes; no merged or
        # repackaged copies. Shared components must be identical across all editions.
        for n in dlls:
            digest = sha256(package.read(n)).hexdigest()
            assert shared_hashes.setdefault(n, digest) == digest, (package_id, n)
        print(f"PASS package layout {package_id}: {len(included)} runtime assemblies, analyzer, {len(deps)} external dependencies")
print("PASS F21.3.2 exactly three distributions and byte-identical shared assemblies")
