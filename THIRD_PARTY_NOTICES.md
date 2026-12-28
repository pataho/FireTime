# Third-party notices

FireTime's original project material is licensed under GPL-3.0-only with the additional terms in ADDITIONAL_TERMS.md. Third-party components are distributed under their own respective licenses; those terms and copyright notices are preserved separately below. This list describes the audited packages from Windows x64 and Linux x64 self-contained builds. It does not relicense third-party software.

The `third-party/` directory contains upstream license and notice documents, copied without rewriting their contents. CI additionally generates `third-party/RESOLVED-PACKAGES.md` from the actual published dependency manifest and copies legal documents from the corresponding restored NuGet packages into `third-party/packages/`. Some upstream notice documents also cover components not used on every platform. A new dependency or an unreviewed version must be reviewed before release; the .NET 10 runtime patch version may vary provided its own license and third-party notices are available.

| Package group | Audited version | Declared package license | Upstream legal documents |
| --- | --- | --- | --- |
| Avalonia, Desktop, FreeDesktop, Native, Remote.Protocol, Skia, Themes.Fluent, Win32, X11 | 11.3.23 | MIT | [License](third-party/avalonia/LICENSE.txt), [notice](third-party/avalonia/NOTICE.md) — [upstream tag](https://github.com/AvaloniaUI/Avalonia/tree/11.3.23) |
| Avalonia.Angle.Windows.Natives | 2.1.25547.20250602 | BSD-3-Clause | [License](third-party/angle/LICENSE.txt) — [package license](https://www.nuget.org/packages/Avalonia.Angle.Windows.Natives/2.1.25547.20250602/License) |
| SkiaSharp and NativeAssets.Linux/Win32 | 2.88.9 | MIT | [License](third-party/skia-harfbuzz/LICENSE.txt), [native dependency notices](third-party/skia-harfbuzz/External-Dependency-Info.txt) — [upstream tag](https://github.com/dotnet/SkiaSharp/tree/v2.88.9) |
| HarfBuzzSharp and NativeAssets.Linux/Win32 | 8.3.1.1 | MIT | Same license and native notices as SkiaSharp; verified identical upstream notice file at [v3.119.0](https://github.com/dotnet/SkiaSharp/tree/v3.119.0) |
| MicroCom.Runtime | 0.11.0 | MIT | [License](third-party/microcom/LICENSE.txt) — [upstream license revision](https://github.com/kekekeks/MicroCom/blob/4b8a38f773c109bad558ee3713d9f16d80776e42/LICENSE) |
| Tmds.DBus.Protocol | 0.21.3 | MIT | [License](third-party/tmds-dbus/COPYING) — [upstream release branch](https://github.com/tmds/Tmds.DBus/tree/rel/0.21.3) |
| System.IO.Ports and native runtime packs | 10.0.0 | MIT | [License](third-party/dotnet-10.0.0/LICENSE.txt), [notices](third-party/dotnet-10.0.0/THIRD-PARTY-NOTICES.txt) — [upstream tag](https://github.com/dotnet/runtime/tree/v10.0.0) |
| Microsoft.NETCore.App.Runtime.linux-x64 / win-x64 | 10.0.16 (reviewed build) | MIT | [License](third-party/dotnet-10.0.16/LICENSE.txt), [notices](third-party/dotnet-10.0.16/THIRD-PARTY-NOTICES.txt) — [upstream tag](https://github.com/dotnet/runtime/tree/v10.0.16); the exact runtime package notices are included in each CI build when supplied |

The package-level MIT declarations do not imply that every embedded native component uses MIT. In particular, SkiaSharp, HarfBuzzSharp, Avalonia and .NET include third-party material with separate licenses; preserve the corresponding upstream notices and the legal documents provided in the exact restored packages.

## Installer tooling

The Windows installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php), copyright Jordan Russell and Martijn Laan. The [6.4.3 license](third-party/innosetup-6.4.3/LICENSE.txt) is retained for the documented fallback compiler. The Windows packaging job also includes the installed compiler's actual license document when available. Inno Setup is separate from FireTime and is not licensed under FireTime's GPL terms. Inno Setup's own licensing and commercial-use guidance apply to use of the compiler; review them if commercial use is planned.

Linux system dependencies installed by APT are not bundled in FireTime's .deb; their own package copyright and license files apply.
