# UI runtime diagnostics

Run **F17 Wisej runtime integration** and **WinForms-NT UI diagnostics (screenshots and video)** from Actions (workflow_dispatch). The workflows use the same pinned runtime and ReportViewerCore-NT as the normal smoke tests. Both use disposable SQLite data and synthetic test identities, no external database credentials.

- Wisej: two independent Chromium contexts per ORM, stage snapshots for navigation, pending edit, validation, save, QBE criteria, results, Query Builder. First context records WebM. All contexts must finish the test; screenshots and logs are uploaded even on failure. Capture pauses deliberately allow the actual UI to paint.
- WinForms-NT: X11 under Xvfb, 1280x800. FFmpeg records actual desktop MP4 and takes PNGs at the same operation stages plus QBE report criteria and native ReportViewer. Smoke uses native X11 only in the diagnostic environment; normal F18 matrix remains headless on Linux/Windows/macOS.
- Artifacts named by ORM, retained 14 days. Recordings use real controls, not mockups; they do not prove all desktop OS or browser graphical parity.
- Earlier branch references: [Wisej capture](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52385766560), [WinForms-NT capture](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52388869471). Integrated workflow results pending.

F18.1 adds capture of the actual QBE Export tab as well.
