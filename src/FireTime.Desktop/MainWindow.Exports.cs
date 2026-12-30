// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Text;
using FireTime.Core;
using Avalonia.Platform.Storage;

namespace FireTime.Desktop;

internal sealed partial class MainWindow
{
    private bool exporting;
    private string? exportMessage, exportPage;
    private bool exportFailed;

    private async Task SaveExportAsync(string content, string extension, string name, string title, string origin)
    {
        if (exporting || closing) return;
        exporting = true;
        exportPage = origin;
        exportMessage = null;
        exportFailed = false;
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
                exportFailed = true;
                exportMessage = L.T("Vyber místní soubor se správnou příponou mimo soubory nastavení a výsledků aplikace.");
                return;
            }
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            await writer.WriteAsync(content);
            await writer.FlushAsync();
            exportMessage = L.T("Export uložen.");
        }
        catch (Exception)
        {
            exportFailed = true;
            exportMessage = L.T("Export se nepodařilo uložit. Zkontroluj oprávnění a volné místo.");
        }
        finally
        {
            exporting = false;
            if (!closing) Refresh();
        }
    }

    private void ExportStatus(Avalonia.Controls.StackPanel stack, string origin)
    {
        if (exportPage == origin && exportMessage is not null)
            stack.Children.Add(Presentation.Text(exportMessage, exportFailed ? palette.Error : palette.Good));
    }
}
