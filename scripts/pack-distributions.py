#!/usr/bin/env python3
"""Build once, then use the official SDK NuGet pack target with explicit nuspecs.

The three published distributions contain identical, unmodified Passero assembly
files. Only first-party DLLs are embedded; normal NuGet restores third-party
packages (including their native assets and license metadata).
"""
import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
PREFIX = "Passero.Framework.NT"
RUNTIME_TFM = "net10.0"
COMMON = ("Core", "Dapper", "EntityFramework", "Hybrid", "DependencyInjection")
ANALYZER = "SourceGenerators"
DISTRIBUTIONS = {
    "headless": (PREFIX, COMMON, "Portable PasseroFramework-NT: Core, Dapper, EF Core, Hybrid ORM, DI and generated metadata."),
    "wisej": (PREFIX + ".Wisej", COMMON + ("Wisej",), "Complete PasseroFramework-NT for Wisej.NET 4.1."),
    "winformsnt": (PREFIX + ".WinFormsNT", COMMON + ("WinFormsNT",), "Complete PasseroFramework-NT for WinForms-NT."),
}
NS = "http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"


def project(module):
    name = f"{PREFIX}.{module}"
    return ROOT / "src" / name / f"{name}.csproj"


def version():
    return ET.parse(ROOT / "Directory.Build.props").findtext(".//Version")


def central_versions():
    return {p.attrib["Include"]: p.attrib["Version"] for p in
            ET.parse(ROOT / "Directory.Packages.props").findall(".//PackageVersion")}


def dependency_manifest(modules):
    """Use unconditional runtime PackageReferences, not restored transitive
    dependencies or diagnostic-only PrivateAssets=all references."""
    versions = central_versions()
    dependencies, frameworks = {}, set()
    for module in modules:
        root = ET.parse(project(module))
        for group in root.findall("ItemGroup"):
            for item in group:
                if item.tag not in ("PackageReference", "FrameworkReference"):
                    continue
                name = item.get("Include")
                if not name:
                    raise ValueError(f"{module}: unsupported reference {item.attrib}")
                if item.get("PrivateAssets", item.findtext("PrivateAssets", "")).lower() == "all":
                    continue
                if group.get("Condition") or item.get("Condition"):
                    raise ValueError(f"{module}: conditional runtime dependency {name}; update packaging policy")
                if item.tag == "FrameworkReference":
                    frameworks.add(name)
                    continue
                if name.startswith(PREFIX):
                    raise ValueError(f"Unexpected Passero PackageReference: {name}")
                # Runtime csprojs use central versions. Explicit versions are
                # rejected rather than silently losing metadata at pack time.
                if item.get("Version") or item.find("Version") is not None or name not in versions:
                    raise ValueError(f"Expected central version for {name} in {module}")
                dependencies[name] = versions[name]
    return dependencies, frameworks


def dotnet(*args):
    print("+ dotnet", *map(str, args), flush=True)
    subprocess.run(["dotnet", *map(str, args)], cwd=ROOT, check=True)


def analyzer_targets(package_version):
    # Every distribution imports the same target name. If the matching headless
    # package also arrives via a shared project, run exactly one generator.
    # Preserve the consumer's choice to exclude analyzers: never add one when
    # the resolved Analyzer item list contained none.
    return f"""<Project>
  <PropertyGroup>
    <_PasseroBundleVersion Condition="'$(_PasseroBundleVersion)' == ''">{package_version}</_PasseroBundleVersion>
    <_PasseroMixedBundleVersions Condition="'$(_PasseroBundleVersion)' != '{package_version}'">true</_PasseroMixedBundleVersions>
    <_PasseroBundledAnalyzer>$(MSBuildThisFileDirectory)../analyzers/dotnet/cs/{PREFIX}.{ANALYZER}.dll</_PasseroBundledAnalyzer>
  </PropertyGroup>
  <Target Name="_PasseroValidateBundleVersions" BeforeTargets="PrepareForBuild">
    <Error Condition="'$(_PasseroMixedBundleVersions)' == 'true'" Text="PasseroFramework-NT distributions in the same project graph must use the same package version." />
  </Target>
  <Target Name="_PasseroDeduplicateBundledAnalyzer" BeforeTargets="CoreCompile">
    <ItemGroup>
      <_PasseroResolvedAnalyzers Include="@(Analyzer)" Condition="'%(Analyzer.Filename)%(Analyzer.Extension)' == '{PREFIX}.{ANALYZER}.dll'" />
    </ItemGroup>
    <ItemGroup Condition="'@(_PasseroResolvedAnalyzers->Count())' &gt; '1'">
      <Analyzer Remove="@(_PasseroResolvedAnalyzers)" />
      <Analyzer Include="$(_PasseroBundledAnalyzer)" />
    </ItemGroup>
  </Target>
</Project>
"""


def write_nuspec(stage, package_id, modules, description, package_version):
    deps, frameworks = dependency_manifest(modules)
    ET.register_namespace("", NS)
    def tag(name): return f"{{{NS}}}{name}"
    spec = ET.Element(tag("package"))
    meta = ET.SubElement(spec, tag("metadata"))
    for name, value in {
        "id": package_id, "version": package_version,
        "authors": "Gabriele Del Giovine", "description": description,
        "projectUrl": "https://github.com/gdelgiovine/PasseroFramework-NT",
        "readme": "README.md", "tags": "passero mvvm dotnet",
    }.items():
        ET.SubElement(meta, tag(name)).text = value
    ET.SubElement(meta, tag("license"), type="expression").text = "MIT"
    ET.SubElement(meta, tag("repository"), type="git",
                  url="https://github.com/gdelgiovine/PasseroFramework-NT")
    group = ET.SubElement(ET.SubElement(meta, tag("dependencies")), tag("group"),
                          targetFramework=RUNTIME_TFM)
    for name, dependency_version in sorted(deps.items()):
        ET.SubElement(group, tag("dependency"), id=name, version=dependency_version)
    if frameworks:
        group = ET.SubElement(ET.SubElement(meta, tag("frameworkReferences")),
                              tag("group"), targetFramework=RUNTIME_TFM)
        for framework in sorted(frameworks):
            ET.SubElement(group, tag("frameworkReference"), name=framework)
    # Stage only explicitly allowed files; no third-party DLLs or native binaries.
    files = ET.SubElement(spec, tag("files"))
    def include(relative):
        path = stage / relative
        if not path.is_file():
            raise FileNotFoundError(path)
        # NuGet's file target is a directory. Root files use an empty target.
        ET.SubElement(files, tag("file"), src=relative.as_posix(),
                      target="" if relative.parent == Path(".") else relative.parent.as_posix())
    for module in modules + (ANALYZER,):
        name = f"{PREFIX}.{module}.dll"
        tfm = "netstandard2.0" if module == ANALYZER else RUNTIME_TFM
        target = Path("analyzers/dotnet/cs" if module == ANALYZER else f"lib/{RUNTIME_TFM}") / name
        source = project(module).parent / "bin" / "Release" / tfm / name
        (stage / target).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, stage / target)
        include(target)
    shutil.copyfile(ROOT / "README.md", stage / "README.md")
    include(Path("README.md"))
    targets = Path("buildTransitive") / f"{package_id}.targets"
    (stage / targets).parent.mkdir(parents=True, exist_ok=True)
    (stage / targets).write_text(analyzer_targets(package_version), encoding="utf-8")
    include(targets)
    path = stage / f"{package_id}.nuspec"
    ET.indent(spec)
    ET.ElementTree(spec).write(path, encoding="utf-8", xml_declaration=True)
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="Empty local NuGet feed")
    parser.add_argument("--distribution", choices=(*DISTRIBUTIONS, "all"), default="all")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    # No stale 0.31.0 nupkgs from the former distribution may leak into the feed.
    if any(output.glob("*.nupkg")):
        parser.error(f"Use an empty package output directory: {output}")
    selected = list(DISTRIBUTIONS) if args.distribution == "all" else [args.distribution]
    selected_modules = set().union(*(set(DISTRIBUTIONS[d][1]) for d in selected))
    # Hybrid builds both providers and Core transitively. Subsequent projects
    # use the same Release outputs; do not merge or rename assemblies.
    for module in ("Hybrid", "DependencyInjection", ANALYZER, "Wisej", "WinFormsNT"):
        if module not in selected_modules and module != ANALYZER:
            continue
        dotnet("build", project(module), "-c", "Release",
               "-p:PasseroWisejDesigner=false", "-p:PasseroDapperAotAudit=false",
               "-p:GeneratePackageOnBuild=false")
    pack_project = ROOT / "packaging" / "Passero.Distribution.csproj"
    dotnet("restore", pack_project)
    package_version = version()
    with tempfile.TemporaryDirectory(prefix="passero-pack-") as directory:
        for distribution in selected:
            package_id, modules, description = DISTRIBUTIONS[distribution]
            stage = Path(directory) / distribution
            stage.mkdir()
            spec = write_nuspec(stage, package_id, modules, description, package_version)
            dotnet("pack", pack_project, "--no-build", "-c", "Release", "-o", output,
                   f"-p:NuspecFile={spec}", f"-p:NuspecBasePath={stage}",
                   f"-p:PackageId={package_id}", f"-p:PackageVersion={package_version}")
            if not (output / f"{package_id}.{package_version}.nupkg").is_file():
                raise RuntimeError(f"Missing generated package {package_id}")
    print(f"PASS F21.3.2 generated {len(selected)} distributions: {output}")


if __name__ == "__main__":
    main()
