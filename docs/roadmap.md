# Roadmap

## Foundation (implemented)
- Repository conventions and evidence-based protocol documentation.
- Pure configuration/result/target decoders and regression checks.
- CI on Windows/Linux.

## 0.1 — desktop preview (implemented)
- Czech Avalonia shell, responsive light/dark theme, simulation and replay data.
- Independent, fullscreen virtual displays and in-memory demo result history.

## 0.2 — hardware alpha (alpha.5 release candidate; acceptance ongoing)
- Passive serial transport, conservative streaming decoder, configuration synchronization and manual reconnect/status handling. No heartbeat assumed.
- LV 4.70 one-attack support on both physical lanes; alpha.5 adds four relay modes and simultaneous two attacks from verified hardware captures.
- Independent virtual display options, explicit monitor selection, saved layout and optional classic labels.
- Durable live attempt history, named competition/training archives, confirmed deletion and CSV export; selectable result and diagnostic text.
- Modern desktop controls and author-confirmed protocol clarifications, with explicit anomaly warnings (alpha.3).
- Manual GitHub release availability check with selectable Release/Pre-release channel in Settings > About (alpha.4; issue #10).
- Windows installer and Debian/Ubuntu package with automated lifecycle checks, checksums and distribution license notices from alpha.3. Alpha.4 uses an official self-contained .NET single-file Windows installer with separate legal documents; owner-confirmed Windows installation and timer communication.

### Alpha.5 development

- Integrate the verified two-attack and independent relay-lane captures ([#5](https://github.com/pataho/FireTime/issues/5)); complete physical application acceptance.
- Version-specific decoder profiles select the actual receive strategy ([#28](https://github.com/pataho/FireTime/issues/28)); LV 4.70 is the only supported profile. LV 4.57 is not yet verified.
- Optional team/attempt labels, mode-aware results and displays, schema-3 history, CSV mode/rank fields and settings scroll preservation.

### Remaining acceptance of existing features
- Physical monitor placement, scaling and mixed-DPI displays (issue #2).
- Remaining interactive installation/removal acceptance, including real Debian/Ubuntu desktops (issue #3).
- Serial removal and manual reconnect, countdown and first-target order retests (issues #4, #8, #9).
- Test physical external LED settings, persistence and unintended FF/F2/F4 values with the external display attached (issues #11, #16).
- Complete the [desktop and hardware checklist](desktop-validation.md), including archive safeguards and copy/export behavior.

## 0.3 — results and displays (planned)
- Complete hardware acceptance for the two-attack and relay-mode application views (issue #5).
- Integration design and local event API only after explicit security decisions.

## 0.4 — distribution (planned)
- Release signing to be decided.

The order may change with new hardware evidence. No stable release promised until validated. See [Releases](https://github.com/pataho/FireTime/releases) for published builds.

