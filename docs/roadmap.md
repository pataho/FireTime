# Roadmap

## Foundation (current)
- Repository conventions and evidence-based protocol documentation.
- Pure configuration/result/target decoders and regression checks.
- CI on Windows/Linux.

## 0.1 — desktop preview
- Avalonia shell and design system; Czech dashboard, settings, debug-only logs.
- Demo/replay data and shared state; responsive layout, dark/light themes.
- Virtual display window with fullscreen and scale-aware rendering.

## 0.2 — hardware alpha
- Serial transport and robust streaming decoder, reconnect and status handling.
- Real LCD466/4 one-attack support. Safely report unsupported messages/modes.
- Hardware test checklist and data fixtures; validate settings readout.

## 0.3 — results and displays
- Multiple configurable virtual display windows, monitor selection and persisted layout.
- Attempt history and durable storage/export, verified additional modes as tests permit.
- Integration design and local event API only after explicit security decisions.

## 0.4 — distribution
- Windows installer and Debian .deb packaging, CI artifacts and versioning.
- Real Windows/Debian installation, 4K/mixed-DPI tests and hardware smoke tests.
- Release signing and update strategy to be decided.

Vendor documentation may reorder these stages. No release promised until validated.
