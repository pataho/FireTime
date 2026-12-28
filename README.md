# FireTime

Desktop software for fire sport timing, virtual scoreboards and results integration.

**Status:** 0.1.0 desktop pre-release; simulation only, not for production competition timing. First target hardware: LV timing system (casomiry.com), version 4.70 as reported by the owner. The physical timer remains authoritative.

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

The preview starts in simulation mode. Start a demo attempt to see the configured preparation countdown (3:00), a simulated start after five seconds, estimated PC elapsed times, and the captured LV 4.70 results PP 6.808 s and LP 12.814 s in real time. The start indicator is yellow for 1.2 seconds. Running times are distinguished by phase and color rather than approximation symbols; PC-derived values are never saved as results. Open independent scoreboards in Displeje; use F11 to toggle fullscreen. Diagnostics is opt-in in Nastavení. Results are in-memory demo data, not official results. No COM port is opened and no data is transmitted. Hardware I/O, installers and persistent settings are future work.

[Manual preview validation](docs/desktop-validation.md) records completed and remaining checks. Download portable self-contained builds from the private [GitHub Releases](https://github.com/pataho/FireTime/releases) page when published; no installer yet.

## Documentation
- [Architecture and decisions](docs/architecture.md)
- [LV 4.70 protocol](docs/protocol/lcd466-4.md)
- [Development roadmap](docs/roadmap.md)
- [Contribution and development rules](AGENTS.md)

The project is private. No public licensing decision has been made.
