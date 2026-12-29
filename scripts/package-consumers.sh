#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
feed="$(realpath "$1")"
version="$2"
audit="${3:-}"
if [[ -n "$audit" ]]; then mkdir -p "$audit"; audit="$(realpath "$audit")"; fi
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
# External projects: no repository Directory.Build.props, central package versions,
# project references, or compiler output from the source build.
export NUGET_PACKAGES="$work/packages"
cat > "$work/NuGet.Config" <<EOF
<configuration><packageSources><clear/>
<add key="passero-local" value="$feed"/>
<add key="nuget.org" value="https://api.nuget.org/v3/index.json"/>
</packageSources><auditSources><clear/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></auditSources><packageSourceMapping>
<packageSource key="passero-local"><package pattern="Passero.Framework.NT.*"/></packageSource>
<packageSource key="nuget.org"><package pattern="*"/></packageSource>
</packageSourceMapping></configuration>
EOF
audit_consumer() {
    local name="$1"
    shift
    if [[ -z "$audit" ]]; then return; fi
    local project="$work/$name/$name.csproj"
    dotnet restore "$project" --force-evaluate "$@" -p:NuGetAudit=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low -warnaserror:NU1900,NU1903,NU1904,NU1905 2>&1 | tee "$audit/$name.restore.log"
    python3 "$root/scripts/audit-nuget.py" inventory --projects "$project" --output "$audit/$name.inventory.json"
}
consumer() {
    local name="$1"; shift
    mkdir -p "$work/$name"
    {
        echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
        for suffix in "$@"; do
            if [[ "$suffix" == SourceGenerators ]]; then
                echo "<PackageReference Include=\"Passero.Framework.NT.$suffix\" Version=\"[$version]\" PrivateAssets=\"all\" />"
            else
                echo "<PackageReference Include=\"Passero.Framework.NT.$suffix\" Version=\"[$version]\" />"
            fi
        done
        echo '</ItemGroup></Project>'
    } > "$work/$name/$name.csproj"
}
consumer CoreSmoke Core SourceGenerators
cp "$root/tests/Passero.Framework.NT.AotSmoke/Program.cs" "$work/CoreSmoke/"
audit_consumer CoreSmoke
dotnet run --project "$work/CoreSmoke" -c Release
dotnet publish "$work/CoreSmoke" -c Release -r linux-x64 --self-contained -p:PublishTrimmed=true -p:TrimmerSingleWarn=false -o "$work/trimmed"
"$work/trimmed/CoreSmoke"
dotnet publish "$work/CoreSmoke" -c Release -r linux-x64 -p:PublishAot=true -p:TrimmerSingleWarn=false -o "$work/native"
"$work/native/CoreSmoke"
# Analyzer must not be a runtime or compile reference.
python3 - "$work/CoreSmoke/bin/Release/net10.0/CoreSmoke.deps.json" <<'PY'
import json, sys
d=json.load(open(sys.argv[1]))
for target in d["targets"].values():
    for name, assets in target.items():
        if name.startswith("Passero.Framework.NT.SourceGenerators/"):
            assert not assets.get("runtime") and not assets.get("compile"), assets
        assert not name.startswith(("Dapper/", "Microsoft.EntityFrameworkCore/", "Wisej-4/", "IceTeaGroup.WinForms-NT/"))
PY
consumer OrmSmoke Dapper EntityFramework SourceGenerators
cp "$root/samples/Passero.Framework.NT.Sample/"*.cs "$work/OrmSmoke/"
audit_consumer OrmSmoke
dotnet run --project "$work/OrmSmoke" -c Release | tee "$work/dapper.log"
grep -F 'Dapper: Sample customer (1 rows)' "$work/dapper.log"
dotnet run --project "$work/OrmSmoke" -c Release --no-build -- --ef | tee "$work/ef.log"
grep -F 'EntityFrameworkCore: Sample customer (1 rows)' "$work/ef.log"
# Verify adapter and DI package reference graphs resolve independently.
for suffix in DependencyInjection Wisej WinFormsNT; do
    consumer "$suffix" "$suffix"
    if [[ "$suffix" == DependencyInjection ]]; then
        echo 'Console.WriteLine(typeof(Passero.Framework.NT.DependencyInjection.ServiceCollectionExtensions).FullName);' > "$work/$suffix/Program.cs"
    else
        echo "Console.WriteLine(typeof(Passero.Framework.NT.$suffix.DataNavigator<>).FullName);" > "$work/$suffix/Program.cs"
    fi
    audit_consumer "$suffix"
    dotnet build "$work/$suffix" -c Release
done
echo 'PASS F21 external package consumers'
