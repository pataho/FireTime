# FireTime

Desktop software for fire sport timing, virtual scoreboards and results integration.

**Status:** early development; no production release yet. First target hardware: LV timing system (casomiry.com), version 4.70 as reported by the owner. The physical timer remains authoritative.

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
dotnet build src/FireTime.Protocol/FireTime.Protocol.csproj
dotnet run --project tests/FireTime.Protocol.Checks/FireTime.Protocol.Checks.csproj
```

The initial protocol library contains pure decoders for verified messages, not a serial service or finished GUI.

## Documentation
- [Architecture and decisions](docs/architecture.md)
- [LV 4.70 protocol](docs/protocol/lcd466-4.md)
- [Development roadmap](docs/roadmap.md)
- [Contribution and development rules](AGENTS.md)

The project is private. No public licensing decision has been made.
