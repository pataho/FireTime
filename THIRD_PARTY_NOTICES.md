# Third-party notices

FireTime's original project material is licensed under GPL-3.0-only with the additional terms in ADDITIONAL_TERMS.md. Third-party components are distributed under their own respective licenses; those terms and copyright notices are preserved separately below. This list describes the audited packages from Windows x64 and Linux x64 self-contained builds. It does not relicense third-party software.

The `third-party/` directory contains upstream license and notice documents, copied without rewriting their contents. CI additionally generates `third-party/RESOLVED-PACKAGES.md` from the actual published dependency manifest and copies legal documents from the corresponding restored NuGet packages into `third-party/packages/`. Some upstream notice documents also cover components not used on every platform. A new dependency or an unreviewed version must be reviewed before release; the .NET 10 runtime patch version may vary provided its own license and third-party notices are available.

| Package group | Audited version | Declared package license | Upstream legal documents |
| --- | --- | --- | --- |
| Avalonia, Desktop, FreeDesktop, FreeDesktop.AtSpi, HarfBuzz, Native, Remote.Protocol, Skia, Themes.Fluent, Win32, X11 | 12.2.2 | MIT | [License](third-party/avalonia-12.2.2/LICENSE.txt), [notice](third-party/avalonia-12.2.2/NOTICE.md) — [upstream tag](https://github.com/AvaloniaUI/Avalonia/tree/12.2.2) |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 | BSD-3-Clause | [License](third-party/angle/LICENSE.txt) — [package license](https://www.nuget.org/packages/Avalonia.Angle.Windows.Natives/2.1.27548.20260419/License) |
| SkiaSharp and NativeAssets | 3.119.4 | MIT | [License](third-party/skia-harfbuzz-3.119.4/LICENSE.txt), [native dependency notices](third-party/skia-harfbuzz-3.119.4/External-Dependency-Info.txt) — [upstream tag](https://github.com/dotnet/SkiaSharp/tree/v3.119.4) |
| HarfBuzzSharp and NativeAssets | 8.3.1.3 | MIT | Same license and native notices as SkiaSharp; verified identical upstream files at [v3.119.2](https://github.com/dotnet/SkiaSharp/tree/v3.119.2) |
| MicroCom.Runtime | 0.11.7 | MIT | [License](third-party/microcom/LICENSE.txt) — [package metadata](https://www.nuget.org/packages/MicroCom.Runtime/0.11.7), unchanged upstream license |
| Tmds.DBus.Protocol | 0.94.1 | MIT | [License](third-party/tmds-dbus-0.94.1/COPYING) — [upstream release branch](https://github.com/tmds/Tmds.DBus/tree/rel/0.94.1) |
| System.IO.Ports and native runtime packs | 11.0.1 | MIT | [License](third-party/dotnet-11.0.1/LICENSE.txt), [notices](third-party/dotnet-11.0.1/THIRD-PARTY-NOTICES.txt) — [upstream tag](https://github.com/dotnet/runtime/tree/v11.0.1) |
| Microsoft.NETCore.App.Runtime.linux-x64 / win-x64 | 10.0.16 (reviewed build) | MIT | [License](third-party/dotnet-10.0.16/LICENSE.txt), [notices](third-party/dotnet-10.0.16/THIRD-PARTY-NOTICES.txt) — [upstream tag](https://github.com/dotnet/runtime/tree/v10.0.16); the exact runtime package notices are included in each CI build when supplied |

The package-level MIT declarations do not imply that every embedded native component uses MIT. In particular, SkiaSharp, HarfBuzzSharp, Avalonia and .NET include third-party material with separate licenses; preserve the corresponding upstream notices and the legal documents provided in the exact restored packages.

## Installer tooling

The Windows installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php), copyright Jordan Russell and Martijn Laan. The [6.4.3 license](third-party/innosetup-6.4.3/LICENSE.txt) is retained for the documented fallback compiler. The Windows packaging job also includes the installed compiler's actual license document when available. Inno Setup is separate from FireTime and is not licensed under FireTime's GPL terms. Inno Setup's own licensing and commercial-use guidance apply to use of the compiler; review them if commercial use is planned.

Linux system dependencies installed by APT are not bundled in FireTime's .deb; their own package copyright and license files apply.
