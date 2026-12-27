# F21 — Packaging, portable QBE and deployment boundaries

Version 0.21.0; .NET 10 / C# 14. MIT for Passero source; third-party licenses remain applicable. No public NuGet publication is performed.

## Independently consumable packages

| Package suffix (prefix Passero.Framework.NT.) | Role | Passero dependencies |
|---|---|---|
| Core | Headless contracts, ViewModel, metadata, query and session | None |
| SourceGenerators | Compile-time analyzer, netstandard2.0 | None; explicit consumer opt-in |
| DependencyInjection | Optional Microsoft DI glue | Core |
| Dapper | Dapper persistence and providers | Core |
| EntityFramework | EF Core persistence and providers | Core |
| Wisej | Existing Wisej adapter | Core |
| WinFormsNT | Existing WinForms-NT adapter | Core |

Core retains EF Core **Abstractions** for standard model annotations, not EF runtime,
database drivers, Dapper or UI packages. The generator is shipped only at
`analyzers/dotnet/cs`, with no runtime assembly or Roslyn NuGet dependency.
Install it explicitly alongside Core:

```xml
<PackageReference Include="Passero.Framework.NT.Core" Version="0.21.0" />
<PackageReference Include="Passero.Framework.NT.SourceGenerators" Version="0.21.0" PrivateAssets="all" />
```

Add the desired ORM and/or adapter package only in the application that needs it.
All seven packages have MIT license expression, author, repository URL, descriptions
and README metadata. Produce locally with `dotnet pack src/<project> -c Release -o artifacts/packages`.
CI validates archive contents, exact project dependency graph and external package-only
consumers (Core JIT, Linux trimmed/native, SQLite ORM sample, DI/UI compile).
Artifacts are uploaded to Actions only; no release or NuGet push.

## Portable structured query validation

Existing signatures and repository behavior are unchanged. New explicit overloads
`QueryCompiler<T>.ForEntity(query, metadata)` and
`QueryBuilder<T>.Cursor(last, query, metadata)` use `IEntityMetadata<T>`
for member type, key ordering and cursor extraction; the same validation/lowering logic
handles generated or reflection metadata. The caller must pass metadata for the correct
model. Example: `EntityRuntime<Customer>.GetGenerated()`.
This is not SQL execution or a change to persistence authorization. It allows a client
to validate/lower structured QBE without discovering CLR properties at runtime.
The native, trimmed and Node WASM AOT smoke exercises this path.

## Trim/AOT audit

| Path | Status / remaining dependency |
|---|---|
| Generated metadata, explicit ViewModel runtime, generated QBE overloads | Typed accessors, static registration and known metadata; headless smoke gate |
| EntityRuntime.Resolve and EntityMap | Intentional reflective fallback; public property discovery and annotation reads, runtime compiled accessors only when supported, reflection binder and DataAnnotations validation retained. IL2090/IL2026 possible. JIT fallback tested separately. |
| Existing QueryBuilder.Cursor/QueryCompiler.ForEntity | Compatibility path retains EntityMap/PropertyInfo; explicit overloads avoid discovery but do not switch ORM callers. |
| SqlProjection and QueryCompiler.Compose/Render | Reflection-based discovery for arbitrary DTOs and PropertyInfo rendering retained; not certified trimmed/AOT. |
| Default IPasseroRepository.ApplyAndReturnAsync | EntityMap validation of generated-value constraints and clone; implementations requiring AOT should implement committed-value propagation explicitly. |
| Dapper repositories | Runtime generic parameters/materialization and provider dependencies; fixed-query Dapper.AOT probe is not ORM certification. |
| EF Core repositories | Runtime LINQ/expression generation, MakeGenericMethod/Invoke and runtime DbContext models; IL2026, IL3050, IL2060 and IL2091/IL2087 remain relevant. |
| UI / DI | Package compile/reference checks do not certify runtime binding, platform UI, designer or DI AOT. |

No blanket IsAotCompatible/IsTrimmable flags or warning suppression. The analyzer job
records actual IL warning output plus build logs as an artifact.
The portable test uses a memory provider; the WASM app uses Node, not a graphical browser.
For browser access to data use a future authenticated server-side repository/API,
with validated query DTOs and server-owned transactions. Do not send DB connection strings
or arbitrary trusted SQL from a browser. That transport is not introduced here.

## Verification

Run the Linux CI and LIVE DBMS/ORM workflow unchanged. F21 adds external package
consumers and the packaged WASM smoke; regression suite includes generated and
reflection QBE parity. Results pending GitHub Actions on the F21 head.
