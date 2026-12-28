// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace FireTime.Desktop;

internal static class Branding
{
    private static readonly Uri LogoUri = new("avares://FireTime/Assets/firetime-logo.png");
    private static readonly Uri IconUri = new("avares://FireTime/Assets/firetime.png");

    public static Bitmap Logo { get; } = LoadLogo();

    private static Bitmap LoadLogo()
    {
        using var stream = AssetLoader.Open(LogoUri);
        return new Bitmap(stream);
    }

    public static WindowIcon CreateWindowIcon()
    {
        using var stream = AssetLoader.Open(IconUri);
        return new WindowIcon(stream);
    }
}
