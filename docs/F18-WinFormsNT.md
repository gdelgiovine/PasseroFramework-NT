# F18 — WinForms-NT desktop integration

WinForms-NT 1.0.0-preview.27, .NET 10. The optional native RDL adapter uses the same pinned upstream source as Wisej (`391bf9a74f7ccfa4f1d5c9fd1add16461cf49de4`). No changes to the Core, database providers or ReportViewerCore-NT repository.

## Edit window lifetime

On the owning UI context, open `WinFormsNtEditSession.OpenAuthenticated(principal, policy, createFactory, tenantClaimType: "tenant")`. The desktop host must supply a trusted principal established by its authentication integration; the scope does not authenticate users or elevate permissions. The factory must bind the exact resulting authorization context. Create ViewModels through `window.Session`, register adapter ownership with `window.Own` (dependencies first), and await work through `window.RunAsync`. Await asynchronous disposal before destroying the window; cancel/defer the initial FormClosing and complete the close after disposal. Do not close from within the tracked action. The scope cancels and waits for tracked work, detaches adapters in reverse order and disposes the Core session, with no implicit save. The host retains factory ownership and must guard its own direct UI events.

The lifecycle implementation is shared with Wisej, preserving each platform's public type. For local reports initialize the upstream managed text layout switch before reports on non-Windows; Windows retains the default backend. The native QBE preview prepares a ReportViewer and supplies the authorized dataset directly, not via a PDF viewer.

## Runtime validation

The F18 matrix runs both ORMs on Linux, Windows and macOS with real WinForms-NT controls and HeadlessPlatform. It checks row authorization, navigation, denial of add/delete, dirty editor validation and save, scoped QBE preview/apply, QBE native report route and actual page rendering, HTML/PDF output and cancel-on-close. The fixture uses an isolated SQLite database and a synthetic authenticated principal, not a production authentication flow. The UI thread explicitly pumps runtime events and async test continuations.

Headless rendering is not graphical desktop certification, nor a designer, focus/keyboard, OS print-dialog, native display, UI AOT or WASM test. Verified on code commit `2e818fd56e1ac70e09463b72c67767612f621de7`: all six [F18 runtime jobs](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52387638257) passed (Dapper and EF Core on Linux, Windows and macOS); all seven PR workflows passed.
