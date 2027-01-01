<div align="center">
  <h1>
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="src/FireTime.Desktop/Assets/firetime-wordmark-dark.png">
      <img src="src/FireTime.Desktop/Assets/firetime-wordmark-light.png" alt="FireTime" width="460">
    </picture>
  </h1>
  <p><strong>Fire sport timing, live scoreboards &amp; results integration.</strong></p>
  <p>
    <a href="https://github.com/pataho/FireTime/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/pataho/FireTime/actions/workflows/ci.yml/badge.svg?branch=main"></a>
    <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&amp;logoColor=white">
    <img alt="Avalonia" src="https://img.shields.io/badge/UI-Avalonia-6F42C1">
    <img alt="Windows and Linux" src="https://img.shields.io/badge/platform-Windows%20%7C%20Linux-2474A6">
    <a href="https://github.com/pataho/FireTime/releases"><img alt="Stable 0.2.0" src="https://img.shields.io/badge/Stable-v0.2.0-brightgreen"></a>
  </p>
  <p>
    <a href="#-features">Features</a> ·
    <a href="#-getting-started">Getting started</a> ·
    <a href="#-hardware">Hardware</a> ·
    <a href="#-documentation">Documentation</a> ·
    <a href="https://github.com/pataho/FireTime/issues">Issues</a>
  </p>
</div>

---

FireTime is a cross-platform desktop companion for fire sport timing systems. It brings preparation timers, attack results, target health and independent spectator displays into one desktop application, with the goal of connecting competition results to other systems.

> [!IMPORTANT]
> **Stable 0.2.0.** All six LV 4.70 modes were physically exercised; focused regression and native installation tests were accepted on prior builds, and the maintainer accepted RC.1. Long-duration competition testing and native Linux upgrades remain deferred. The physical timer remains authoritative. Download published builds from [Releases](https://github.com/pataho/FireTime/releases).

## ✨ Features

| Feature | Availability |
| --- | --- |
| ⏱️ Preparation countdown, live elapsed time and captured results | Preview & hardware alpha |
| 🖥️ Independent LP, PP and combined fullscreen scoreboards | Preview & hardware alpha |
| 🎨 Responsive desktop UI, light and dark themes | Preview & hardware alpha |
| 📋 Durable live result history, named competition/training archives and decisive time highlighting | Hardware alpha |
| Selectable result cards, confirmed history/archive deletion and CSV export | Hardware alpha |
| 🔌 Serial port selection and automatic configuration synchronization | Hardware alpha |
| 🛣️ One-attack mode, automatic physical lane selection and both current times | Hardware alpha |
| Four relay modes and simultaneous two-attack mode | 0.2.0-alpha.5 (hardware captures verified; software acceptance pending) |
| Optional and editable team/attempt label, recorded model, result timestamps and stable settings scroll | 0.2.0-alpha.5 |
| Six-mode simulation and version-specific device profiles | 0.2.0-alpha.5 (LV 4.70 only) |
| 🎯 Four-target status, grouped by lane | Hardware alpha |
| 🛠️ Opt-in diagnostics with received HEX traffic and TXT export | Hardware alpha |
| Last-time recall (A5), unknown communication warning and quick listening | Hardware alpha |
| Independent timer-controlled or classic scoreboard labels | 0.2.0-alpha.2 |
| Modern navigation, action controls and display preferences | 0.2.0-alpha.3 |
| Unknown configuration warning and exact observed transition pairs | 0.2.0-beta.1 |
| Manual update availability check with selectable channel in Settings > About | 0.2.0-alpha.4 |
| Czech/English UI, persistent language choice (applied at next launch) | 0.2.0-alpha.6 |
| Partial independent-lane results on explicit reset, confirmed individual attempt deletion, mode-aware virtual displays | 0.2.0-beta.1 |
| Ordered serial shutdown, protected data and export destinations | 0.2.0-beta.1 |

FireTime saves local appearance, language, preferred serial port, update channel and last window placement. CI also builds a Windows installer and a single Debian/Ubuntu package for hardware releases. CSV export includes only captured completed lanes (including those in partial attempts), with multi-mode results, mode and rank columns, recorded device model and optional editable team/attempt labels. RC.1 appends a Czech attempt-status column (complete or partial); ranks refer only to captured lanes. External integrations remain planned.

## 🚀 Getting started

### Download FireTime

Visit the [releases page](https://github.com/pataho/FireTime/releases) for available releases.

- **Windows x64:** portable self-contained application.
- **Linux x64:** portable self-contained application; desktop dependencies may be needed on the target distribution.

The stable release includes portable archives, a Windows per-user installer with a single-file application executable, a universal `.deb` for Debian 12/13 and Ubuntu 22.04/24.04/26.04 LTS, and SHA256 checksums. See the [installation guide](docs/installation.md).

### Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) version pinned in [global.json](global.json) and clone the repository.

```bash
git clone https://github.com/pataho/FireTime.git
cd FireTime
dotnet run --project src/FireTime.Desktop
```

The default branch contains the last approved release. Choose the application language in Settings > Application (applied at next launch). Choose **Simulace** in **Nastavení** to experiment without connecting a timing device. The simulation demonstrates preparation, the yellow START indicator, captured times and result highlighting. In alpha.5, it offers all six modes and isolated in-memory history. Open **Displeje** for separate scoreboards; press F11 to toggle fullscreen. Each display kind can follow the timer's L/P/C labels or use classic LEVÝ PROUD / PRAVÝ PROUD labels; the choice is saved locally and updates open displays.

## 🔌 Hardware

FireTime is an independent companion application. Its protocol notes distinguish observed behavior from the explanation and clarifications kindly provided by Libor Valeš; they are not official vendor documentation.

The supported hardware is the **LV timing system, version 4.70**, from [casomiry.com](https://casomiry.com/).

| Parameter | Value |
| --- | --- |
| Connection | Serial (COM port on Windows, serial device on Linux) |
| Serial format | 9600 baud, 8N1, no flow control; DTR/RTS disabled |
| Direction | Device → PC (receive only) |
| Verified measurement formats | All six modes on LV 4.70; physical testing recorded; focused later regression accepted |
| Device configuration | Read from the observed startup/configuration sequence |

1. Close any other software using the serial port.
2. Open **Nastavení**, select LV 4.70 and the serial port.
3. Choose **Začít poslouchat**, then switch on the timing device.
4. FireTime marks the device connected after receiving a recognized configuration.
5. On subsequent launches, use **Začít poslouchat** on the dashboard with the saved model and port. Unrecognized communication is highlighted in red until reconnect; inspect Diagnostics for HEX data. If the timer is already on and no configuration arrives, enter and exit its menu while idle. The exact observed A1/F4, A2/FF, A1/D4 and A2/DF transitions are recognized; unclassified values such as F2 remain unknown in yellow.

On Debian and Ubuntu, ensure your user has access to the serial device (often via the `dialout` group). A new login may be required after changing group membership.

> [!NOTE]
> FireTime never sends commands to the timer. Running times in the UI are PC-derived display values; only captured timer results supply official times. Explicit reset saves completed independent lanes as a partial attempt; unfinished lanes are not stored or recalled. Completed and partial live history is saved locally in `results.json`; RC.1 keeps a rolling previous archive and up to seven daily recovery points (see [recovery instructions](docs/installation.md#automatic-results-backups-and-recovery)). Simulation remains in memory. Back up the archive before upgrading or downgrading (Beta.1 uses schema 4). Manual reconnect, serial adapter removal and post-fix physical acceptance remain tracked in [#20](https://github.com/pataho/FireTime/issues/20).

## 🧩 Architecture

FireTime uses C#, .NET 10 and Avalonia with distinct protocol, device, state and UI layers.

| Component | Responsibility |
| --- | --- |
| `FireTime.Protocol` | Device-neutral timing contracts, version-specific profiles and LV 4.70 wire decoding |
| `FireTime.Core` | Session state, timing snapshots and attempt results |
| `FireTime.Desktop` | Dashboard, settings, diagnostics and virtual displays |
| `FireTime.Devices` | Receive-only serial transport (hardware alpha) |

### Development checks

```bash
dotnet build src/FireTime.Desktop
dotnet run --project tests/FireTime.Protocol.Checks
dotnet run --project tests/FireTime.Core.Checks
```

GitHub Actions runs build and regression checks on Windows and Linux, plus package lifecycle checks in Debian 12/13 and Ubuntu 22.04/24.04/26.04 LTS containers.

## Security and supply chain

CI checks locked NuGet dependencies, pull request dependency changes and workflow security. CycloneDX inventories and Grype reports cover Windows/Linux flat publish payloads and Windows single-file bundle inputs. Scan execution must succeed before future release provenance and publication; vulnerability findings remain report-only pending review. Existing 0.2.0 downloads retain SHA256 verification and are not retroactively attested. See [security maintenance](docs/security.md) and [private vulnerability reporting](SECURITY.md).

## 📚 Documentation

| Resource | Description |
| --- | --- |
| [Architecture](docs/architecture.md) | Design and development decisions |
| [LV 4.70 protocol notes](docs/protocol/lv-4.70.md) | Observed messages and known protocol limitations |
| [Desktop validation](docs/desktop-validation.md) | Build and manual hardware acceptance checklist |
| [Roadmap](docs/roadmap.md) | Development priorities |
| [Changelog](CHANGELOG.md) | Version history |
| [Development guidelines](AGENTS.md) | Repository conventions |
| [Installation and removal](docs/installation.md) | Windows setup, Debian/Ubuntu package and local data cleanup |
| [Brand assets](docs/branding.md) | FireTime logo, app icon and wordmarks |

## 🗺️ What's next?

- **Alpha.5:** hardware alpha with ongoing practical acceptance; remaining physical checks continue into beta.1.
- **Alpha.6:** final feature alpha with Czech/English application localization ([#31](https://github.com/pataho/FireTime/issues/31)); see [localization](docs/localization.md).
- **Beta.1:** feature freeze; focused hardware, data-integrity, desktop and packaging validation.
- **Beta.2:** version header and dropdown styling fixes ([#69](https://github.com/pataho/FireTime/issues/69), [#70](https://github.com/pataho/FireTime/issues/70)); no timing changes.
- **0.2.0:** first stable hardware release; future development and field acceptance tracked in GitHub Issues.

See the [roadmap](docs/roadmap.md) and [release tracker #39](https://github.com/pataho/FireTime/issues/39). Detailed physical acceptance is tracked in [#20](https://github.com/pataho/FireTime/issues/20). LV 4.70 remains the only supported timing-device profile. New devices and modes require real hardware evidence; no TCP/UDP or integration API is planned for 0.2.0.

## 🤝 Feedback and contributions

Report reproducible bugs or request features through [GitHub Issues](https://github.com/pataho/FireTime/issues). See [CONTRIBUTING.md](CONTRIBUTING.md) for what to include in a report. Please share only sanitized diagnostic excerpts. For security-sensitive reports, follow [SECURITY.md](SECURITY.md) instead of opening a public issue.

## Code signing policy

FireTime's current public Windows builds are unsigned. The project is preparing to apply for free open-source signing through SignPath Foundation. See the [code signing policy and privacy statement](CODE_SIGNING.md) for the planned approval process and how the application handles local data and network requests.

## 📄 License

FireTime's original project material is licensed under the **GNU General Public License v3.0 only** ([GPL-3.0-only](LICENSE)), with [additional terms under section 7](ADDITIONAL_TERMS.md).

Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime.

You may use, modify and redistribute the software, including commercially, in accordance with the license. Preserve the attribution to the original project and clearly identify modified versions. See [NOTICE](NOTICE) and [TRADEMARKS.md](TRADEMARKS.md) for attribution and project identity. Third-party components retain their own licenses; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

---

<div align="center">
  <strong>FireTime</strong> · Built for fire sport timing.
</div>

