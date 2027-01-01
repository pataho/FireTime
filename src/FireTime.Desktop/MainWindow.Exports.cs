// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Text;
using FireTime.Core;
using Avalonia.Platform.Storage;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace FireTime.Desktop;

internal sealed partial class MainWindow
{
    private bool exporting;
    private string? exportMessage, exportPage;
    private bool exportFailed;
    private TextBlock? exportStatusLabel;
    private long exportRevision;

    internal long SetExportStatus(string origin, string? message, bool failed = false)
    {
        exportPage = origin;
        exportMessage = message;
        exportFailed = failed;
        long revision = ++exportRevision;
        if (exportStatusLabel is not null && page == origin)
        {
            exportStatusLabel.Text = message ?? "";
            exportStatusLabel.IsVisible = !string.IsNullOrEmpty(message);
            exportStatusLabel.Foreground = failed ? palette.Error : palette.Good;
            exportStatusLabel.TextWrapping = failed ? TextWrapping.Wrap : TextWrapping.NoWrap;
        }
        if (message is not null && !failed)
            DispatcherTimer.RunOnce(() => ExpireExportStatus(revision), TimeSpan.FromSeconds(5));
        return revision;
    }

    internal void ExpireExportStatus(long revision)
    {
        if (closing || revision != exportRevision || exportFailed) return;
        exportMessage = null;
        if (exportStatusLabel is not null)
        {
            exportStatusLabel.Text = "";
            exportStatusLabel.IsVisible = false;
        }
    }

    private void ClearExportSuccessOnNavigation(string nextPage)
    {
        if (nextPage != exportPage && !exportFailed) ExpireExportStatus(exportRevision);
    }

    private async Task SaveExportAsync(string content, string extension, string name, string title, string origin)
    {
        if (exporting || closing) return;
        exporting = true;
        SetExportStatus(origin, null);
        Refresh();
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = name,
                DefaultExtension = extension,
                ShowOverwritePrompt = true,
                FileTypeChoices = [new FilePickerFileType(title) { Patterns = [$"*.{extension}"] }]
            });
            if (file is null) return;
            string? destination = file.TryGetLocalPath();
            if (destination is null || !ExportDestination.IsAllowed(destination, extension, preferenceStore.FilePath, historyStore.FilePath, historyStore.BackupFilePath, historyStore.BackupDirectoryPath))
            {
                SetExportStatus(origin, L.T("Vyber místní soubor se správnou příponou mimo soubory nastavení a výsledků aplikace."), true);
                return;
            }
            await Task.Run(() => ExportDestination.WriteAtomically(destination, extension, stream =>
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), bufferSize: 1024, leaveOpen: true);
                writer.Write(content);
            }, preferenceStore.FilePath, historyStore.FilePath, historyStore.BackupFilePath, historyStore.BackupDirectoryPath));
            SetExportStatus(origin, L.T("Export uložen."));
            ClearExportSuccessOnNavigation(page);
        }
        catch (Exception)
        {
            SetExportStatus(origin, L.T("Export se nepodařilo uložit. Zkontroluj oprávnění a volné místo."), true);
        }
        finally
        {
            exporting = false;
            if (!closing) Refresh();
        }
    }

    private void ExportStatus(Avalonia.Controls.StackPanel stack, string origin)
    {
        // Collapse an empty notice, including its StackPanel spacing. Update
        // the existing control so dismissing it does not rebuild selectable content.
        bool failed = exportPage == origin && exportFailed;
        exportStatusLabel = Presentation.Text(exportPage == origin ? exportMessage ?? "" : "", failed ? palette.Error : palette.Good);
        exportStatusLabel.IsVisible = !string.IsNullOrEmpty(exportStatusLabel.Text);
        if (!failed)
        {
            exportStatusLabel.TextWrapping = TextWrapping.NoWrap;
            exportStatusLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        stack.Children.Add(exportStatusLabel);
    }
}
