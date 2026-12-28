// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia;
using FireTime.Core;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace FireTime.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Keep the named object alive for the lifetime of every desktop instance.
        // Inno Setup uses the same name to block installation/uninstallation while running.
        using var session = new Mutex(false, "FireTime.Desktop.Session", out bool firstInstance);
        if (args is ["--purge-settings"])
        {
            if (!firstInstance)
            {
                Console.Error.WriteLine("Close all FireTime windows before removing settings.");
                return 1;
            }
            if (!new AppPreferenceStore().TryDelete(out string? error))
            {
                Console.Error.WriteLine(error);
                return 1;
            }
            return 0;
        }
        // A second process could overwrite a live history snapshot from the first.
        if (!firstInstance)
        {
            Console.Error.WriteLine("FireTime is already running.");
            return 1;
        }
        return AppBuilder.Configure<FireTimeApp>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}

public sealed class FireTimeApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
            desktop.MainWindow = new MainWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
