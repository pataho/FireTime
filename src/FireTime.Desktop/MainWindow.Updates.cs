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
    private ComboBox? updateChannelPicker;
    private StackPanel? updateStatusPanel;

    private void AddUpdateControls(StackPanel about, string currentVersion)
    {
        about.Children.Add(new Border { Height = 1, Background = palette.Border });
        about.Children.Add(Text(L.T("Aktualizace"), palette.Text, 16, true));
        about.Children.Add(Text(L.T("Aktualizační kanál"), palette.Text));
        var channelPicker = ControlDesign.StyleComboBox(new ComboBox
        {
            ItemsSource = new[] { L.T("Release (stabilní verze)"), L.T("Pre-release (včetně testovacích verzí)") },
            SelectedIndex = SelectedUpdateChannel(currentVersion) == UpdateChannel.PreRelease ? 1 : 0,
            IsEnabled = !checkingUpdates
        }, palette);
        updateChannelPicker = channelPicker;
        channelPicker.SelectionChanged += (_, _) =>
        {
            if (closing || checkingUpdates || channelPicker != updateChannelPicker || channelPicker.SelectedIndex < 0) return;
            var channel = channelPicker.SelectedIndex == 1 ? UpdateChannel.PreRelease : UpdateChannel.Release;
            if (preferences.PreferredUpdateChannel == channel) return;
            preferences = preferences with { PreferredUpdateChannel = channel };
            SavePreferences();
            // The previous result belongs to a different channel. Never offer its link.
            updateResult = null;
            updateBrowserFailed = false;
            RenderUpdateStatus();
        };
        about.Children.Add(channelPicker);
        updateCheckButton = Button(L.T("Zkontrolovat aktualizace"), () => _ = CheckUpdatesAsync(currentVersion), icon: UiIcon.Refresh);
        about.Children.Add(updateCheckButton);
        updateStatusPanel = Stack(8);
        about.Children.Add(updateStatusPanel);
        RenderUpdateStatus();
    }

    private UpdateChannel SelectedUpdateChannel(string currentVersion) =>
        preferences.PreferredUpdateChannel ?? ReleaseUpdateChecker.DefaultChannel(currentVersion);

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
            updateResult = await updateChecker.CheckAsync(currentVersion, SelectedUpdateChannel(currentVersion), cancellation.Token);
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
        if (page != "Settings" || updateStatusPanel is null || updateCheckButton is null) return;
        var panel = updateStatusPanel;
        updateCheckButton.IsEnabled = !checkingUpdates;
        if (updateChannelPicker is not null) updateChannelPicker.IsEnabled = !checkingUpdates;
        panel.Children.Clear();
        if (preferenceError is not null)
            panel.Children.Add(Text(L.T("Nastavení aktualizačního kanálu se nepodařilo uložit."), palette.Warning));
        if (checkingUpdates)
        {
            panel.Children.Add(Text(L.T("Kontroluji dostupnost aktualizací…"), palette.Muted));
            return;
        }
        if (updateResult is not { } result) return;
        string message = result.Status switch
        {
            UpdateStatus.Available => L.F($"Dostupná nová verze: {result.Version}"),
            UpdateStatus.UpToDate => L.F($"Novější verze není dostupná. Nejnovější vydaná verze: {result.Version}."),
            UpdateStatus.NoPublishedRelease => L.T("Ve vybraném kanálu nebyla nalezena žádná publikovaná verze."),
            UpdateStatus.RateLimited => L.T("GitHub dočasně omezuje počet požadavků. Zkus to později."),
            UpdateStatus.InvalidCurrentVersion => L.T("Aktuální verzi aplikace nelze porovnat."),
            _ => L.T("Aktualizace se nepodařilo zkontrolovat. Ověř připojení k internetu a zkus to znovu.")
        };
        var color = result.Status is UpdateStatus.Available or UpdateStatus.UpToDate ? palette.Good
            : result.Status == UpdateStatus.NoPublishedRelease ? palette.Muted : palette.Warning;
        panel.Children.Add(CopyText(message, color));
        if (result.ReleasePage is Uri link)
        {
            panel.Children.Add(Button(L.T("Stáhnout novou verzi na GitHubu"), () => _ = OpenReleasePageAsync(link), true, UiIcon.Download));
            if (updateBrowserFailed)
            {
                panel.Children.Add(Text(L.T("Prohlížeč se nepodařilo otevřít. Zkopíruj tento odkaz:"), palette.Warning));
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
