// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia.Controls;
using FireTime.Core;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed partial class MainWindow
{
    private static readonly HttpClient updateClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        MaxResponseContentBufferSize = 8 * 1024 * 1024
    };
    private readonly ReleaseUpdateChecker updateChecker = new(updateClient);
    private CancellationTokenSource? updateCancellation;
    private UpdateCheckResult? updateResult;
    private bool checkingUpdates;
    private bool updateBrowserFailed;
    private Button? updateCheckButton;
    private StackPanel? updateStatusPanel;

    private void AddUpdateControls(StackPanel about, string currentVersion)
    {
        about.Children.Add(new Border { Height = 1, Background = palette.Border });
        about.Children.Add(Text("Aktualizace", palette.Text, 16, true));
        updateCheckButton = Button("Zkontrolovat aktualizace", () => _ = CheckUpdatesAsync(currentVersion), icon: UiIcon.Refresh);
        about.Children.Add(updateCheckButton);
        updateStatusPanel = Stack(8);
        about.Children.Add(updateStatusPanel);
        RenderUpdateStatus();
    }

    private async Task CheckUpdatesAsync(string currentVersion)
    {
        if (checkingUpdates || closing) return;
        using var cancellation = new CancellationTokenSource();
        updateCancellation = cancellation;
        checkingUpdates = true;
        updateResult = null;
        updateBrowserFailed = false;
        RenderUpdateStatus();
        try
        {
            updateResult = await updateChecker.CheckAsync(currentVersion, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally
        {
            updateCancellation = null;
            checkingUpdates = false;
            if (!closing) RenderUpdateStatus();
        }
    }

    private void RenderUpdateStatus()
    {
        if (page != "Nastavení" || updateStatusPanel is null || updateCheckButton is null) return;
        var panel = updateStatusPanel;
        updateCheckButton.IsEnabled = !checkingUpdates;
        panel.Children.Clear();
        if (checkingUpdates)
        {
            panel.Children.Add(Text("Kontroluji dostupnost aktualizací…", palette.Muted));
            return;
        }
        if (updateResult is not { } result) return;
        string message = result.Status switch
        {
            UpdateStatus.Available => $"Dostupná nová verze: {result.Version}",
            UpdateStatus.UpToDate => $"Novější verze není dostupná. Nejnovější vydaná verze: {result.Version}.",
            UpdateStatus.NoPublishedRelease => "Nebyla nalezena vhodná publikovaná verze.",
            UpdateStatus.RateLimited => "GitHub dočasně omezuje počet požadavků. Zkus to později.",
            UpdateStatus.InvalidCurrentVersion => "Aktuální verzi aplikace nelze porovnat.",
            _ => "Aktualizace se nepodařilo zkontrolovat. Ověř připojení k internetu a zkus to znovu."
        };
        var color = result.Status is UpdateStatus.Available or UpdateStatus.UpToDate ? palette.Good
            : result.Status == UpdateStatus.NoPublishedRelease ? palette.Muted : palette.Warning;
        panel.Children.Add(CopyText(message, color));
        if (result.ReleasePage is Uri link)
        {
            panel.Children.Add(Button("Stáhnout novou verzi na GitHubu", () => _ = OpenReleasePageAsync(link), true, UiIcon.Download));
            if (updateBrowserFailed)
            {
                panel.Children.Add(Text("Prohlížeč se nepodařilo otevřít. Zkopíruj tento odkaz:", palette.Warning));
                panel.Children.Add(CopyText(link.AbsoluteUri, palette.Text));
            }
        }
    }

    private async Task OpenReleasePageAsync(Uri link)
    {
        bool opened;
        try { opened = await Launcher.LaunchUriAsync(link); }
        catch (Exception) { opened = false; }
        if (closing || updateResult?.ReleasePage != link) return;
        updateBrowserFailed = !opened;
        RenderUpdateStatus();
    }
}
