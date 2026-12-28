# WinForms-NT SSRS renderer and presenter

Use the source project from https://github.com/gdelgiovine/ReportViewerCore-NT
at commit 2d77fa93bb14cc66f66e42ab1fa6c22fcf5a3918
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
