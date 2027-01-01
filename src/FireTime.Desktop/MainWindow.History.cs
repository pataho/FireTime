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
    private readonly FireTime.Core.AttemptHistoryStore historyStore;
    private HistoryArchive archive;
    private Guid? viewedArchiveId;
    internal const int HistoryPageSize = 25;
    private int historyPage;
    private Button? resultCurrentPageButton;

    // At most seven numbered/ellipsis slots, independent of history size.
    internal static IEnumerable<int?> HistoryPageItems(int totalPages, int current)
    {
        if (totalPages <= 7)
        {
            for (int i = 0; i < totalPages; i++) yield return i;
        }
        else if (current < 4)
        {
            for (int i = 0; i < 5; i++) yield return i;
            yield return null;
            yield return totalPages - 1;
        }
        else if (current >= totalPages - 4)
        {
            yield return 0;
            yield return null;
            for (int i = totalPages - 5; i < totalPages; i++) yield return i;
        }
        else
        {
            yield return 0;
            yield return null;
            yield return current - 1;
            yield return current;
            yield return current + 1;
            yield return null;
            yield return totalPages - 1;
        }
    }
    private int savedCount;
    private string? historyError;
    private bool allowUnsavedClose, confirmingClose;
    private bool historyDialogOpen, historyActionFailed;
    private string? historyActionMessage;
    private TextBlock? historyActionLabel;
    private long historyActionRevision;
    private bool UnsavedResults => liveSession.History.Count != savedCount;

    // Only the UI owns history state. One immutable snapshot is written at a time
    // off-thread; later captures remain in memory and coalesce into the next snapshot.
    private sealed record HistorySave(HistoryArchive Snapshot, bool Success, string? Error);
    private Task<HistorySave>? pendingHistorySave;

    private void PersistHistory()
    {
        if (!UnsavedResults || pendingHistorySave is not null) return;
        var next = archive.WithAttempts(liveSession.History);
        var task = Task.Run(() =>
        {
            try
            {
                bool success = historyStore.TrySave(next, out var error);
                return new HistorySave(next, success, error);
            }
            catch (Exception ex) { return new HistorySave(next, false, ex.Message); }
        });
        pendingHistorySave = task;
        _ = task.ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (closing || pendingHistorySave != task) return;
            if (CompleteHistorySave()) PersistHistory();
            RefreshOnSessionChanged();
        }), TaskScheduler.Default);
        UpdateHeader();
    }

    // Joining does not depend on dispatcher work. The queued completion becomes
    // stale after a close, explicit edit or stop has consumed this task.
    private bool CompleteHistorySave()
    {
        if (pendingHistorySave is not { } task) return true;
        var result = task.GetAwaiter().GetResult();
        pendingHistorySave = null;
        historyError = result.Error;
        if (!result.Success) return false;
        archive = result.Snapshot;
        savedCount = archive.Active.Attempts.Length;
        return true;
    }

    // A close/stop is a durability barrier; retry at most once if still dirty.
    // The UI can wait here, never in the normal incoming capture path.
    internal void FlushHistory()
    {
        CompleteHistorySave();
        PersistHistory();
        CompleteHistorySave();
        UpdateHeader();
    }

    private bool TryCommitHistoryChange(HistoryArchive next)
    {
        CompleteHistorySave(); // no background writer may race a destructive edit
        return historyStore.TrySave(next, out historyError);
    }

    private void HistoryActionStatus(StackPanel stack)
    {
        // Empty feedback must not reserve space above the result cards.
        historyActionLabel = Text(historyActionMessage ?? "", historyActionFailed ? palette.Error : palette.Good);
        historyActionLabel.IsVisible = !string.IsNullOrEmpty(historyActionMessage);
        if (!historyActionFailed)
        {
            historyActionLabel.TextWrapping = TextWrapping.NoWrap;
            historyActionLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        stack.Children.Add(historyActionLabel);
    }

    private void HistoryActionResult(string message, bool failed = false)
    {
        historyActionMessage = message;
        historyActionFailed = failed;
        long revision = ++historyActionRevision;
        if (!closing) Refresh();
        if (!failed)
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                if (closing || revision != historyActionRevision) return;
                historyActionMessage = null;
                if (historyActionLabel is not null)
                {
                    historyActionLabel.Text = "";
                    historyActionLabel.IsVisible = false;
                }
            }, TimeSpan.FromSeconds(5));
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
                Title = L.T("Vymazat historii výsledků"), Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading(L.T("Opravdu chceš vymazat aktuální historii?"), UiIcon.Warning, palette.Warning));
            content.Children.Add(Text(L.F($"Trvale se smaže {count} dokončených pokusů. Starší archivované soutěže zůstanou zachované. Číslování nových pokusů začne od 1. Doporučujeme nejdřív exportovat výsledky do CSV."), palette.Muted));
            var buttons = Wrap();
            var cancel = Button(L.T("Zrušit"), () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button(L.T("Vymazat historii"), () => dialog.Close(true), icon: UiIcon.Trash, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (!await dialog.ShowDialog<bool>(this)) return;
            if (closing || session != target || !target.CanManageHistory ||
                target.History.Count != count || target.AttemptNumber != number)
            {
                HistoryActionResult(L.T("Mezitím se změnil stav měření nebo historie. Zkus akci znovu po skončení pokusu."), true);
                return;
            }

            // The archive is replaced first. A failed write must never remove in-memory results.
            if (!target.IsSimulation)
            {
                var next = archive.ClearActiveAttempts();
                if (!TryCommitHistoryChange(next))
                {
                    HistoryActionResult(L.T("Historii nelze vymazat – uložení se nezdařilo. Výsledky zůstaly zachované."), true);
                    return;
                }
                archive = next;
                savedCount = 0;
            }
            target.TryClearHistory();
            HistoryActionResult(L.T("Historie byla vymazána. Další pokus začne číslem 1."), false);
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
                Title = L.T("Upravit označení pokusu"), Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(12);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(Text(L.F($"Pokus {expected.Number} · {expected.FinishedAt:HH:mm:ss} · {expected.FinishedAt:dd.MM.yyyy}"), palette.Text, 18, true));
            content.Children.Add(Text(L.T("Změní se pouze označení. Naměřené časy zůstanou beze změny."), palette.Muted));
            content.Children.Add(Text(L.T("Označení týmu / pokusu"), palette.Text, 14, true));
            var label = new TextBox
            {
                Text = expected.Label ?? "", PlaceholderText = L.T("Např. SDH Měrotín"),
                MaxLength = TimingSession.MaxAttemptLabelLength
            };
            Avalonia.Automation.AutomationProperties.SetName(label, L.T("Označení týmu nebo pokusu"));
            content.Children.Add(label);
            var validation = Text("", palette.Error);
            content.Children.Add(validation);
            var buttons = Wrap();
            var cancel = Button(L.T("Zrušit"), () => dialog.Close(false));
            cancel.IsCancel = true;
            AddWrapped(buttons, cancel);
            var save = Button(L.T("Uložit"), () =>
            {
                if (closing || session != target || !target.CanManageHistory ||
                    archive.Active.Id != activeId || viewedArchiveId != archivedId)
                {
                    validation.Text = L.T("Mezitím se změnil stav měření nebo historie. Po skončení pokusu zkus akci znovu.");
                    return;
                }
                if (!TimingSession.TryNormalizeAttemptLabel(label.Text, out var normalized))
                {
                    validation.Text = L.T("Označení musí mít nejvýše 80 znaků a nesmí obsahovat řídicí znaky.");
                    return;
                }

                bool saved;
                if (archivedId is Guid id)
                {
                    if (!archive.TryChangeArchivedAttemptLabel(id, expected, normalized, out var updated))
                    {
                        validation.Text = L.T("Tento výsledek se mezitím změnil nebo již není dostupný.");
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
                    validation.Text = L.T("Označení nelze změnit nebo uložit. Původní výsledek zůstal zachovaný.");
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
                HistoryActionResult(L.T("Označení pokusu bylo upraveno."));
        }
        finally { historyDialogOpen = false; }
    }

    private async Task DeleteAttemptAsync(CompletedAttempt expected, Guid? archivedId)
    {
        if (historyDialogOpen || closing || !session.CanManageHistory ||
            archivedId != viewedArchiveId || (session.IsSimulation && archivedId is not null)) return;
        var target = session;
        Guid activeId = archive.Active.Id;
        int number = target.AttemptNumber;
        int count = target.History.Count;
        historyDialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = L.T("Smazat výsledek"), Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Thickness(24);
            content.Children.Add(DialogHeading(L.T("Opravdu chceš smazat tento pokus?"), UiIcon.Warning, palette.Warning));
            content.Children.Add(Text(L.F($"Pokus {expected.Number} · {expected.FinishedAt:HH:mm:ss} · {expected.FinishedAt:dd.MM.yyyy}"), palette.Text, 16, true));
            if (!string.IsNullOrWhiteSpace(expected.Label)) content.Children.Add(Text(expected.Label, palette.Text));
            content.Children.Add(Text(L.T("Trvale se smaže celý pokus včetně všech jeho drah. Tuto akci nelze vrátit."), palette.Muted));
            var buttons = Wrap();
            var cancel = Button(L.T("Zrušit"), () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button(L.T("Ano, trvale smazat"), () => dialog.Close(true), icon: UiIcon.Trash, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (!await dialog.ShowDialog<bool>(this)) return;
            if (closing || session != target || !target.CanManageHistory || archive.Active.Id != activeId ||
                viewedArchiveId != archivedId || target.AttemptNumber != number || target.History.Count != count)
            {
                HistoryActionResult(L.T("Mezitím se změnil stav měření nebo historie. Zkus akci znovu po skončení pokusu."), true);
                return;
            }
            bool saved = archivedId is Guid id
                ? archive.TryDeleteArchivedAttempt(id, expected, out var updated) &&
                    SaveLabelArchive(updated.WithAttempts(liveSession.History))
                : target.TryDeleteAttempt(expected, attempts => SaveLabelArchive(archive.WithDeletedAttempt(attempts, expected.Number)));
            HistoryActionResult(saved ? L.T("Výsledek byl smazán.") :
                L.T("Výsledek nelze smazat nebo uložit. Původní výsledek zůstal zachovaný."), !saved);
        }
        finally { historyDialogOpen = false; }
    }

    /// <summary>Commit first; callers only replace an in-memory result after successful storage.</summary>
    private bool SaveLabelArchive(HistoryArchive next)
    {
        if (!TryCommitHistoryChange(next)) return false;
        archive = next;
        savedCount = next.Active.Attempts.Length;
        return true;
    }

    private static string SessionLabel(ResultSession entry) =>
        $"{(entry.Kind == ResultSessionKind.General && entry.Name == "Výchozí historie" ? L.T("Výchozí historie") : entry.Name)} · {entry.Kind switch { ResultSessionKind.Competition => L.T("Soutěž"), ResultSessionKind.Training => L.T("Trénink"), _ => L.T("Historie") }} · {entry.StartedAt.ToLocalTime():dd.MM.yyyy HH:mm}";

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
                Title = L.T("Smazat archivovanou soutěž / trénink"), Width = 480,
                SizeToContent = SizeToContent.Height, CanResize = false, Background = palette.Background,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading(L.T("Opravdu chceš smazat tuto soutěž / trénink?"), UiIcon.Warning, palette.Warning));
            content.Children.Add(Text(SessionLabel(entry), palette.Text, 16, true));
            content.Children.Add(Text(L.F($"Trvale se smaže {entry.Attempts.Length} dokončených pokusů. Tuto akci nelze vrátit. Ostatní soutěže a aktuální historie zůstanou zachované."), palette.Muted));
            var buttons = Wrap();
            var cancel = Button(L.T("Zrušit"), () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button(L.T("Ano, trvale smazat"), () => dialog.Close(true), icon: UiIcon.Trash, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (!await dialog.ShowDialog<bool>(this)) return;
            if (closing || session.IsSimulation || !session.CanManageHistory || viewedArchiveId != id ||
                !archive.TryRemoveArchived(id, out var updated))
            {
                HistoryActionResult(L.T("Mezitím se změnil stav měření nebo archivu. Zkus akci znovu."), true);
                return;
            }

            // Use the latest live attempts, including unsaved results. Commit before changing the view.
            var next = updated.WithAttempts(liveSession.History);
            if (!TryCommitHistoryChange(next))
            {
                HistoryActionResult(L.T("Archivovanou soutěž / trénink nelze smazat – uložení se nezdařilo. Výsledky zůstaly zachované."), true);
                return;
            }
            archive = next;
            savedCount = liveSession.History.Count;
            viewedArchiveId = null;
            historyPage = 0;
            HistoryActionResult(L.F($"Archiv byl smazán: {entry.Name}."));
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
                Title = L.T("Nová soutěž / trénink"), Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(12);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading(L.T("Založit soutěž nebo trénink"), UiIcon.Plus, palette.Accent));
            content.Children.Add(Text(L.T("Dosavadní dokončené výsledky se uloží do archivu. Nové pokusy začnou číslem 1."), palette.Muted));
            content.Children.Add(Text(L.T("Typ"), palette.Text, 14, true));
            var kind = ControlDesign.StyleComboBox(new ComboBox { ItemsSource = new[] { L.T("Soutěž"), L.T("Trénink") }, SelectedIndex = 0 }, palette);
            content.Children.Add(kind);
            content.Children.Add(Text(L.T("Název"), palette.Text, 14, true));
            var name = new TextBox { PlaceholderText = L.T("Např. Trénink 28. 12."), MaxLength = 100 };
            content.Children.Add(name);
            var validation = Text("", palette.Error);
            content.Children.Add(validation);
            var buttons = Wrap();
            var cancel = Button(L.T("Zrušit"), () => dialog.Close(null));
            cancel.IsCancel = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button(L.T("Založit"), () =>
            {
                if (!HistoryArchive.ValidName(name.Text))
                {
                    validation.Text = L.T("Zadej platný název.");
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
                HistoryActionResult(L.T("Mezitím se změnil stav měření nebo historie. Zkus akci znovu po skončení pokusu."), true);
                return;
            }
            var next = archive.StartNew(request.Name, request.Kind, DateTimeOffset.UtcNow, target.History);
            if (!TryCommitHistoryChange(next))
            {
                HistoryActionResult(L.T("Novou soutěž nebo trénink nelze založit – uložení se nezdařilo. Výsledky zůstaly zachované."), true);
                return;
            }
            archive = next;
            savedCount = 0;
            viewedArchiveId = null;
            historyPage = 0;
            target.TryClearHistory();
            HistoryActionResult(L.F($"Založeno: {request.Name}. Další pokus začne číslem 1."));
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
                Title = L.T("Neuložené výsledky"), Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, Background = palette.Background, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(DialogHeading(L.T("Některé výsledky nejsou uložené"), UiIcon.Warning, palette.Warning));
            content.Children.Add(Text(L.T("V historii je můžeš exportovat do CSV, než aplikaci ukončíš."), palette.Muted));
            var buttons = Wrap();
            var cancel = Button(L.T("Zůstat v aplikaci"), () => dialog.Close(false), true);
            cancel.IsCancel = cancel.IsDefault = true;
            AddWrapped(buttons, cancel);
            AddWrapped(buttons, Button(L.T("Ukončit bez uložení"), () => dialog.Close(true), icon: UiIcon.Warning, style: ActionStyle.Danger));
            content.Children.Add(buttons);
            dialog.Content = content;
            if (await dialog.ShowDialog<bool>(this))
            {
                allowUnsavedClose = true;
                Close();
            }
            else
            {
                page = "Results";
                if (session.IsSimulation) SwitchSession(liveSession);
                else BuildShell();
            }
        }
        finally { confirmingClose = false; }
    }
}
