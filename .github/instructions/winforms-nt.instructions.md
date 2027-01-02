---
description: "WinForms-NT UI, desktop devices and designers"
applyTo: "src/Passero.Framework.NT.*WinFormsNT/**,src/Shared.UI/**,samples/Passero.Framework.NT.*WinFormsNT/**,samples/Shared.*.UI/**,tests/Passero.Framework.NT.*WinFormsNT*/**"
---

- Preserve NT platform boundaries; do not assume Windows-only WinForms or physical COM ports are available on every target.
- Keep design-time constructors free of device, database and network side effects; use actual owning-project Designer.cs conventions.
- Preserve async lifecycle, port reservation and disposal; browser targets must respect browser serial permissions. Consult `docs/F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md`.
- Validate shared behavior on both UIs; report physical device and interactive designer checks separately from automated smoke tests.
