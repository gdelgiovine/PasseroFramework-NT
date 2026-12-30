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
<packageSource key="passero-local"><package pattern="Passero.Framework.NT"/><package pattern="Passero.Framework.NT.*"/></packageSource>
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
        for id in "$@"; do
            echo "<PackageReference Include=\"$id\" Version=\"[$version]\" />"
        done
        echo '</ItemGroup></Project>'
    } > "$work/$name/$name.csproj"
}
consumer CoreSmoke Passero.Framework.NT
cp "$root/tests/Passero.Framework.NT.AotSmoke/Program.cs" "$work/CoreSmoke/"
audit_consumer CoreSmoke
dotnet run --project "$work/CoreSmoke" -c Release
dotnet publish "$work/CoreSmoke" -c Release -r linux-x64 --self-contained -p:PublishTrimmed=true -p:TrimmerSingleWarn=false -o "$work/trimmed"
"$work/trimmed/CoreSmoke"
dotnet publish "$work/CoreSmoke" -c Release -r linux-x64 -p:PublishAot=true -p:TrimmerSingleWarn=false -o "$work/native"
"$work/native/CoreSmoke"
# Restore must resolve one Passero package. All modules are present, but none
# of the analyzer assembly or UI/third-party GUI libraries may enter headless output.
python3 - "$work/CoreSmoke" <<'PY'
import json, sys
from pathlib import Path
p=Path(sys.argv[1])
a=json.loads((p/"obj/project.assets.json").read_text())
ids={k.split("/")[0] for k in a["libraries"] if k.startswith("Passero.Framework.NT")}
assert ids == {"Passero.Framework.NT"}, ids
d=json.loads((p/"bin/Release/net10.0/CoreSmoke.deps.json").read_text())
for target in d["targets"].values():
    for name, assets in target.items():
        assert not name.startswith(("Wisej-4/", "IceTeaGroup.WinForms-NT/")), name
        for key in ("runtime", "compile"):
            assert not any("Passero.Framework.NT.SourceGenerators.dll" in path for path in assets.get(key, {})), assets
assert not list((p/"bin/Release/net10.0").glob("*SourceGenerators.dll"))
PY
consumer OrmSmoke Passero.Framework.NT
cp "$root/samples/Passero.Framework.NT.Sample/"*.cs "$work/OrmSmoke/"
audit_consumer OrmSmoke
dotnet run --project "$work/OrmSmoke" -c Release | tee "$work/dapper.log"
grep -F 'Dapper: Sample customer (1 rows)' "$work/dapper.log"
dotnet run --project "$work/OrmSmoke" -c Release --no-build -- --ef | tee "$work/ef.log"
grep -F 'EntityFrameworkCore: Sample customer (1 rows)' "$work/ef.log"
# The consolidated package alone must expose both native engines, DI,
# generated metadata and mixed commit/rollback outside the repository.
consumer HybridSmoke Passero.Framework.NT
cat > "$work/HybridSmoke/Program.cs" <<'CS'
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Passero.Framework.NT.DependencyInjection;
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Hybrid;

var path = Path.Combine(Path.GetTempPath(), $"hybrid-package-{Guid.NewGuid():N}.sqlite");
try
{
    var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");
    await using (var db = new SqliteConnection(options.ConnectionString))
    {
        await db.OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "CREATE TABLE HYBRID_A (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL); CREATE TABLE HYBRID_B (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)";
        await cmd.ExecuteNonQueryAsync();
    }
    var factory = new HybridRepositoryFactory(options,
        new Dictionary<Type, OrmEngine> { [typeof(B)] = OrmEngine.EntityFrameworkCore });
    _ = EntityRuntime<A>.GetGenerated();
    _ = EntityRuntime<B>.GetGenerated();
    var services = new ServiceCollection();
    services.AddPasseroSession(_ => new(Guid.NewGuid()), _ => factory).AddPasseroViewModel<A>();
    await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
    var aRepo = session.CreateRepository<A>();
    var bRepo = session.CreateRepository<B>();
    if (aRepo is not DapperRepository<A> || bRepo is not EfRepository<B>)
        throw new Exception("Hybrid package did not route both engines.");
    await using (var unit = session.CreateUnitOfWork())
    {
        var a = unit.Enqueue<A>([new(ChangeKind.Insert, new() { Id = 1, Name = "Dapper" })]);
        var b = unit.Enqueue<B>([new(ChangeKind.Insert, new() { Id = 1, Name = "EF" })]);
        await unit.CommitAsync();
        if (!a.IsCommitted || !b.IsCommitted) throw new Exception("Mixed commit not published.");
    }
    await using (var unit = session.CreateUnitOfWork())
    {
        var a = unit.Enqueue<A>([new(ChangeKind.Insert, new() { Id = 2, Name = "Rollback" })]);
        var b = unit.Enqueue<B>([new(ChangeKind.Update, new() { Id = 99, Name = "Missing" }, new() { Id = 99, Name = "Missing" })]);
        try { await unit.CommitAsync(); throw new Exception("Expected mixed rollback."); }
        catch (DBConcurrencyException) { }
        if (unit.State != UnitOfWorkState.RolledBack || a.IsCommitted || b.IsCommitted)
            throw new Exception("Mixed rollback state incorrect.");
    }
    if ((await aRepo.QueryAsync(new())).Single().Name != "Dapper" ||
        (await bRepo.QueryAsync(new())).Single().Name != "EF")
        throw new Exception("Mixed persistence or rollback failed.");
    Console.WriteLine("PASS F21.3.2 external mixed ORM bundle");
}
finally { File.Delete(path); }

[GenerateEntityMetadata, Table("HYBRID_A")]
public sealed class A
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)] public int Id { get; set; }
    [Required] public string Name { get; set; } = "";
}
[GenerateEntityMetadata, Table("HYBRID_B")]
public sealed class B
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)] public int Id { get; set; }
    [Required] public string Name { get; set; } = "";
}
CS
audit_consumer HybridSmoke
dotnet run --project "$work/HybridSmoke" -c Release | tee "$work/hybrid.log"
grep -F 'PASS F21.3.2 external mixed ORM bundle' "$work/hybrid.log"
# Each UI package is the sole direct package. Execute the same true mixed
# transaction and prove the UI API and generator resolve without other Passero packages.
for suffix in Wisej WinFormsNT; do
    consumer "$suffix" "Passero.Framework.NT.$suffix"
    sed "/Console.WriteLine(\"PASS F21.3.2 external mixed ORM bundle\");/i\\    Console.WriteLine(typeof(Passero.Framework.NT.$suffix.DataNavigator<A>).FullName);" \
        "$work/HybridSmoke/Program.cs" > "$work/$suffix/Program.cs"
    audit_consumer "$suffix"
    dotnet run --project "$work/$suffix" -c Release | tee "$work/$suffix.log"
    grep -F 'PASS F21.3.2 external mixed ORM bundle' "$work/$suffix.log"
    grep -F "Passero.Framework.NT.$suffix.DataNavigator" "$work/$suffix.log"
    python3 - "$work/$suffix" "Passero.Framework.NT.$suffix" <<'PY'
import json, sys
from pathlib import Path
p=Path(sys.argv[1])
a=json.loads((p/"obj/project.assets.json").read_text())
ids={k.split("/")[0] for k in a["libraries"] if k.startswith("Passero.Framework.NT")}
assert ids == {sys.argv[2]}, ids
assert not list((p/"bin/Release/net10.0").glob("*SourceGenerators.dll"))
PY
done

# A realistic solution has a common headless domain project and two separate
# host applications. Each host references just its own bundle + the project.
consumer SharedDomain Passero.Framework.NT
sed -i 's|<OutputType>Exe</OutputType>|<OutputType>Library</OutputType>|' "$work/SharedDomain/SharedDomain.csproj"
cat > "$work/SharedDomain/Shared.cs" <<'CS'
using System.ComponentModel.DataAnnotations;
using Passero.Framework.NT;
namespace ExternalDomain;
[GenerateEntityMetadata]
public sealed class SharedRecord
{
    [Key] public int Id { get; set; }
}
public static class SharedMetadata
{
    public static IEntityRuntime<SharedRecord> Get() => EntityRuntime<SharedRecord>.GetGenerated();
}
CS
audit_consumer SharedDomain
dotnet build "$work/SharedDomain" -c Release
for suffix in Wisej WinFormsNT; do
    name="Shared$suffix"
    consumer "$name" "Passero.Framework.NT.$suffix"
    # ProjectReference is to another external NuGet-only consumer, not source.
    dotnet add "$work/$name/$name.csproj" reference "$work/SharedDomain/SharedDomain.csproj"
    cat > "$work/$name/Program.cs" <<CS
using System.ComponentModel.DataAnnotations;
using ExternalDomain;
using Passero.Framework.NT;
using Passero.Framework.NT.$suffix;
if (SharedMetadata.Get() is not IEntityRuntime<SharedRecord>)
    throw new Exception("Different Core type identities");
_ = EntityRuntime<LocalRecord>.GetGenerated();
Console.WriteLine(typeof(DataNavigator<SharedRecord>).FullName);
Console.WriteLine("PASS F21.3.2 shared domain $suffix");
[GenerateEntityMetadata]
public sealed class LocalRecord
{
    [Key] public int Id { get; set; }
}
CS
    audit_consumer "$name"
    dotnet run --project "$work/$name" -c Release | tee "$work/$name.log"
    grep -F "PASS F21.3.2 shared domain $suffix" "$work/$name.log"
    python3 - "$work/$name" "Passero.Framework.NT.$suffix" <<'PY'
import json, sys
from pathlib import Path
p=Path(sys.argv[1])
a=json.loads((p/"obj/project.assets.json").read_text())
ids={k.split("/")[0] for k in a["libraries"] if k.startswith("Passero.Framework.NT")}
assert ids == {"Passero.Framework.NT",sys.argv[2]}, ids
assert len(list((p/"bin/Release/net10.0").glob("Passero.Framework.NT.Core.dll")))==1
assert not list((p/"bin/Release/net10.0").glob("*SourceGenerators.dll"))
PY
done
echo 'PASS F21.3.2 external package consumers'
