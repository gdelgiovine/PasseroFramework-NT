---
description: "Wisej.NET 4.1 UI and shared RAD"
applyTo: "src/Passero.Framework.NT.*Wisej/**,src/Shared.UI/**,samples/Passero.Framework.NT.*Wisej/**,samples/Shared.*.UI/**,tests/Passero.Framework.NT.*Wisej*/**"
---

- Preserve Wisej.NET 4.1, browser/session lifetimes, UI dispatch and designer support; do not introduce 4.2 dependencies.
- Keep shared UI aligned with WinForms-NT: ActiveViewModel, binding, DataNavigator, QBE and field authorization.
- Preserve browser scanner user gestures, permission, same-page exclusivity and session isolation. Never open a server COM port as a client Web Serial substitute.
- Test runtime and design-time boundaries separately; inspect `docs/manual/05-UI-and-binding.md`.
