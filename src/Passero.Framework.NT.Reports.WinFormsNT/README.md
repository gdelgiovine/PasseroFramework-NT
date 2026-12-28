# WinForms-NT SSRS renderer and presenter

Use the source project from https://github.com/gdelgiovine/ReportViewerCore-NT
at commit 74e5d7886c75cc57aaa0d7bd55a5716409d47466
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

This pinned revision is the proposed fix in [ReportViewerCore-NT PR #1](https://github.com/gdelgiovine/ReportViewerCore-NT/pull/1).
The original source revision built but failed local CSV rendering on Linux with
PlatformNotSupportedException from WindowsIdentity.GetCurrent().
The fix preserves Windows identity and uses Environment.UserName on other platforms.
