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
    <a href="https://github.com/pataho/FireTime/releases/tag/v0.2.0-alpha.4"><img alt="Hardware alpha 0.2.0-alpha.4" src="https://img.shields.io/badge/alpha-v0.2.0--alpha.4-orange"></a>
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

FireTime is a cross-platform desktop companion for fire sport timing systems. It brings preparation timers, attack results, target health and independent spectator displays into one Czech-language application, with the goal of connecting competition results to other systems.

> [!IMPORTANT]
> **Early development.** The alpha.5 release candidate adds all six LV 4.70 measurement modes. The previously published [v0.2.0-alpha.4 hardware alpha](https://github.com/pataho/FireTime/releases/tag/v0.2.0-alpha.4) supports passive serial reception for LV 4.70, manual update checks with a selectable channel and a single-file Windows installer. Download published builds from [Releases](https://github.com/pataho/FireTime/releases). It is not a production release. The physical timing system remains authoritative.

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
| Optional team/attempt label, result timestamps and stable settings scroll | 0.2.0-alpha.5 |
| 🎯 Four-target status, grouped by lane | Hardware alpha |
| 🛠️ Opt-in diagnostics with received HEX traffic and TXT export | Hardware alpha |
| Last-time recall (A5), unknown communication warning and quick listening | Hardware alpha |
| Independent timer-controlled or classic scoreboard labels | 0.2.0-alpha.2 |
| Modern navigation, action controls and display preferences | 0.2.0-alpha.3 |
| Anomalous target-time configuration warning (FF/F2/F4) | 0.2.0-alpha.3 |
| Manual update availability check with selectable channel in Settings > About | 0.2.0-alpha.4 |

The hardware alpha saves local appearance, preferred serial port, update channel and last window placement. CI also builds a Windows installer and a single Debian/Ubuntu package for the hardware alpha. CSV export is available for completed attempts; alpha.5 includes multi-mode results, mode and rank columns, and optional team/attempt labels. External integrations remain planned.

## 🚀 Getting started

### Download the hardware alpha

Visit the [releases page](https://github.com/pataho/FireTime/releases) for available versioned pre-releases.

- **Windows x64:** portable self-contained application.
- **Linux x64:** portable self-contained application; desktop dependencies may be needed on the target distribution.

The current pre-release includes portable archives, a Windows per-user installer with a single-file application executable, a universal `.deb` for Debian 12/13 and Ubuntu 22.04/24.04/26.04 LTS, and SHA256 checksums. See the [installation guide](docs/installation.md).

### Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and clone the repository.

```bash
git clone https://github.com/pataho/FireTime.git
cd FireTime
dotnet run --project src/FireTime.Desktop
```

The default branch contains the hardware alpha. Choose **Simulace** in **Nastavení** to experiment without connecting a timing device. The simulation demonstrates preparation, the yellow START indicator, captured times and result highlighting. Open **Displeje** for separate scoreboards; press F11 to toggle fullscreen. Each display kind can follow the timer's L/P/C labels or use classic LEVÝ PROUD / PRAVÝ PROUD labels; the choice is saved locally and updates open displays.

## 🔌 Hardware

FireTime is an independent companion application. Its protocol notes distinguish observed behavior from the explanation and clarifications kindly provided by Libor Valeš; they are not official vendor documentation.

The first supported hardware in the alpha is the **LV timing system, version 4.70**, from [casomiry.com](https://casomiry.com/).

| Parameter | Value |
| --- | --- |
| Connection | Serial (COM port on Windows, serial device on Linux) |
| Serial format | 9600 baud, 8N1, no flow control; DTR/RTS disabled |
| Direction | Device → PC (receive only) |
| Verified measurement formats | All six modes on LV 4.70; alpha.5 software acceptance pending |
| Device configuration | Read from the observed startup/configuration sequence |

1. Close any other software using the serial port.
2. Open **Nastavení**, select LV 4.70 and the serial port.
3. Choose **Začít poslouchat**, then switch on the timing device.
4. FireTime marks the device connected after receiving a recognized configuration.
5. On subsequent launches, use **Začít poslouchat** on the dashboard with the saved model and port. Unrecognized communication is highlighted in red until reconnect; inspect Diagnostics for HEX data. The specific unintended FF/F2/F4 target-time configuration values are instead shown as unknown in yellow, preserving synchronization and measurement.

On Debian and Ubuntu, ensure your user has access to the serial device (often via the `dialout` group). A new login may be required after changing group membership.

> [!NOTE]
> The hardware alpha never sends commands to the timer. Running times in the UI are PC-derived display values; only captured timer results are stored as completed attempts. Completed live history is saved locally in `results.json` after each attempt and restored at launch. Simulated history remains in memory. Alpha.5 supports the four relay modes and simultaneous two attacks; hardware acceptance of the new application views is pending. Manual reconnect and serial adapter removal handling are implemented but still require hardware acceptance.

## 🧩 Architecture

FireTime uses C#, .NET 10 and Avalonia with distinct protocol, device, state and UI layers.

| Component | Responsibility |
| --- | --- |
| `FireTime.Protocol` | LV 4.70 protocol decoding and framing in the hardware alpha |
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

## 📚 Documentation

| Resource | Description |
| --- | --- |
| [Architecture](docs/architecture.md) | Design and development decisions |
| [LV 4.70 protocol notes](docs/protocol/lcd466-4.md) | Observed messages and known protocol limitations |
| [Desktop validation](docs/desktop-validation.md) | Build and manual hardware acceptance checklist |
| [Roadmap](docs/roadmap.md) | Development priorities |
| [Changelog](CHANGELOG.md) | Version history |
| [Development guidelines](AGENTS.md) | Repository conventions |
| [Installation and removal](docs/installation.md) | Windows setup, Debian/Ubuntu package and local data cleanup |
| [Brand assets](docs/branding.md) | FireTime logo, app icon and wordmarks |

## 🗺️ What's next?

- Validate display placement and scaling on physical multi-monitor/mixed-DPI setups ([#2](https://github.com/pataho/FireTime/issues/2)), and installation on real Windows, Debian and Ubuntu desktops ([#3](https://github.com/pataho/FireTime/issues/3)).
- Retest serial removal/reconnect, countdown alignment and both first-target orders ([#4](https://github.com/pataho/FireTime/issues/4), [#8](https://github.com/pataho/FireTime/issues/8), [#9](https://github.com/pataho/FireTime/issues/9)).
- Verify external LED display settings and investigate FF/F2/F4 with the display attached ([#11](https://github.com/pataho/FireTime/issues/11), [#16](https://github.com/pataho/FireTime/issues/16)).
- Complete software/hardware acceptance for the newly captured timing modes ([#5](https://github.com/pataho/FireTime/issues/5)).
- Prepare integrations with other competition systems. Manual update checks are implemented as of alpha.4 ([#10](https://github.com/pataho/FireTime/issues/10)); no background checks or automatic installation.

Progress is tracked in [GitHub Issues](https://github.com/pataho/FireTime/issues). The hardware alpha, label-style update, protocol clarification and UI modernization were merged in [PR #6](https://github.com/pataho/FireTime/pull/6), [PR #12](https://github.com/pataho/FireTime/pull/12), [PR #17](https://github.com/pataho/FireTime/pull/17) and [PR #18](https://github.com/pataho/FireTime/pull/18). Alpha.4 includes audited dependency updates ([PR #24](https://github.com/pataho/FireTime/pull/24), [PR #25](https://github.com/pataho/FireTime/pull/25)) and update channels/single-file installer ([PR #26](https://github.com/pataho/FireTime/pull/26)).

## 🤝 Feedback and contributions

Report reproducible bugs or request features through [GitHub Issues](https://github.com/pataho/FireTime/issues). See [CONTRIBUTING.md](CONTRIBUTING.md) for what to include in a report. Please share only sanitized diagnostic excerpts. For security-sensitive reports, follow [SECURITY.md](SECURITY.md) instead of opening a public issue.

## 📄 License

FireTime's original project material is licensed under the **GNU General Public License v3.0 only** ([GPL-3.0-only](LICENSE)), with [additional terms under section 7](ADDITIONAL_TERMS.md).

Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime.

You may use, modify and redistribute the software, including commercially, in accordance with the license. Preserve the attribution to the original project and clearly identify modified versions. See [NOTICE](NOTICE) and [TRADEMARKS.md](TRADEMARKS.md) for attribution and project identity. Third-party components retain their own licenses; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

---

<div align="center">
  <strong>FireTime</strong> · Built for fire sport timing.
</div>

