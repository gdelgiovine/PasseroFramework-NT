# WinForms-NT SSRS renderer and presenter

Use the source project from https://github.com/gdelgiovine/ReportViewerCore-NT
at commit 0f23b029c8c5d284308767403a2c821a2e52b014
(version 15.1.34, WinForms-NT preview.23). Clone it next to PasseroFramework-NT
or provide its absolute path as the MSBuild property ReportViewerCoreRoot.
The standard solution intentionally does not include this optional project
because it requires an external checkout.

```bash
dotnet build src/Passero.Framework.NT.Reports.WinFormsNT -c Release \
  -p:ReportViewerCoreRoot=/path/to/ReportViewerCore-NT \
  -p:TargetFrameworks=net10.0 -p:GeneratePackageOnBuild=false
```

Source reference only (no copied ReportViewer sources or redistributed package).
Consult that repository's licensing notes and platform limitations before deployment.

This pin is [ReportViewerCore-NT PR #3](https://github.com/gdelgiovine/ReportViewerCore-NT/pull/3), including PR #1.
The original source revision built but failed local CSV rendering on Linux with
PlatformNotSupportedException from WindowsIdentity.GetCurrent().
The fix preserves Windows identity and uses Environment.UserName on other platforms.

For the experimental native Linux viewer and vector PDF path, opt in before
creating any reports:

```csharp
AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
```

This supports horizontal Latin LTR report text, not full RTL, vertical text or
search highlighting. Windows uses the unchanged legacy path by default.
