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

Discuss larger changes in an issue before implementing them. Keep changes focused, use a feature branch and open a pull request. Read [AGENTS.md](AGENTS.md) for development conventions and [protocol field notes](docs/protocol/lv-4.70.md) for the distinction between observations and unverified assumptions.

Use .NET 10 and run:

```bash
dotnet build src/FireTime.Desktop
dotnet run --project tests/FireTime.Protocol.Checks
dotnet run --project tests/FireTime.Core.Checks
```

Add regression checks for newly observed protocol behavior. Keep the hardware connection receive-only unless a separately reviewed and verified change explicitly permits transmission. Never synthesize official results. Update the relevant documentation and identify untested behavior.

By submitting a contribution for inclusion in FireTime, you agree to license your contribution under [GPL-3.0-only](LICENSE) and the [additional terms](ADDITIONAL_TERMS.md), to the extent you have authority to do so. Only submit material you have the right to share, and preserve third-party notices where applicable.

## Dependency updates

Dependabot checks NuGet packages and GitHub Actions weekly. Related Avalonia version updates are grouped to keep the framework packages aligned. All dependency PRs require manual review and passing CI; do not enable automatic merging. For NuGet updates, review the exact resolved publish graph, upstream license and notice documents, and update the audited dependency list in the notice collector when appropriate. A packaging check may reject a newly resolved, unreviewed version; review that version rather than bypassing the check. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [AGENTS.md](AGENTS.md).


All projects use committed `packages.lock.json` files for the two supported RIDs alongside the normal net10.0 graph. CI uses locked restore, and repository NuGet sources are restricted to NuGet.org. For an intentional dependency change, run `dotnet restore --use-lock-file --force-evaluate -p:RestoreLockedMode=false` for every project under `src/` and `tests/` (from the repository root, passing the project path). The SDK is pinned in `global.json` because its single-file tooling adds an SDK-version-dependent NuGet reference. Refresh the Windows installer graph separately using the same SDK (including during SDK upgrades):
```bash
dotnet restore src/FireTime.Desktop/FireTime.Desktop.csproj --runtime win-x64 -p:Configuration=Release -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=embedded -p:RestoreLockedMode=false --use-lock-file --force-evaluate
```
This produces separate `packages.singlefile.lock.json` files for the Desktop project and its project references. Review and commit every resulting lock file together with the project changes; never hand-edit content hashes. Re-run locked restore, tests and published dependency/license review. GitHub Actions use verified full commit SHAs with version comments; update via reviewed Dependabot PRs.
