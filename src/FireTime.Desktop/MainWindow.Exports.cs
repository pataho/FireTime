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
        if (exportStatusLabel is not null) exportStatusLabel.Text = "";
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
            if (!ExportDestination.IsAllowed(file.TryGetLocalPath(), extension, preferenceStore.FilePath, historyStore.FilePath))
            {
                SetExportStatus(origin, L.T("Vyber místní soubor se správnou příponou mimo soubory nastavení a výsledků aplikace."), true);
                return;
            }
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            await writer.WriteAsync(content);
            await writer.FlushAsync();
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
        // Reserve the same row for success and its expiry; do not rebuild the
        // selectable history/log when the status disappears.
        bool failed = exportPage == origin && exportFailed;
        exportStatusLabel = Presentation.Text(exportPage == origin ? exportMessage ?? "" : "", failed ? palette.Error : palette.Good);
        exportStatusLabel.MinHeight = 24;
        if (!failed)
        {
            exportStatusLabel.TextWrapping = TextWrapping.NoWrap;
            exportStatusLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        stack.Children.Add(exportStatusLabel);
    }
}
