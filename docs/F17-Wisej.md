# F17 — Wisej.NET integration (0.27.0)

The F13.0 audit A08/A09/A15 requires explicit, server-trusted identity and
edit-scope ownership, with no global current-user resolver in the Core, no
client database secrets and no automatic save on teardown. F09/F10/F11/F12/F15
UI components remain shared. Wisej.NET 4.1.9.1 and .NET 10 remain the targets.

## Server composition

```csharp
// principal is the host's authenticated server-side ClaimsPrincipal,
// e.g. Application.User after the application's authentication middleware.
var edit = WisejEditSession.OpenAuthenticated(principal, policy,
    auth => new DapperRepositoryFactory(options with { Authorization = auth }),
    tenantClaimType: "tenant");
var vm = edit.Session.CreateViewModel<Customer>();
var validation = edit.Own(new ValidationAdapter<Customer>(vm));
var fields = edit.Own(new DirectBindingAdapter<Customer>(vm));
var navigator = edit.Own(new DataNavigator<Customer>(vm, fields.ReadControls, fields.WriteControls));
navigator.AttachValidation(validation);
await edit.RunAsync(ct => vm.LoadAsync(ct: ct));
// In an owning-window close handler, after resolving unsaved changes:
await edit.DisposeAsync();
```

EF Core uses the same composition with EfRepositoryFactory. A fresh correlation
ID is created per edit window. Require one authenticated identity and one
unambiguous subject claim (optionally tenant); never construct a principal from
browser parameters. The factory must expose the exact authorization identity.
The caller owns identity verification, authorization policy (including current
permission checks/revocation), factory, controls and scope boundaries. The scope
owns registered adapters and the Core session, whose repositories/VM/UoW it
already manages. Register dependencies before a navigator; disposal detaches in
reverse order. Direct repository, QBE and report work must be awaited inside
RunAsync. RunAsync rejects overlap; DisposeAsync cancels and waits for tracked
work before releasing adapters and Core resources. Do not call DisposeAsync
from a tracked action, lifecycle or presentation callback; it would await
itself. Host calls on the owning Wisej context, never Task.Run. This is explicitly
not a thread-safe multi-request session. Caller handles FormClosing/unsaved
changes, authentication expiry and browser session-expiry cleanup; no ambient
session, implicit save, retry, or automatic login/session termination.

## Reporting

Source-built optional RDL engine on Wisej uses ReportViewerCore-NT commit
`391bf9a74f7ccfa4f1d5c9fd1add16461cf49de4` (.NET 10, SystemDrawing-NT 4.2.1-beta.16).
The earlier F12 WinForms-NT platform pin and existing Windows diagnostic stay
unchanged until F18. Both still use the same upstream repository, no new PDF
engine. The existing Linux default HTML preview and selectable PDF are retained.
For PDF on non-Windows platforms, the host must opt into the upstream managed
text/PDF backend before creating any reports:

```csharp
if (!OperatingSystem.IsWindows())
    AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
```

This avoids the Windows-only Uniscribe (`usp10.dll`) path. The runtime smoke
host sets the switch at startup when RDL is enabled; Windows retains its
legacy default. The supported managed rendering subset is as documented in F12.
CreatePreview returns an owned form containing either Wisej HtmlPanel or
PdfViewer; direct disposal releases its stream even if FormClosed never runs.

## Runtime verification fixture

The solution includes tests/Passero.Framework.NT.Wisej.RuntimeSmoke. It is
a loopback-only ASP.NET Core application with a server-generated synthetic
identity, transient SQLite file, and mandatory tenant policy. Never deploy this
fixture as an authentication or production host. It checks the real Wisej
control runtime, committed row source, staged conversion and validation errors,
guarded Save, denial, QBE preview/apply, scope teardown and close cancellation.
With EnableRdl=true and ReportViewerCoreRoot pointing to the tested checkout,
the same host generates scoped HTML5/PDF through the real RDL engine and opens
then closes the native preview controls. Browser CI clicks **Run F17** in two
independent browser contexts for each ORM. The standard solution compiles
without requiring the optional reporting source. Run the existing full
CI and LIVE matrix as before; no dependency changes to either ORM.

Example (from solution root, with external RVC checkout and net10 SDK):
```sh
dotnet build tests/Passero.Framework.NT.Wisej.RuntimeSmoke -c Release \
  -p:EnableRdl=true -p:ReportViewerCoreRoot=/absolute/path/ReportViewerCore-NT \
  -p:TargetFrameworks=net10.0 -p:GeneratePackageOnBuild=false
cd tests/Passero.Framework.NT.Wisej.RuntimeSmoke
PASSERO_SMOKE_ORM=Dapper PASSERO_SMOKE_RDLC=/absolute/path/ReportViewerCore-NT/ReportViewerCore.Sample.WinForms/Report.rdlc \
  dotnet bin/Release/net10.0/Passero.Framework.NT.Wisej.RuntimeSmoke.dll
```
Open http://127.0.0.1:5187/Default.html and click Run F17. Set ORM=EF via
PASSERO_SMOKE_ORM for the other engine. Valid Wisej runtime licensing is needed
if the installed package requires it. CI records actual browser and server log
diagnostics and does not skip a failed probe. This is a focused integration
exercise, not the full F19 sample or certification of designer, graphical
fidelity, user-driven gestures for every control, print or deployment.

## Status

Verified on code commit [e98676c](https://github.com/gdelgiovine/PasseroFramework-NT/commit/e98676c747aedf3c30e1cc3e555226fd8a5dae3d): all six workflows passed: [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928247), [F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928290), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928243), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928321), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928357), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52380928340). The full solution CI passed on Linux, Windows and macOS; both Dapper and EF Core passed the two independent Wisej Chromium browser sessions (four total), including scoped HTML5/PDF rendering and preview creation. Non-Windows PDF requires the upstream managed text layout switch at host startup; Windows retains its legacy default. No new WinForms-NT runtime, Core/ORM API or
security policy changes; F18 and F19 remain separate.
