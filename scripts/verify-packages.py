"""Verify distributable package contents and dependency boundaries."""
from pathlib import Path
from zipfile import ZipFile
from xml.etree import ElementTree as ET
import sys

feed, version = Path(sys.argv[1]), sys.argv[2]
prefix = "Passero.Framework.NT."
central = {p.attrib["Include"]: p.attrib["Version"] for p in
           ET.parse(Path(__file__).resolve().parents[1] / "Directory.Packages.props").findall(".//PackageVersion")}
expected = {
    "Core": {"Microsoft.EntityFrameworkCore.Abstractions"},
    "SourceGenerators": set(),
    "DependencyInjection": {prefix + "Core", "Microsoft.Extensions.DependencyInjection.Abstractions"},
    "Dapper": {prefix + "Core", "Dapper", "System.Security.Cryptography.Pkcs", "Microsoft.Data.SqlClient",
               "Microsoft.Data.Sqlite", "MySqlConnector", "Npgsql", "Oracle.ManagedDataAccess.Core"},
    "EntityFramework": {prefix + "Core", "Microsoft.EntityFrameworkCore", "Microsoft.EntityFrameworkCore.SqlServer",
                        "Microsoft.EntityFrameworkCore.Sqlite", "Npgsql.EntityFrameworkCore.PostgreSQL",
                        "Oracle.EntityFrameworkCore", "MySql.EntityFrameworkCore"},
    "Hybrid": {prefix + "Core", prefix + "Dapper", prefix + "EntityFramework"},
    "Wisej": {prefix + "Core", "Wisej-4"},
    "WinFormsNT": {prefix + "Core", "IceTeaGroup.WinForms-NT"},
}
assert {p.name for p in feed.glob("*.nupkg")} == {
    f"{prefix}{suffix}.{version}.nupkg" for suffix in expected
}, "Unexpected or missing nupkg"
for suffix, dependencies in expected.items():
    package_id = prefix + suffix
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
        assert deps.keys() == dependencies, (suffix, deps)
        for name, dependency_version in deps.items():
            if name.startswith(prefix):
                assert dependency_version == version, (name, dependency_version)
            else:
                assert dependency_version == central[name], (name, dependency_version, central[name])
        # One assembly, no bundled provider binaries or Roslyn assemblies.
        dlls = [n for n in names if n.lower().endswith(".dll")]
        target = ("analyzers/dotnet/cs/" if suffix == "SourceGenerators" else "lib/net10.0/") + package_id + ".dll"
        assert dlls == [target], (suffix, dlls)
        print(f"PASS package layout {package_id}")
