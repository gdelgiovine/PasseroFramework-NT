# F19 — Pubs demonstration application

Two actual presentation hosts share the same source for the form, models, typed binding, validation, master/detail queries and transactions. The SQLite database is temporary and seeded per edit window; it is a small Pubs-inspired teaching subset, not the original SQL Server Pubs database. Local fixture identities are not a production authentication solution.

## Run

```sh
dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT
dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT -- --ef
dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT -- --reader
dotnet run --project samples/Passero.Framework.NT.Pubs.Wisej
```

Open http://127.0.0.1:5189/Default.html. For Wisej use environment variables `PASSERO_PUBS_ORM=EF` and/or `PASSERO_PUBS_READER=1` before starting the process. The host listens only on loopback. A fresh database is created for each form.

- Three tabs: publishers, titles, sales; explicit master/detail buttons scope the next tab to the selected parent.
- Real DataNavigator toolbar, editable form, committed-row grid (double-click to select), DataAnnotations validation and typed parsing.
- QBE searches preserve the current parent scope; All records removes the scope.
- Add catalogue commits publisher, title and sale in one Unit of Work with dependent keys.
- Reader mode has no mutation grants; editors must save or undo before switching scope.
- Optional title report builds with `-p:EnableRdl=true -p:ReportViewerCoreRoot=/absolute/path/to/ReportViewerCore-NT` using the existing report adapters. The RDLC template is adapted from the ReportViewerCore-NT sample at commit 391bf9a74f7ccfa4f1d5c9fd1add16461cf49de4 (MIT). Without the optional dependency, report controls are omitted.
- Smoke tests: real WinForms-NT headless controls on Linux, Windows and macOS, and Wisej with Playwright on Windows and Ubuntu 24.04, both ORMs. No video capture.

Verified at `ceac73b`: 8/8 workflows passed; all four F19 Wisej browser jobs passed with normal pointer interaction. The original F19 report was not exercised at that commit. The framework Core is unchanged.

## F19.1 — reporting regression

The separate `F19.1 Pubs reporting integration` workflow builds the optional RDL feature from the existing pinned ReportViewerCore-NT source. Both ORMs exercise the actual Pubs title report: publisher scope, additional QBE filtering, typed computed values, HTML and PDF, and native preview controls. WinForms-NT additionally waits for native report rendering and checks page count. Six desktop jobs on Linux/Windows/macOS and four Wisej browser jobs on Linux/Windows are configured. The original report-free smoke jobs remain unchanged. No video or physical printing. Verified on [2c75c5b](https://github.com/gdelgiovine/PasseroFramework-NT/commit/2c75c5bb4dcf99fc3ff52a8cc3ec5df15e0ec4a3): all nine workflows passed ([F21 NuGet packages and consumers](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572224), [F04.1 deployment and benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572057), [F12 ReportViewerCore-NT source build](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572004), [F17 Wisej runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572039), [F19 Pubs Wisej runtime](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572053), [LIVE database integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572064), [.NET 10 CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572213), [F19.1 Pubs reporting integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572117), [F18 WinForms-NT runtime integration](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52486572168)); F19.1 reporting 10/10 jobs passed (six WinForms-NT, four Wisej).
