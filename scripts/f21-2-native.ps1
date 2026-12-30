$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = (Get-Location).Path
$work = Join-Path $env:RUNNER_TEMP 'f21-native'
$feed = Join-Path $work 'feed'
$logs = Join-Path $work 'logs'
$project = Join-Path $work 'consumer'
New-Item -ItemType Directory -Force $feed,$logs,$project | Out-Null
$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
$sdk = (dotnet --list-sdks | ForEach-Object { ($_ -split ' ')[0] } | Where-Object { $_ -match '^10\.\d+\.\d+$' } | Sort-Object { [version]$_ } | Select-Object -Last 1)
if (-not $sdk) { throw 'No .NET 10 SDK' }
dotnet new globaljson --sdk-version $sdk --roll-forward latestFeature --force
Copy-Item global.json $project
$rid = [regex]::Match((dotnet --info | Out-String), '(?m)^\s*RID:\s*(\S+)').Groups[1].Value
if (-not $rid) { throw 'Cannot determine SDK host RID' }
dotnet pack src/Passero.Framework.NT.Core -c Release -o $feed
dotnet pack src/Passero.Framework.NT.SourceGenerators -c Release -o $feed
Copy-Item tests/Passero.Framework.NT.AotSmoke/Program.cs $project
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType>
    <Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Passero.Framework.NT.Core" Version="[$version]" />
    <PackageReference Include="Passero.Framework.NT.SourceGenerators" Version="[$version]" PrivateAssets="all" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $project 'CoreSmoke.csproj')
$escapedFeed = [System.Security.SecurityElement]::Escape($feed)
@"
<configuration>
  <packageSources><clear/><add key="local" value="$escapedFeed"/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Passero.Framework.NT.*"/></packageSource>
    <packageSource key="nuget.org"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content (Join-Path $project 'NuGet.Config')
$env:NUGET_PACKAGES = Join-Path $work 'packages'
Set-Location $project
try {
    foreach ($mode in 'trimmed','native') {
        $publish = Join-Path $work $mode
        $flag = if ($mode -eq 'native') { '-p:PublishAot=true' } else { '-p:PublishTrimmed=true' }
        dotnet publish CoreSmoke.csproj -c Release -r $rid --self-contained true $flag '-p:TrimmerSingleWarn=false' -o $publish 2>&1 | Tee-Object (Join-Path $logs "$mode-publish.log")
        if ($LASTEXITCODE -ne 0) { throw "$mode publish failed" }
        $exe = Join-Path $publish $(if ($IsWindows) { 'CoreSmoke.exe' } else { 'CoreSmoke' })
        & $exe 2>&1 | Tee-Object (Join-Path $logs "$mode-run.log")
        if ($LASTEXITCODE -ne 0) { throw "$mode execution failed" }
        if (-not (Select-String -Quiet -SimpleMatch 'PASS F21.2 generated scoped QBE session' (Join-Path $logs "$mode-run.log"))) {
            throw "$mode did not execute F21.2 assertions"
        }
        $size = (Get-ChildItem $publish -Recurse -File | Measure-Object Length -Sum).Sum
        "$rid $mode $size bytes" | Tee-Object -Append (Join-Path $logs 'sizes.txt')
    }
} finally { Set-Location $root }
