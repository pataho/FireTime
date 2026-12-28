// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia;
using Avalonia.Controls;
using FireTime.Core;

namespace FireTime.Desktop;

/// <summary>Remember normal bounds in DIPs and desktop position in pixels.</summary>
internal sealed class WindowPlacementTracker
{
    private readonly Window window;
    private WindowPlacement? lastNormal;

    public WindowPlacementTracker(Window window, WindowPlacement? saved)
    {
        this.window = window;
        if (saved is { IsValid: true })
        {
            var screens = window.Screens.All;
            var screen = screens.FirstOrDefault(s =>
                s.WorkingArea.Contains(new PixelPoint(saved.X, saved.Y))) ?? window.Screens.Primary;
            if (screen is not null)
            {
                var area = screen.WorkingArea;
                double scale = screen.Scaling > 0 ? screen.Scaling : 1;
                // Clamp to a present monitor; a removed display must not hide a window.
                window.Width = Math.Clamp(saved.Width, window.MinWidth, Math.Max(window.MinWidth, area.Width / scale));
                window.Height = Math.Clamp(saved.Height, window.MinHeight, Math.Max(window.MinHeight, area.Height / scale));
                int width = (int)Math.Ceiling(window.Width * scale);
                int height = (int)Math.Ceiling(window.Height * scale);
                int x = Math.Clamp(saved.X, area.X, Math.Max(area.X, area.Right - width));
                int y = Math.Clamp(saved.Y, area.Y, Math.Max(area.Y, area.Bottom - height));
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Position = new PixelPoint(x, y);
                lastNormal = new(x, y, window.Width, window.Height);
                if (saved.Maximized) window.WindowState = WindowState.Maximized;
            }
        }
        window.Opened += (_, _) => CaptureNormal();
        window.PositionChanged += (_, _) => CaptureNormal();
        window.SizeChanged += (_, _) => CaptureNormal();
    }

    private void CaptureNormal()
    {
        if (!window.IsVisible || window.WindowState != WindowState.Normal) return;
        var bounds = window.Bounds;
        var p = window.Position;
        var placement = new WindowPlacement(p.X, p.Y, bounds.Width, bounds.Height);
        if (placement.IsValid) lastNormal = placement;
    }

    public WindowPlacement? Snapshot()
    {
        CaptureNormal();
        return lastNormal is null ? null : lastNormal with { Maximized = window.WindowState == WindowState.Maximized };
    }
}
