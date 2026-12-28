using Avalonia.Controls;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed partial class MainWindow
{
    private readonly FireTime.Core.AttemptHistoryStore historyStore = new();
    private int savedCount;
    private string? historyError;
    private bool allowUnsavedClose, confirmingClose;
    private bool UnsavedResults => liveSession.History.Count != savedCount;

    private void PersistHistory()
    {
        if (!UnsavedResults) return;
        if (historyStore.TrySave(liveSession.History, out historyError))
            savedCount = liveSession.History.Count;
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
