# Contributing to FireTime

FireTime is a Czech-language desktop application for fire sport timing. The project is in hardware alpha; input from timing-device owners and testers is welcome.

## Reporting problems

Search existing [issues](https://github.com/pataho/FireTime/issues) before creating a new one. Czech or English reports are welcome. Include:

- FireTime version, operating system and architecture.
- Simulation or connected hardware; if applicable, the model, reported version and timing mode.
- Steps to reproduce, expected behavior and actual behavior.
- For serial protocol problems, a minimal sanitized HEX excerpt and corresponding device behavior.

Remove personal information, competition records and credentials from screenshots, logs and diagnostic exports. Do not upload proprietary vendor programs or extracted assemblies. Report security issues according to [SECURITY.md](SECURITY.md).

## Development

Discuss larger changes in an issue before implementing them. Keep changes focused, use a feature branch and open a pull request. Read [AGENTS.md](AGENTS.md) for development conventions and [protocol field notes](docs/protocol/lcd466-4.md) for the distinction between observations and unverified assumptions.

Use .NET 10 and run:

```bash
dotnet build src/FireTime.Desktop
dotnet run --project tests/FireTime.Protocol.Checks
dotnet run --project tests/FireTime.Core.Checks
```

Add regression checks for newly observed protocol behavior. Keep the hardware connection receive-only unless a separately reviewed and verified change explicitly permits transmission. Never synthesize official results. Update the relevant documentation and identify untested behavior.

By submitting a contribution for inclusion in FireTime, you agree to license your contribution under [GPL-3.0-only](LICENSE) and the [additional terms](ADDITIONAL_TERMS.md), to the extent you have authority to do so. Only submit material you have the right to share, and preserve third-party notices where applicable.
