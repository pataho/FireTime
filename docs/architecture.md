# Architecture and decisions

## Product scope
FireTime complements a physical timer rather than replacing its measurement. Start/reset/finish events originate from hardware. The first release is a timing companion, not a complete competition administration system. The first target device is LV (casomiry.com), version 4.70 as reported by the owner. Earlier LCD466/4 naming was based on the original product reference; do not infer cross-version compatibility. Keep the driver version-aware.

## Planned boundaries
- **FireTime.Protocol** (created): pure, framework-independent wire-format decoders, typed values, evidence-backed test vectors.
- **FireTime.Devices**: transport abstraction, serial discovery and asynchronous RX, replay/simulator source, framing with bounded buffering and explicit recovery.
- **FireTime.Core** (demo state implemented): session and attempt state, configuration snapshots, observable events, authoritative integer milliseconds, connection/stale status.
- **FireTime.Desktop** (preview implemented in code-only controls, MVVM separation planned as complexity grows): Avalonia desktop shell, Czech labels, responsive light/dark theme, dashboard, results, configuration and opt-in debug.
- **Virtual displays**: independent windows subscribing to the shared demo session (implemented); immutable live snapshots, selectable screen, layout, font/theme, geometry persistence and explicit stale indicator are planned.
- **FireTime.Storage / Integrations** (later): SQLite for attempts, CSV export and versioned event schema/local API. No network listener by default; decide authorization before exposing one.

Dependency direction: Desktop -> Core -> protocol/device abstractions; infrastructure implements abstractions. Pure decoding has no dependency on GUI, serial APIs or database. Keep I/O cancellation explicit. Preserve original bytes and receive timestamps in opt-in diagnostics; use integer milliseconds for results.

## UI decisions
Czech-first; avoid HEX/COM details in normal views except understandable connection status. User selects serial device in Settings (Windows COM ports, Linux /dev/tty*). Read hardware configuration separately from preferences; do not offer unsupported writes. Handle unknown configuration, disconnected/stale values, incomplete attempts, and unverified modes explicitly. Design for keyboard access, large digits, 4K, mixed-DPI displays and scalable windows. Simulator visibly marked; never mix demo and live results.

## Distribution
Target .NET 10 and Avalonia; Avalonia 11.3.23 is pinned for the desktop preview; select and pin a serial dependency when transport is implemented. Initial Windows x64/debian amd64. Self-contained packages planned: Windows installer and Debian .deb, desktop entry and icon; non-root installation/runtime where feasible, Linux serial group permissions documented. CI on Windows/Linux; validate on actual Debian and real hardware, including multi-monitor and reconnect, before release. Version via SemVer, pre-releases until verified. No auto-update mechanism chosen yet.

## Decisions pending
Exact supported Debian releases, installer technology, settings/data location schema, localization tooling, integration interface and authentication, release signing, license and support for other timing devices.
