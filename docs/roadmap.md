# Roadmap

## Foundation (implemented)
- Repository conventions and evidence-based protocol documentation.
- Pure configuration/result/target decoders and regression checks.
- CI on Windows/Linux.

## 0.1 — desktop preview (pre-release milestone; remaining manual validation tracked)
- Avalonia shell and design system; Czech dashboard, settings, debug-only logs.
- Demo/replay data and shared state; responsive layout, dark/light themes.
- Independent virtual display windows (LP, PP, combined) with fullscreen and scale-aware rendering; manual monitor placement.
- In-memory demo result history; Windows/Linux desktop build and state checks in CI.

## 0.2 — hardware alpha (alpha.3 desktop and protocol update; hardware verification pending)
- Passive serial transport, conservative streaming decoder and manual reconnect/status handling; validate on hardware. No heartbeat assumed.
- Real LV 4.70 one-attack support. Safely report unsupported messages/modes.
- Hardware test checklist and data fixtures; validate settings readout.

- Independent display options, explicit monitor selection, saved layout and optional classic labels (alpha.2).
- Modern desktop controls and author-confirmed protocol clarifications, with explicit anomaly warnings (alpha.3).
- Durable live attempt history, named competition/training archives and CSV export.
- Windows installer and Debian/Ubuntu package with automated lifecycle checks and published pre-release assets.

## 0.3 — results and displays (planned)
- Complete manual acceptance of existing display and archive features; implement additional modes only as evidence permits.
- Integration design and local event API only after explicit security decisions.

## 0.4 — distribution
- Real Windows/Debian/Ubuntu installation, 4K/mixed-DPI tests and hardware smoke tests.
- Release signing to be decided. Update availability check deferred until the repository is public (issue #10).

Vendor documentation may reorder these stages. No stable release promised until validated.
