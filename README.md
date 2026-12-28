# FireTime

Desktop software for fire sport timing, virtual scoreboards and results integration.

**Status:** 0.2.0-alpha.1 hardware alpha in development; 0.1.0 is the simulation-only preview milestone. No production release yet. First target hardware: LV timing system (casomiry.com), version 4.70 as reported by the owner. The physical timer remains authoritative.

## Product direction
- Native-style cross-platform desktop UI (Avalonia / C#, .NET 10).
- Windows and Debian Linux; responsive layouts, HiDPI/4K, multiple displays.
- Independent configurable scoreboard windows with fullscreen mode.
- Device settings readout, target diagnostics, attempts and results, later external integrations.
- Raw serial traffic and protocol tools in an opt-in debug area, not the normal dashboard.
- Passive receive only until a documented and hardware-tested TX protocol exists.

## Development
Install the .NET 10 SDK. From the repository root:

```sh
dotnet build src/FireTime.Desktop/FireTime.Desktop.csproj
dotnet run --project tests/FireTime.Protocol.Checks/FireTime.Protocol.Checks.csproj
dotnet run --project tests/FireTime.Core.Checks/FireTime.Core.Checks.csproj
dotnet run --project src/FireTime.Desktop/FireTime.Desktop.csproj
```

The app starts disconnected in live mode. In Nastavení select LV 4.70 and a serial port (COM10 in the owner's setup), choose Začít poslouchat, and then power on the timer. The app recognizes the observed configuration burst before marking it connected. To simulate, disconnect first and choose Simulace. Start a demo attempt to see the preparation countdown (configured 3:00, displayed from 2:59), a simulated start after five seconds, estimated PC elapsed times, and the captured LV 4.70 results PP 6.808 s and LP 12.814 s in real time. The start indicator is yellow for 1.2 seconds. Running times are distinguished by phase and color rather than approximation symbols; PC-derived values are never saved as results. Open independent scoreboards in Displeje; use F11 to toggle fullscreen. Diagnostics is opt-in in Nastavení. Simulation results are in-memory demo data, separate from live results. Live results are also in-memory and hardware validation is pending. Live mode opens the selected port only on explicit request (9600 8N1, no flow control or transmitted data). Close other programs using the port first. On Debian, the logged-in user needs permissions to the selected serial device (often the dialout group; log out and back in after changes). Only one-attack results are supported, including automatic selection between physical lanes 1 and 2 (L1/P1 or L2/P2) from the first observed result. Hardware verification, installers and persistent settings remain pending.

[Manual preview validation](docs/desktop-validation.md) is required before accepting this alpha.

## Documentation
- [Changelog](CHANGELOG.md)
- [Architecture and decisions](docs/architecture.md)
- [LV 4.70 protocol](docs/protocol/lcd466-4.md)
- [Development roadmap](docs/roadmap.md)
- [Contribution and development rules](AGENTS.md)

The project is private. No public licensing decision has been made.
