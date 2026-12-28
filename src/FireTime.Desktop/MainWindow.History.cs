using Avalonia.Controls;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed partial class MainWindow
{
    private readonly FireTime.Core.AttemptHistoryStore historyStore = new();
    private int savedCount;
    private string? historyError;
    private bool allowUnsavedClose, confirmingClose;
    private bool historyDialogOpen, historyActionFailed;
    private string? historyActionMessage;
    private bool UnsavedResults => liveSession.History.Count != savedCount;

    private void PersistHistory()
    {
        if (!UnsavedResults) return;
        if (historyStore.TrySave(liveSession.History, out historyError))
            savedCount = liveSession.History.Count;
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

    private async Task ClearHistoryAsync()
    {
        if (historyDialogOpen || closing || !session.CanManageHistory || session.History.Count == 0) return;
        var target = session;
        int count = target.History.Count;
        int number = target.AttemptNumber;
        historyDialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = "Vymazat historii výsledků", Width = 480, SizeToContent = SizeToContent.Height,
                CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(Text($"Opravdu chceš trvale vymazat {count} dokončených pokusů? Číslování nových pokusů začne od 1. Doporučujeme nejdřív exportovat výsledky do CSV.", palette.Warning, 16, true));
            var buttons = Wrap();
            AddWrapped(buttons, Button("Zrušit", () => dialog.Close(false), true));
            AddWrapped(buttons, Button("Vymazat historii", () => dialog.Close(true)));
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
                if (!historyStore.TrySave([], out historyError))
                {
                    HistoryActionResult("Historii nelze vymazat – uložení se nezdařilo. Výsledky zůstaly zachované.", true);
                    return;
                }
                savedCount = 0;
            }
            target.TryClearHistory();
            HistoryActionResult("Historie byla vymazána. Další pokus začne číslem 1.", false);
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
                CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var content = Stack(16);
            content.Margin = new Avalonia.Thickness(24);
            content.Children.Add(Text("Některé výsledky nejsou uložené. V historii je můžeš exportovat do CSV, než aplikaci ukončíš.", palette.Warning, 16, true));
            var buttons = Wrap();
            AddWrapped(buttons, Button("Zůstat v aplikaci", () => dialog.Close(false), true));
            AddWrapped(buttons, Button("Ukončit bez uložení", () => dialog.Close(true)));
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
