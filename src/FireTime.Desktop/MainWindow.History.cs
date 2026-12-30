// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FireTime.Core;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed partial class MainWindow
{
    private readonly FireTime.Core.AttemptHistoryStore historyStore = new();
    private HistoryArchive archive;
    private Guid? viewedArchiveId;
    private int savedCount;
    private string? historyError;
    private bool allowUnsavedClose, confirmingClose;
    private bool historyDialogOpen, historyActionFailed;
    private string? historyActionMessage;
    private bool UnsavedResults => liveSession.History.Count != savedCount;

    private void PersistHistory()
    {
        if (!UnsavedResults) return;
        var next = archive.WithAttempts(liveSession.History);
        if (historyStore.TrySave(next, out historyError))
        {
            archive = next;
            savedCount = liveSession.History.Count;
        }
    }

    private void HistoryActionStatus(StackPanel stack)
    {
        if (historyActionMessage is not null)
            stack.Children.Add(Text(historyActionMessage, historyActionFailed ? palette.Error : palette.Good));
    }

    private void HistoryActionResult(string message, bool failed = false)
    {
        historyActionMessage = message;
        historyActionFailed = failed;
        if (!closing) Refresh();
    }

    private Control DialogHeading(string message, UiIcon icon, IBrush color)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        var glyph = ControlDesign.Icon(icon);
        glyph.Width = glyph.Height = 22;
        glyph.Foreground = color;
        glyph.VerticalAlignment = VerticalAlignment.Top;
        row.Children.Add(glyph);
        var heading = Text(message, palette.Text, 18, true);
        Grid.SetColumn(heading, 1);
        row.Children.Add(heading);
        return row;
    }

    private async Task ClearHistoryAsync()
    {
        if (historyDialogOpen || closing || !session.CanManageHistory || session.History.Count == 0 ||
            (!session.IsSimulation && viewedArchiveId is not null)) return;
        var target = session;
        int count = target.History.Count;
        int number = target.AttemptNumber;
        historyDialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = "Vymazat historii výsledků", Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading("Opravdu chceš vymazat aktuální historii?", UiIcon.Warning, palette.Warning));
            content.Children.Add(Text($"Trvale se smaže {count} dokončených pokusů. Starší archivované soutěže zůstanou zachované. Číslování nových pokusů začne od 1. Doporučujeme nejdřív exportovat výsledky do CSV.", palette.Muted));
            var buttons = Wrap();
            var cancel = Button("Zrušit", () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button("Vymazat historii", () => dialog.Close(true), icon: UiIcon.Trash, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (!await dialog.ShowDialog<bool>(this)) return;
            if (closing || session != target || !target.CanManageHistory ||
                target.History.Count != count || target.AttemptNumber != number)
            {
                HistoryActionResult("Mezitím se změnil stav měření nebo historie. Zkus akci znovu po skončení pokusu.", true);
                return;
            }

            // The archive is replaced first. A failed write must never remove in-memory results.
            if (!target.IsSimulation)
            {
                var next = archive.WithAttempts([]);
                if (!historyStore.TrySave(next, out historyError))
                {
                    HistoryActionResult("Historii nelze vymazat – uložení se nezdařilo. Výsledky zůstaly zachované.", true);
                    return;
                }
                archive = next;
                savedCount = 0;
            }
            target.TryClearHistory();
            HistoryActionResult("Historie byla vymazána. Další pokus začne číslem 1.", false);
        }
        finally { historyDialogOpen = false; }
    }

    private async Task EditAttemptLabelAsync(CompletedAttempt expected, Guid? archivedId)
    {
        if (historyDialogOpen || closing || !session.CanManageHistory ||
            archivedId != viewedArchiveId || (session.IsSimulation && archivedId is not null)) return;
        var target = session;
        Guid activeId = archive.Active.Id;
        historyDialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = "Upravit označení pokusu", Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(12);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(Text($"Pokus {expected.Number} · {expected.FinishedAt:HH:mm:ss} · {expected.FinishedAt:dd.MM.yyyy}", palette.Text, 18, true));
            content.Children.Add(Text("Změní se pouze označení. Naměřené časy zůstanou beze změny.", palette.Muted));
            content.Children.Add(Text("Označení týmu / pokusu", palette.Text, 14, true));
            var label = new TextBox
            {
                Text = expected.Label ?? "", PlaceholderText = "Např. SDH Nová Ves",
                MaxLength = TimingSession.MaxAttemptLabelLength
            };
            Avalonia.Automation.AutomationProperties.SetName(label, "Označení týmu nebo pokusu");
            content.Children.Add(label);
            var validation = Text("", palette.Error);
            content.Children.Add(validation);
            var buttons = Wrap();
            var cancel = Button("Zrušit", () => dialog.Close(false));
            cancel.IsCancel = true;
            AddWrapped(buttons, cancel);
            var save = Button("Uložit", () =>
            {
                if (closing || session != target || !target.CanManageHistory ||
                    archive.Active.Id != activeId || viewedArchiveId != archivedId)
                {
                    validation.Text = "Mezitím se změnil stav měření nebo historie. Po skončení pokusu zkus akci znovu.";
                    return;
                }
                if (!TimingSession.TryNormalizeAttemptLabel(label.Text, out var normalized))
                {
                    validation.Text = "Označení musí mít nejvýše 80 znaků a nesmí obsahovat řídicí znaky.";
                    return;
                }

                bool saved;
                if (archivedId is Guid id)
                {
                    if (!archive.TryChangeArchivedAttemptLabel(id, expected, normalized, out var updated))
                    {
                        validation.Text = "Tento výsledek se mezitím změnil nebo již není dostupný.";
                        return;
                    }
                    saved = ReferenceEquals(updated, archive) || SaveLabelArchive(updated.WithAttempts(liveSession.History));
                }
                else
                {
                    saved = target.TryChangeAttemptLabel(expected, normalized, attempts =>
                        SaveLabelArchive(archive.WithAttempts(attempts)));
                }
                if (!saved)
                {
                    validation.Text = "Označení nelze změnit nebo uložit. Původní výsledek zůstal zachovaný.";
                    return;
                }
                dialog.Close(true);
            }, true, UiIcon.Check);
            save.IsDefault = true;
            AddWrapped(buttons, save);
            content.Children.Add(buttons);
            dialog.Content = content;
            dialog.Opened += (_, _) =>
            {
                label.Focus();
                label.SelectionStart = 0;
                label.SelectionEnd = label.Text?.Length ?? 0;
            };
            if (await dialog.ShowDialog<bool>(this))
                HistoryActionResult("Označení pokusu bylo upraveno.");
        }
        finally { historyDialogOpen = false; }
    }

    /// <summary>Commit first; callers only replace an in-memory result after successful storage.</summary>
    private bool SaveLabelArchive(HistoryArchive next)
    {
        if (!historyStore.TrySave(next, out historyError)) return false;
        archive = next;
        savedCount = next.Active.Attempts.Length;
        return true;
    }

    private static string SessionLabel(ResultSession entry) =>
        $"{entry.Name} · {entry.Kind switch { ResultSessionKind.Competition => "Soutěž", ResultSessionKind.Training => "Trénink", _ => "Historie" }} · {entry.StartedAt.ToLocalTime():dd.MM.yyyy HH:mm}";

    private async Task DeleteArchivedSessionAsync(Guid id)
    {
        if (historyDialogOpen || closing || session.IsSimulation || !session.CanManageHistory ||
            viewedArchiveId != id) return;
        var entry = archive.Archived.FirstOrDefault(item => item.Id == id);
        if (entry is null) return;
        historyDialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = "Smazat archivovanou soutěž / trénink", Width = 480,
                SizeToContent = SizeToContent.Height, CanResize = false, Background = palette.Background,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading("Opravdu chceš smazat tuto soutěž / trénink?", UiIcon.Warning, palette.Warning));
            content.Children.Add(Text(SessionLabel(entry), palette.Text, 16, true));
            content.Children.Add(Text($"Trvale se smaže {entry.Attempts.Length} dokončených pokusů. Tuto akci nelze vrátit. Ostatní soutěže a aktuální historie zůstanou zachované.", palette.Muted));
            var buttons = Wrap();
            var cancel = Button("Zrušit", () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button("Ano, trvale smazat", () => dialog.Close(true), icon: UiIcon.Trash, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (!await dialog.ShowDialog<bool>(this)) return;
            if (closing || session.IsSimulation || !session.CanManageHistory || viewedArchiveId != id ||
                !archive.TryRemoveArchived(id, out var updated))
            {
                HistoryActionResult("Mezitím se změnil stav měření nebo archivu. Zkus akci znovu.", true);
                return;
            }

            // Use the latest live attempts, including unsaved results. Commit before changing the view.
            var next = updated.WithAttempts(liveSession.History);
            if (!historyStore.TrySave(next, out historyError))
            {
                HistoryActionResult("Archivovanou soutěž / trénink nelze smazat – uložení se nezdařilo. Výsledky zůstaly zachované.", true);
                return;
            }
            archive = next;
            savedCount = liveSession.History.Count;
            viewedArchiveId = null;
            HistoryActionResult($"Archiv byl smazán: {entry.Name}.");
        }
        finally { historyDialogOpen = false; }
    }

    private sealed record NewSessionRequest(string Name, ResultSessionKind Kind);

    private async Task NewSessionAsync()
    {
        if (historyDialogOpen || closing || session.IsSimulation || !session.CanManageHistory) return;
        var target = session;
        int count = target.History.Count, number = target.AttemptNumber;
        historyDialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = "Nová soutěž / trénink", Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(12);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading("Založit soutěž nebo trénink", UiIcon.Plus, palette.Accent));
            content.Children.Add(Text("Dosavadní dokončené výsledky se uloží do archivu. Nové pokusy začnou číslem 1.", palette.Muted));
            content.Children.Add(Text("Typ", palette.Text, 14, true));
            var kind = new ComboBox { ItemsSource = new[] { "Soutěž", "Trénink" }, SelectedIndex = 0 };
            content.Children.Add(kind);
            content.Children.Add(Text("Název", palette.Text, 14, true));
            var name = new TextBox { PlaceholderText = "Např. Trénink 28. 12.", MaxLength = 100 };
            content.Children.Add(name);
            var validation = Text("", palette.Error);
            content.Children.Add(validation);
            var buttons = Wrap();
            var cancel = Button("Zrušit", () => dialog.Close(null));
            cancel.IsCancel = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button("Založit", () =>
            {
                if (!HistoryArchive.ValidName(name.Text))
                {
                    validation.Text = "Zadej platný název.";
                    return;
                }
                dialog.Close(new NewSessionRequest(name.Text!.Trim(),
                    kind.SelectedIndex == 1 ? ResultSessionKind.Training : ResultSessionKind.Competition));
            }, true, UiIcon.Plus));
            content.Children.Add(buttons);
            dialog.Content = content;
            var request = await dialog.ShowDialog<NewSessionRequest?>(this);
            if (request is null) return;
            if (closing || session != target || !target.CanManageHistory ||
                target.AttemptNumber != number || target.History.Count != count)
            {
                HistoryActionResult("Mezitím se změnil stav měření nebo historie. Zkus akci znovu po skončení pokusu.", true);
                return;
            }
            var next = archive.StartNew(request.Name, request.Kind, DateTimeOffset.UtcNow, target.History);
            if (!historyStore.TrySave(next, out historyError))
            {
                HistoryActionResult("Novou soutěž nebo trénink nelze založit – uložení se nezdařilo. Výsledky zůstaly zachované.", true);
                return;
            }
            archive = next;
            savedCount = 0;
            viewedArchiveId = null;
            target.TryClearHistory();
            HistoryActionResult($"Založeno: {request.Name}. Další pokus začne číslem 1.");
        }
        finally { historyDialogOpen = false; }
    }

    private async Task ConfirmUnsavedCloseAsync()
    {
        if (confirmingClose) return;
        confirmingClose = true;
        try
        {
            var dialog = new Window
            {
                Title = "Neuložené výsledky", Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading("Některé výsledky nejsou uložené", UiIcon.Warning, palette.Warning));
            content.Children.Add(Text("V historii je můžeš exportovat do CSV, než aplikaci ukončíš.", palette.Muted));
            var buttons = Wrap();
            var cancel = Button("Zůstat v aplikaci", () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button("Ukončit bez uložení", () => dialog.Close(true), icon: UiIcon.Warning, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (await dialog.ShowDialog<bool>(this))
            {
                allowUnsavedClose = true;
                Close();
            }
            else
            {
                page = "Výsledky";
                if (session.IsSimulation) SwitchSession(liveSession);
                else BuildShell();
            }
        }
        finally { confirmingClose = false; }
    }
}
